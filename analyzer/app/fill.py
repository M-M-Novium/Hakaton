"""Popunjavanje obrasca za jedan podnesak (`POST /fill`, contracts/analyzer-api.md).

Ulaz je prazan obrazac, potvrđeno mapiranje i vrednosti po `field_id`; izlaz je poravnat PDF za štampu.

- Na stranicu se upisuje samo tekst, bez okvira i pozadine. AcroForm vidžeti (sa svojim okvirima i
  pozadinom) se uklanjaju, pa vrednosti postaju deo stranice i ne menjaju se klikom.
- Tekst se piše fontom iz `fonts.py`, ugrađenim u dokument (samo upotrebljena slova).
- Jedan red teksta se smanjuje da stane u širinu; `textarea` i predugačak tekst se prelamaju u više redova.
- Mesto sa delovima (`segments`): datum se deli na dan, mesec i godinu, a kvadratići dobijaju po jedan znak.
- Izbor: prazan kvadratić dobija „X“; opcija koja je odštampana reč ili slovo (ДА/НЕ, М/Ж, šifra) se zaokružuje.

Vrednosti su lični podaci: postoje samo u memoriji tokom zahteva i ne pojavljuju se ni u logu ni u porukama
o greškama (TAPNI_SPEC.md 4.3, 8).
"""

from __future__ import annotations

import logging
import re
from dataclasses import dataclass
from typing import Annotated

import pymupdf
from pydantic import BaseModel, ConfigDict, Field, StrictBool, StrictFloat, StrictInt, StrictStr, ValidationError, model_validator

from .fonts import FillFont
from .layout import box_char
from .models import AnalysisResult, AnalyzedField, PdfFieldPlacement, RectPlacement
from .pdf_input import InputError, OpenedPdf

log = logging.getLogger(__name__)

FONT_NAME = "TapNiFill"
TEXT_COLOR = (0, 0, 0)
MAX_FONT_SIZE = 11.0
MIN_FONT_SIZE = 4.0
PAD = 1.5
# koliko mesto sme da izađe van stranice zbog zaokruživanja koordinata
PAGE_TOLERANCE = 1.0
DATE_RE = re.compile(r"^(\d{4})-(\d{2})-(\d{2})$")
TRUE_VALUES = {"da", "yes", "true", "1", "d", "y"}
FALSE_VALUES = {"ne", "no", "false", "0", "n"}


# --- zahtev (contracts/schemas/fill-request.schema.json) ------------------------------------------------------


class _Strict(BaseModel):
    model_config = ConfigDict(extra="forbid")


FillScalar = Annotated[StrictStr, Field(min_length=1, max_length=4000)] | StrictBool | StrictInt | StrictFloat
FillList = Annotated[list[Annotated[StrictStr, Field(min_length=1, max_length=100)]], Field(max_length=100)]


class FillValue(_Strict):
    field_id: Annotated[str, Field(min_length=1, max_length=50)]
    value: FillScalar | FillList
    text: Annotated[str, Field(min_length=1, max_length=4000)]


class FillRequest(_Strict):
    v: Annotated[int, Field(ge=1, le=1)]
    document_name: Annotated[str, Field(min_length=1, max_length=200)]
    mapping: AnalysisResult
    values: Annotated[list[FillValue], Field(max_length=500)]

    @model_validator(mode="after")
    def _values_match_mapping(self) -> "FillRequest":
        ids = {f.id for f in self.mapping.fields}
        seen: set[str] = set()
        for v in self.values:
            if v.field_id not in ids:
                raise ValueError(f"vrednost za polje '{v.field_id}' koje ne postoji u mapiranju")
            if v.field_id in seen:
                raise ValueError(f"polje '{v.field_id}' ima više od jedne vrednosti")
            seen.add(v.field_id)
        return self


def invalid_request(detail: str) -> InputError:
    return InputError(400, "invalid_request", "Neispravan zahtev", detail)


def parse_request(raw: bytes | str) -> FillRequest:
    """Deo `request`; poruka o grešci imenuje samo mesto u zahtevu, nikad vrednost."""
    try:
        return FillRequest.model_validate_json(raw)
    except ValidationError as ex:
        where = []
        for err in ex.errors(include_input=False, include_url=False):
            loc = "/".join(str(p) for p in err.get("loc", ())) or "(koren)"
            if loc not in where:
                where.append(loc)
        detail = "Deo 'request' ne odgovara šemi fill-request"
        if where:
            detail += " (" + ", ".join(where[:5]) + ")"
        raise invalid_request(detail + ".") from None


class FieldMissing(Exception):
    """Mapiranje upućuje na mesto kog nema u PDF-u; nosi samo `field_id`."""

    def __init__(self, field_id: str, reason: str):
        self.field_id = field_id
        self.reason = reason
        super().__init__(f"{field_id}: {reason}")


# --- crtanje -----------------------------------------------------------------------------------------------------


@dataclass
class Writer:
    doc: pymupdf.Document
    font: FillFont

    def __post_init__(self) -> None:
        self._pages: set[int] = set()

    # Font se ugrađuje jednom po stranici pod istim imenom; na kraju `subset_fonts` zadržava samo upotrebljena slova.
    def _page(self, number: int) -> pymupdf.Page:
        page = self.doc[number]
        if number not in self._pages:
            page.insert_font(fontname=FONT_NAME, fontbuffer=self.font.buffer)
            self._pages.add(number)
        return page

    def _width(self, text: str, size: float) -> float:
        return self.font.font.text_length(text, fontsize=size)

    def text(self, page_no: int, rect: pymupdf.Rect, text: str, multiline: bool = False) -> None:
        text = " ".join(text.split()) if not multiline else text.strip()
        if not text:
            return
        page = self._page(page_no)
        inner = pymupdf.Rect(rect.x0 + PAD, rect.y0, rect.x1 - PAD, rect.y1)
        if inner.width <= 1 or inner.height <= 1:
            inner = pymupdf.Rect(rect)
        if not multiline and "\n" not in text:
            size = min(MAX_FONT_SIZE, inner.height * 0.8)
            natural = self._width(text, 1.0)
            if natural > 0:
                size = min(size, inner.width / natural)
            if size >= max(MIN_FONT_SIZE + 2, min(7.0, inner.height * 0.6)) or inner.height < 2.4 * MIN_FONT_SIZE:
                self._line(page, inner, text, max(size, MIN_FONT_SIZE))
                return
        self._box(page, inner, text)

    def _line(self, page: pymupdf.Page, rect: pymupdf.Rect, text: str, size: float, center: bool = False) -> None:
        f = self.font.font
        asc, desc = f.ascender, -f.descender  # descender je negativan
        height = (asc + desc) * size
        if rect.height > 1.9 * height:
            baseline = (rect.y0 + rect.y1) / 2 + (asc - desc) / 2 * size  # visoka ćelija: sredina
        else:
            baseline = rect.y1 - desc * size  # linija za upis: tekst stoji na liniji
            baseline = max(baseline, rect.y0 + asc * size)
        width = self._width(text, size)
        x = rect.x0 + (rect.width - width) / 2 if center else rect.x0
        page.insert_text((x, baseline), text, fontname=FONT_NAME, fontsize=size, color=TEXT_COLOR)

    def _box(self, page: pymupdf.Page, rect: pymupdf.Rect, text: str) -> None:
        size = MAX_FONT_SIZE
        while size > MIN_FONT_SIZE:
            # probno, bez upisa: insert_textbox vraća negativan ostatak ako tekst ne staje
            shape = page.new_shape()
            if shape.insert_textbox(rect, text, fontname=FONT_NAME, fontsize=size, lineheight=1.1) >= 0:
                break
            size -= 0.5
        page.insert_textbox(rect, text, fontname=FONT_NAME, fontsize=size, lineheight=1.1, color=TEXT_COLOR)

    def char(self, page_no: int, rect: pymupdf.Rect, text: str) -> None:
        """Jedan znak ili kratak deo (dan, mesec, godina) na sredini svog dela."""
        page = self._page(page_no)
        size = min(MAX_FONT_SIZE, rect.height * 0.8)
        natural = self._width(text, 1.0)
        if natural > 0:
            size = min(size, (rect.width - 1) / natural)
        self._line(page, rect, text, max(size, MIN_FONT_SIZE), center=True)

    def mark(self, page_no: int, rect: pymupdf.Rect) -> None:
        """Izbor: „X“ u praznom kvadratiću, a krug oko odštampane reči ili slova."""
        page = self._page(page_no)
        # samo reči čiji je centar u mestu opcije: mesto ima marginu i dodiruje reč iz susednog reda;
        # znak kvadratića („☐“, Wingdings) nije reč, nego mesto za „X“
        words = [
            pymupdf.Rect(w[:4])
            for w in page.get_text("words", clip=rect)
            if w[4].strip() and pymupdf.Point((w[0] + w[2]) / 2, (w[1] + w[3]) / 2) in rect
            and not _box_glyph_at(page, pymupdf.Rect(w[:4]))
        ]
        if words:
            box = pymupdf.Rect(words[0])
            for w in words[1:]:
                box |= w
            # krug je malo veći od reči, ali ne izlazi iz reda opcije (gusta tabela pitanja)
            word = box
            box = pymupdf.Rect(word.x0 - 3, max(word.y0 - 2, rect.y0 - 0.5), word.x1 + 3, min(word.y1 + 2, rect.y1 + 0.5))
            box.y0, box.y1 = min(box.y0, word.y0), max(box.y1, word.y1)
            shape = page.new_shape()
            shape.draw_oval(box)
            shape.finish(color=TEXT_COLOR, fill=None, width=0.9)
            shape.commit()
            return
        self.char(page_no, rect, "X")


def _box_glyph_at(page: pymupdf.Page, word: pymupdf.Rect) -> bool:
    """Reč je samo znak kvadratića (font se gleda zbog Wingdings „q“)."""
    chars = [
        (ch["c"], span.get("font", ""))
        for block in page.get_text("rawdict", clip=word).get("blocks", [])
        for line in block.get("lines", [])
        for span in line.get("spans", [])
        for ch in span.get("chars", [])
        if ch["c"].strip() and pymupdf.Point((ch["bbox"][0] + ch["bbox"][2]) / 2, (ch["bbox"][1] + ch["bbox"][3]) / 2) in word
    ]
    return bool(chars) and all(box_char(c, font) is not None for c, font in chars)


# --- popunjavanje ------------------------------------------------------------------------------------------------


def _date_parts(value) -> tuple[str, str, str] | None:
    if isinstance(value, str):
        m = DATE_RE.match(value)
        if m:
            return m.group(3), m.group(2), m.group(1)
    return None


def _truth(value) -> bool | None:
    if isinstance(value, bool):
        return value
    if isinstance(value, str):
        v = value.strip().lower()
        if v in TRUE_VALUES:
            return True
        if v in FALSE_VALUES:
            return False
    return None


def _chosen_options(field: AnalyzedField, value) -> list:
    """Opcije koje treba označiti; prazna lista ako vrednost ne odgovara nijednoj opciji."""
    options = field.options or []
    if isinstance(value, list):
        wanted = set(value)
        return [o for o in options if o.value in wanted]
    if field.type == "boolean":
        truth = _truth(value)
        if truth is None:
            return []
        values = TRUE_VALUES if truth else FALSE_VALUES
        hit = [o for o in options if o.value.lower() in values]
        if hit:
            return hit[:1]
        # par opcija bez prepoznatih vrednosti: prva je „da“, druga „ne“
        if len(options) == 2:
            return [options[0] if truth else options[1]]
        return []
    return [o for o in options if o.value == str(value)]


def _check_rect(doc: pymupdf.Document, field_id: str, page_no: int, rect) -> pymupdf.Rect:
    if page_no >= doc.page_count:
        raise FieldMissing(field_id, "stranica ne postoji")
    r = pymupdf.Rect(rect)
    page_rect = doc[page_no].rect
    t = PAGE_TOLERANCE
    if r.is_empty or r.x0 < page_rect.x0 - t or r.y0 < page_rect.y0 - t or r.x1 > page_rect.x1 + t or r.y1 > page_rect.y1 + t:
        raise FieldMissing(field_id, "mesto je van stranice")
    return r


def _fill_rect(w: Writer, field: AnalyzedField, placement: RectPlacement, value, text: str) -> None:
    doc = w.doc
    page = placement.page
    rect = _check_rect(doc, field.id, page, placement.rect)
    # izbor: oznaka u mestu izabrane opcije
    if field.options and any(o.rect for o in field.options):
        for o in field.options:
            if o.rect:
                _check_rect(doc, field.id, page, o.rect)
        chosen = _chosen_options(field, value)
        if chosen and all(o.rect for o in chosen):
            for o in chosen:
                w.mark(page, pymupdf.Rect(o.rect))
            return
    if field.type == "boolean" and not field.options:
        # potvrdno polje bez opcija je kvadratić: „X“ samo za „da“
        if _truth(value):
            w.mark(page, rect)
        return
    if placement.segments:
        segs = [_check_rect(doc, field.id, page, s) for s in placement.segments]
        if _fill_segments(w, page, segs, field, value, text):
            return
    w.text(page, rect, text, multiline=field.type == "textarea")


def _fill_segments(w: Writer, page: int, segs: list[pymupdf.Rect], field: AnalyzedField, value, text: str) -> bool:
    parts = _date_parts(value) if field.type == "date" else None
    if parts is not None:
        if len(segs) == 3:
            for seg, part in zip(segs, parts):
                w.char(page, seg, part)
            return True
        digits = "".join(parts)
        if len(segs) == len(digits):
            for seg, ch in zip(segs, digits):
                w.char(page, seg, ch)
            return True
        return False
    chars = [ch for ch in text if not ch.isspace()]
    if not chars or len(chars) > len(segs):
        return False  # ne staje po znak u kvadratić: ceo tekst u mesto
    for seg, ch in zip(segs, chars):
        w.char(page, seg, ch)
    return True


@dataclass(frozen=True)
class WidgetSpot:
    page: int
    rect: pymupdf.Rect
    kind: int
    on_state: str | None
    flags: int


def _widgets_by_name(doc: pymupdf.Document) -> dict[str, list[WidgetSpot]]:
    out: dict[str, list[WidgetSpot]] = {}
    for page in doc:
        for widget in page.widgets():
            if widget.field_name:
                spot = WidgetSpot(page.number, pymupdf.Rect(widget.rect), widget.field_type, _on_state(widget), widget.field_flags or 0)
                out.setdefault(widget.field_name, []).append(spot)
    return out


def _on_state(widget) -> str | None:
    try:
        state = widget.on_state()
    except Exception:
        return None
    if state in (None, False, True, "", "Off"):
        return None
    return str(state)


def _fill_widget(w: Writer, field: AnalyzedField, spots: list[WidgetSpot], value, text: str) -> None:
    kind = spots[0].kind
    if kind in (pymupdf.PDF_WIDGET_TYPE_CHECKBOX, pymupdf.PDF_WIDGET_TYPE_RADIOBUTTON):
        if kind == pymupdf.PDF_WIDGET_TYPE_RADIOBUTTON or field.options:
            chosen = {o.value for o in _chosen_options(field, value)} if field.options else {str(value)}
            for spot in spots:
                if spot.on_state in chosen:
                    w.char(spot.page, spot.rect, "X")
            return
        if _truth(value):
            for spot in spots:
                w.char(spot.page, spot.rect, "X")
        return
    multiline = field.type == "textarea" or bool(spots[0].flags & (1 << 12))
    for spot in spots:
        w.text(spot.page, spot.rect, text, multiline=multiline)


def _remove_widgets(doc: pymupdf.Document) -> None:
    """Poravnanje: vidžeti (okvir, pozadina, interaktivnost) se brišu; ostaje samo upisan tekst."""
    for page in doc:
        widget = page.first_widget
        while widget is not None:
            widget = page.delete_widget(widget)


def fill_document(pdf: OpenedPdf, request: FillRequest, font: FillFont) -> bytes:
    doc = pdf.doc
    fields = {f.id: f for f in request.mapping.fields}
    widgets = _widgets_by_name(doc)
    writer = Writer(doc, font)
    # Prvo provera svih mesta, pa tek onda crtanje: neispravno mapiranje ne daje polupopunjen dokument.
    plan = []
    for item in request.values:
        field = fields[item.field_id]
        if field.source == "ignored":
            continue
        placement = field.placement
        if isinstance(placement, PdfFieldPlacement):
            found = widgets.get(placement.pdf_field_name)
            if not found:
                raise FieldMissing(field.id, "AcroForm polje ne postoji")
            plan.append((field, found, item))
        elif isinstance(placement, RectPlacement):
            _check_rect(doc, field.id, placement.page, placement.rect)
            plan.append((field, None, item))
        else:
            raise FieldMissing(field.id, "mesto upisa nije podržano za PDF")
    for field, found, item in plan:
        if found is not None:
            _fill_widget(writer, field, found, item.value, item.text)
        else:
            _fill_rect(writer, field, field.placement, item.value, item.text)
    _remove_widgets(doc)
    doc.subset_fonts()
    return doc.tobytes(garbage=3, deflate=True)
