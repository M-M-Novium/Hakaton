"""Analiza obrasca: od otvorenog PDF-a do rezultata utvrđenog oblika.

1. Polja: AcroForm ako ih PDF ima, inače raspored običnog PDF-a (`plain.py`).
2. Izvor: potpis, deo za službu i polja kao „broj predmeta“ se ne traže od korisnika (`ignored`).
3. Ključ: poređenje oznake sa sinonimima iz kataloga (`rules.py`); oznaka koja pominje drugu osobu ne dobija
   ključ podnosioca; ako dva polja dobiju isti ključ, zadržava ga bolje poklapanje, a drugo postaje ručni unos.
4. Tip: tip ključa iz kataloga; inače tip iz oblika polja (izbor, okvir, kvadratići) i reči u oznaci.
Obaveznost se ne pretpostavlja (`required: null`).
"""

from __future__ import annotations

import re
import unicodedata
from statistics import median

from .acroform import extract_acroform, has_acroform
from .catalog import Catalog
from .config import ANALYZER_VERSION
from .field_matching import SemanticFieldMatcher
from .fields import RawField, RawOption
from .layout import Rect, is_scanned, read_page, rounded
from .models import AnalysisResult, AnalyzedField, Option, PdfFieldPlacement, RectPlacement
from .pdf_input import OpenedPdf, unreadable_file
from .plain import extract_plain
from .rules import KeyMatcher, Rules
from .text import collapse_spaced_letters, is_cyrillic, normalize, slugify, strip_parenthetical, tidy_label

OPTION_TYPES = {"select", "radio", "multiselect"}

_RULES: Rules | None = None


def default_rules() -> Rules:
    global _RULES
    if _RULES is None:
        _RULES = Rules.load()
    return _RULES


def analyze(
    pdf: OpenedPdf, catalog: Catalog, filename: str | None = None, rules: Rules | None = None,
    *, semantic: SemanticFieldMatcher | None = None,
) -> AnalysisResult:
    rules = rules or default_rules()
    if has_acroform(pdf.doc):
        raw = extract_acroform(pdf.doc, rules)
    else:
        raw = extract_plain(pdf.doc, rules)
    if not raw:
        if all(is_scanned(page) and not page.get_text().strip() for page in pdf.doc):
            raise unreadable_file(
                "Obrazac je skeniran kao slika, bez teksta. Provucite ga kroz prepoznavanje teksta (OCR, npr. u "
                "Adobe Acrobat-u „Prepoznaj tekst“) ili otpremite digitalni PDF."
            )
        raise unreadable_file("U obrascu nisu pronađena polja za popunjavanje.")
    name = document_name(pdf, filename, rules)
    fields = build_fields(raw[:500], catalog, rules, semantic=semantic)
    return AnalysisResult(
        document_type=rules.document_type(name),
        document_name=name,
        analyzer_version=ANALYZER_VERSION,
        fields=fields,
    )


# --------------------------------------------------------------------------------------------------
def build_fields(
    raw: list[RawField], catalog: Catalog, rules: Rules, *, semantic: SemanticFieldMatcher | None = None,
) -> list[AnalyzedField]:
    matcher = KeyMatcher(catalog, rules)
    cyr_doc = is_cyrillic(" ".join(f.label for f in raw))

    # 1. izvor i predlog ključa
    decisions = []
    for f in raw:
        # potpis i polja kao „broj predmeta“ se nikad ne traže od korisnika
        ignored = f.signature or rules.is_ignored_label(f.label)
        match = None if ignored else matcher.match(f.label, f.name)
        if match is not None and not _shape_fits(f, catalog.profile_keys[match.key].type):
            match = None
        # Deo ili stranica za službu: službenik popunjava ono što nije lični podatak podnosioca (šifre, nalazi,
        # odluke); lični podaci (ime, JMBG, adresa…) i tamo dolaze iz profila.
        if f.service and match is None:
            ignored = True
        decisions.append([f, ignored, match])

    if semantic is not None:
        unresolved = [
            i for i, (field, ignored, match) in enumerate(decisions)
            if not ignored and match is None and not field.date_line
            and normalize(field.label) not in rules.auto_today_labels
        ]
        for index, match in semantic.match([raw[i] for i in unresolved], rules).items():
            i = unresolved[index]
            if _shape_fits(raw[i], catalog.profile_keys[match.key].type):
                decisions[i][2] = match

    # 2. isti ključ dobija samo jedno polje: tačno poklapanje pre poklapanja po rečima, pa prvo po redosledu
    best_for_key: dict[str, int] = {}
    for i, (_, _, m) in enumerate(decisions):
        if m is None:
            continue
        j = best_for_key.get(m.key)
        if j is None or (m.quality, m.length) > (decisions[j][2].quality, decisions[j][2].length):
            best_for_key[m.key] = i
    for i, d in enumerate(decisions):
        if d[2] is not None and best_for_key[d[2].key] != i:
            d[2] = None

    # 3. polja rezultata
    out: list[AnalyzedField] = []
    slugs: set[str] = set()
    for n, (f, ignored, m) in enumerate(decisions, start=1):
        options = list(f.options)
        if m is not None:
            source, key = "profile", m.key
            key_def = catalog.profile_keys[key]
            ftype = key_def.type
            if ftype in OPTION_TYPES:
                options = _align_options(options, key_def, cyr_doc or is_cyrillic(f.label))
        else:
            source, key = ("ignored" if ignored else "manual"), None
            ftype = _manual_type(f, rules)
        auto_value = None
        if source == "manual" and ftype == "date" and (f.date_line or normalize(f.label) in rules.auto_today_labels):
            # datum bez opisa („У Нишу, ____ године“, „Датум“) je datum popunjavanja: upisuje ga server
            source, auto_value = "auto", "current_date"
        if ftype not in catalog.field_types:
            ftype = "text"
        slug = None
        if source == "manual":
            slug = _unique(slugify(f.label), slugs)
        field = AnalyzedField(
            id=f"f{n}",
            label=f.label[:200] or f"Polje {n}",
            type=ftype,
            source=source,
            profile_key=key,
            field_slug=slug,
            required=None,
            auto_value=auto_value,
            options=[_option(o) for o in options] if options and ftype in OPTION_TYPES | {"boolean"} and _has_values(options) else None,
            placement=_placement(f),
        )
        out.append(field)
    return out


def _shape_fits(f: RawField, key_type: str) -> bool:
    """Izborno polje sa sopstvenim opcijama ne dobija ključ tipa teksta i obrnuto (npr. lista sa šiframa za „Pol“ je u redu)."""
    shape_is_choice = f.kind in ("choice", "selection_table", "yes_no") or f.type_hint in OPTION_TYPES
    if shape_is_choice:
        return key_type in OPTION_TYPES
    if f.type_hint == "boolean" or f.kind == "checkbox":
        return key_type == "boolean"
    return key_type not in OPTION_TYPES or f.kind in ("line", "lines", "cell", "comb", "acroform")


def _align_options(options: list[RawOption], key_def, cyr: bool) -> list[RawOption]:
    """Opcije obrasca se vezuju za vrednosti iz kataloga po oznaci („Мушки“ -> `male`); mesto oznake ostaje iz obrasca."""
    catalog_opts = key_def.options or ()
    if not options:
        lang = "cyr" if cyr else "lat"
        return [RawOption(o["value"], o["labels"].get(lang) or o["value"]) for o in catalog_opts]
    by_label = {}
    for o in catalog_opts:
        for lbl in o.get("labels", {}).values():
            by_label[normalize(lbl)] = o["value"]
    aligned = []
    for o in options:
        value = by_label.get(normalize(o.label))
        if value is None and len(normalize(o.label)) == 1:
            # „М“ / „Ж“: jedno slovo važi ako tačno jedna opcija iz kataloga počinje njime
            starts = {v for lbl, v in by_label.items() if lbl.startswith(normalize(o.label))}
            value = starts.pop() if len(starts) == 1 else None
        aligned.append(RawOption(value or o.value, o.label, o.rect))
    return aligned


def _manual_type(f: RawField, rules: Rules) -> str:
    if f.type_hint in ("radio", "multiselect", "select", "boolean", "date"):
        return f.type_hint
    hinted = rules.type_hint(f.label)
    if hinted:
        return hinted
    if f.type_hint == "textarea":
        return "textarea"
    if f.kind == "comb" and 2 <= f.cells <= 4:
        return "number"
    return "text"


def _has_values(options: list[RawOption]) -> bool:
    return all(o.value.strip() and o.label.strip() for o in options)


def _option(o: RawOption) -> Option:
    # `rect` se izostavlja kad ga nema (AcroForm); šema dozvoljava samo niz od četiri broja
    if o.rect:
        return Option(value=o.value, label=o.label, rect=rounded(o.rect))
    return Option(value=o.value, label=o.label)


def _placement(f: RawField):
    if f.pdf_field_name:
        return PdfFieldPlacement(pdf_field_name=f.pdf_field_name)
    if len(f.segments) >= 2:
        return RectPlacement(page=f.page, rect=rounded(f.rect), segments=[rounded(s) for s in f.segments])
    return RectPlacement(page=f.page, rect=rounded(f.rect))


def _unique(slug: str, used: set[str]) -> str:
    base, n = slug, 2
    while slug in used:
        suffix = f"_{n}"
        slug = base[: 40 - len(suffix)] + suffix
        n += 1
    used.add(slug)
    return slug


# --------------------------------------------------------------------------------------------------
def document_name(pdf: OpenedPdf, filename: str | None, rules: Rules | None = None) -> str:
    """Naziv: najveći naslov na prvoj stranici (bez naziva ustanove), pa naslov iz metapodataka, pa naziv fajla."""
    rules = rules or default_rules()
    heading = _heading_name(pdf, rules)
    if heading:
        return heading
    title = re.sub(r"^microsoft (word|excel) - ", "", (pdf.title or "").strip(), flags=re.IGNORECASE)
    title = re.sub(r"\.(docx?|xlsx?|odt)$", "", title, flags=re.IGNORECASE).strip()
    if title and not _looks_generated(title):
        return title[:200]
    if filename:
        stem = re.sub(r"\.pdf$", "", filename.strip(), flags=re.IGNORECASE)
        stem = re.sub(r"[_\-]+", " ", stem).strip()
        if stem:
            return stem[:200]
    return "Obrazac"


def _heading_name(pdf: OpenedPdf, rules: Rules) -> str | None:
    if pdf.page_count < 1:
        return None
    layout = read_page(pdf.doc[0])
    phrases = [p for p in layout.phrases if p.rect[1] < 0.5 * layout.height and sum(ch.isalpha() for ch in p.text) >= 4]
    if not phrases:
        return None
    body = median(p.size for p in layout.phrases)
    def upper(text: str) -> bool:
        letters = [ch for ch in strip_parenthetical(text) if ch.isalpha()]
        return len(letters) >= 4 and all(ch.isupper() for ch in letters)

    cands = [
        p for p in phrases
        if (p.size >= body + 1.5 or (p.bold and upper(p.text) and p.size >= body))
        and not rules.is_institution_text(p.text) and ":" not in p.text
        and max((len(w) for w in collapse_spaced_letters(p.text).split()), default=0) >= 4
    ]
    if not cands:
        return None
    top = max(cands, key=lambda p: (round(p.size), -p.rect[1]))
    lines = [top]
    for p in sorted(phrases, key=lambda p: p.rect[1]):
        last = lines[-1]
        if p is not last and 0 <= p.rect[1] - last.rect[3] <= 0.9 * last.size and p.size >= top.size - 3 and (p.bold or p.size >= body + 1):
            if p.rect[1] > last.rect[1] and not rules.is_institution_text(p.text):
                lines.append(p)
    text = " ".join(collapse_spaced_letters(p.text) for p in lines)
    return tidy_label(strip_parenthetical(text)) or None


def _looks_generated(title: str) -> bool:
    # „Microsoft Word - Dokument1“, „??20“ i slični naslovi koje upiše alat, a ne autor
    if title.lower().startswith("microsoft word") or title.endswith(("...", "…")):
        return True
    letters = sum(1 for ch in title if unicodedata.category(ch).startswith("L"))
    return letters < 3
