"""Polja običnog PDF-a (bez AcroForm-a), po pravilima rasporeda.

Mesta za upis:
- linija `____` u tekstu ili nacrtana linija; oznaka je natpis ispod („(бр. индекса)“), tekst levo („Број индекса“)
  ili tekst iznad („ИМЕ И ПРЕЗИМЕ СТУДЕНТА“); više linija jedna ispod druge bez svoje oznake je jedno duže polje;
- niz kvadratića (JMBG, godina);
- prazna ćelija tabele (oznaka je ćelija levo ili zaglavlje kolone) i ćelija „ДА  НЕ“;
- veliki prazan okvir (duži tekst);
- lista ponuđenih odgovora sa šiframa („Мушки ...... 1“) i tabela iz koje se bira zaokruživanjem;
- kvadratići za označavanje (znak „☐“, Wingdings, mali nacrtan kvadrat): kvadratići jedne ćelije, jednog reda
  ili redova jedan ispod drugog su jedan izbor; jedan kvadratić je potvrdno polje; linija odmah posle opcije
  („drugo: ____“, „odluka od ____“) je posebno polje za upis uz tu opciju.

Ne ulaze: numerisane tabele praznih redova (tip `array` je van MVP-a) i linije bez oznake. Polja u delu koji
popunjava služba i linije za potpis se vraćaju, ali ih `analysis.py` označava kao polja koja se ne traže.
"""

from __future__ import annotations

import re
from dataclasses import dataclass

import pymupdf

from .fields import RawField, RawOption
from .layout import Blank, Box, Cell, PageLayout, Phrase, Rect, Table, center, inside, overlap_x, overlap_y, read_page, union
from .rules import Rules
from .text import is_cyrillic, letter_count, normalize, slugify, strip_parenthetical, tidy_label

NUMBERED = re.compile(r"^\s*\d{1,2}\.\s*\S")
LETTERED = re.compile(r"^\s*[а-шa-zђјљњћџ]\)\s*", re.IGNORECASE)
BOX_TEXT_REACH = 10.0  # najveći razmak između kvadratića i teksta opcije


@dataclass
class Heading:
    text: str
    rect: Rect


@dataclass
class BoxOption:
    box: Box
    phrase: Phrase | None  # tekst opcije uz kvadratić
    blank: Blank | None = None  # linija za upis odmah posle teksta opcije („drugo: ____“)
    header: str | None = None  # oznaka iz zaglavlja kolone, kad kvadratić u ćeliji nema svoj tekst


@dataclass
class BoxGroup:
    options: list[BoxOption]
    rows: list[list[Box]]
    table: Table | None = None
    cell: Cell | None = None
    row_cells: list[Cell] | None = None  # izbor preko više ćelija reda („Да | Не“ u kolonama)


def extract_plain(doc: pymupdf.Document, rules: Rules) -> list[RawField]:
    fields: list[RawField] = []
    for page in doc:
        fields.extend(PageReader(read_page(page), rules).fields())
    return fields


class PageReader:
    def __init__(self, layout: PageLayout, rules: Rules):
        self.L = layout
        self.rules = rules
        self.option_phrases = {id(c.label) for c in layout.choices} | {id(c.code) for c in layout.choices}
        self.headings = self._headings()
        self.service_ranges = self._service_ranges()
        self.boxed_cells: set[int] = set()  # ćelije sa kvadratićima: nisu oznake ni mesta za upis
        self.used_blanks: set[int] = set()  # linije koje pripadaju opciji uz kvadratić
        self.box_fields = self._box_fields()

    # ---------------------------------------------------------------------------------------------
    def fields(self) -> list[RawField]:
        out: list[RawField] = list(self.box_fields)
        out += self._table_fields()
        out += self._choice_fields()
        out += self._letter_choices()
        table_rects = [t.rect for t in self.L.tables]
        out += self._blank_fields(table_rects)
        for f in out:
            f.page = self.L.number
            if any(start < f.rect[1] < end for start, end in self.service_ranges):
                f.service = True
        out.sort(key=lambda f: (round(f.rect[1] / 4), f.rect[0]))
        return _dedupe(out)

    # --- naslovi delova i deo za službu -------------------------------------------------------------
    def _headings(self) -> list[Heading]:
        result = []
        phrases = sorted(self.L.phrases, key=lambda p: (p.rect[1], p.rect[0]))
        for p in phrases:
            if not NUMBERED.match(p.text) or id(p) in self.option_phrases or letter_count(p.text) < 3:
                continue
            text, rect = p.text, p.rect
            # naslov u više redova: sledeći red iste kolone, odmah ispod, velikim slovima ili podebljan
            while True:
                nxt = [
                    q for q in phrases
                    if q is not p and -4 <= q.rect[1] - rect[3] <= 0.8 * q.size and q.rect[1] > rect[1] + 2 and abs(q.rect[0] - rect[0]) <= 25
                    and (q.is_upper or q.bold) and not NUMBERED.match(q.text) and not LETTERED.match(q.text)
                    and id(q) not in self.option_phrases
                ]
                if not nxt:
                    break
                q = nxt[0]
                text, rect = f"{text} {q.text}", union(rect, q.rect)
                p = q
            result.append(Heading(text, rect))
        return result

    def _service_ranges(self) -> list[tuple[float, float]]:
        """Delovi strane koje popunjava služba: od naslova dela za službu do naslova dela za korisnika
        („ПОПУЊАВА ДАВАЛАЦ“) ili do kraja strane; napomena „ову страну попуњава службено лице“ važi za celu stranu."""
        data = self.rules.data
        if any(self.rules.contains_any(p.text, data.get("service_page_phrases", [])) for p in self.L.phrases):
            return [(-1.0, self.L.height + 1)]
        starts = sorted(
            p.rect[1] - 2 for p in self.L.phrases
            if (p.is_upper or p.bold) and self.rules.is_service_heading(p.text)
            # na prvoj strani okvir za službu pri vrhu (broj prijave, datum) ne znači da je ostatak za službu
            and (self.L.number > 0 or p.rect[1] > 0.25 * self.L.height)
        )
        ends = sorted(
            p.rect[1] - 2 for p in self.L.phrases if self.rules.contains_any(p.text, data.get("user_section_phrases", []))
        )
        ranges = []
        for start in starts:
            if ranges and start < ranges[-1][1]:
                continue
            end = next((e for e in ends if e > start), self.L.height + 1)
            ranges.append((start, end))
        return ranges

    def _heading_of(self, p: Phrase) -> Heading | None:
        return next((h for h in self.headings if inside(center(p.rect), h.rect, 1)), None)

    def _heading_above(self, r: Rect, max_dist: float = 170) -> Heading | None:
        best = None
        for h in self.headings:
            dist = r[1] - h.rect[3]
            if -2 <= dist <= max_dist and abs(h.rect[0] - r[0]) <= 90 and h.rect[0] <= r[2]:
                if best is None or h.rect[3] > best.rect[3]:
                    best = h
        return best

    # --- oznake -----------------------------------------------------------------------------------
    def _same_line(self, p: Phrase, r: Rect) -> bool:
        return overlap_y(p.rect, r) >= 0.4 * min(p.rect[3] - p.rect[1], r[3] - r[1])

    def _left_label(self, r: Rect, blanks: list[Rect]) -> Phrase | None:
        best = None
        for p in self.L.phrases:
            if id(p) in self.option_phrases or not self._same_line(p, r):
                continue
            gap = r[0] - p.rect[2]
            if -3 <= gap <= 260 and letter_count(p.text) >= 2:
                cy = (r[1] + r[3]) / 2
                between = any(
                    b is not r and p.rect[2] - 1 <= b[0] and b[2] <= r[0] + 1 and overlap_y(b, r) > 0 for b in blanks
                ) or any(p.rect[2] - 1 <= x <= r[0] - 2 and y0 <= cy <= y1 for x, y0, y1 in self.L.v_lines)
                if not between and (best is None or p.rect[2] > best.rect[2]):
                    best = p
        return best

    def _caption(self, r: Rect) -> Phrase | None:
        best = None
        for p in self.L.phrases:
            if id(p) in self.option_phrases:
                continue
            dy = p.rect[1] - r[3]
            cx = center(p.rect)[0]
            small = p.size < self.L.body_size - 0.5 or p.text.lstrip().startswith("(") or LETTERED.match(p.text)
            if -2 <= dy <= 11 and r[0] - 15 <= cx <= r[2] + 15 and small and letter_count(p.text) >= 2:
                if best is None or dy < best.rect[1] - r[3]:
                    best = p
        return best

    def _above(self, r: Rect, max_dist: float = 34) -> Phrase | None:
        """Najbliži tekst iznad. Za nisko mesto (linija) meri se od dna, za visoko (okvir, tabela) od vrha;
        uvodna rečenica koja se završava dvotačkom sme da bude i nešto dalje."""
        tall = r[3] - r[1] > 20
        best, best_d = None, 1e9
        for p in self.L.phrases:
            if id(p) in self.option_phrases or letter_count(p.text) < 2:
                continue
            d = (r[1] - p.rect[3]) if tall else (r[3] - p.rect[3])
            low = -2 if tall else 4
            limit = max_dist + (26 if p.text.rstrip().endswith(":") else 0)
            pw = p.rect[2] - p.rect[0]
            over = overlap_x(p.rect, r) >= 0.5 * min(pw, r[2] - r[0]) or (r[0] - 25 <= p.rect[0] <= r[2] and pw <= 2 * (r[2] - r[0]))
            if low <= d <= limit and over:
                if d < best_d:
                    best, best_d = p, d
        return best

    def _phrase_between(self, upper: Rect, lower: Rect) -> bool:
        band = (min(upper[0], lower[0]), upper[3] - 1, max(upper[2], lower[2]), lower[1] + 1)
        return any(inside(center(p.rect), band) for p in self.L.phrases)

    # --- kvadratići za označavanje ------------------------------------------------------------------
    def _box_text(self, box: Box, side: str) -> Phrase | None:
        """Tekst odmah desno (ili levo) od kvadratića, u istom redu."""
        r = box.rect
        best = None
        for p in self.L.phrases:
            if id(p) in self.option_phrases or not self._same_line(p, r) or not any(ch.isalnum() for ch in p.text):
                continue
            gap = p.rect[0] - r[2] if side == "right" else r[0] - p.rect[2]
            if -1 <= gap <= BOX_TEXT_REACH and (best is None or gap < best[0]):
                best = (gap, p)
        return best[1] if best else None

    def _blank_after(self, r: Rect) -> Blank | None:
        """Linija `____` koja počinje odmah posle teksta ili kvadratića („drugo: ____“)."""
        for b in self.L.blanks:
            if b.kind in ("underscore", "date") and overlap_y(b.rect, r) > 0.4 * (r[3] - r[1]) and -1 <= b.rect[0] - r[2] <= 8:
                return b
        return None

    def _cell_at(self, point: tuple[float, float]) -> tuple[Table, Cell] | tuple[None, None]:
        for t in self.L.tables:
            for c in t.cells:
                if inside(point, c.rect):
                    return t, c
        return None, None

    def _header(self, rows: list[list[Cell]]) -> list[Cell] | None:
        return rows[0] if len(rows) > 1 and not any(c.empty for c in rows[0]) else None

    def _cell_label(self, table: Table, cell: Cell) -> str | None:
        """Oznaka ćelije: najbliža popunjena ćelija levo. U tabeli sa zaglavljem i bar tri kolone oznaka je
        „<prvi stubac reda> – <zaglavlje kolone>“ („Član tima 1 – Potpis“, „Izvorni kod – Napomena“)."""
        rows = table.rows()
        header = self._header(rows)
        row = next((r for r in rows if any(c is cell for c in r)), None)
        if row is None:
            return None
        idx = next(k for k, c in enumerate(row) if c is cell)
        left = next(
            (row[k] for k in range(idx - 1, -1, -1) if not row[k].empty and id(row[k]) not in self.boxed_cells), None
        )
        col = None
        if header is not None and row is not header:
            col = max(header, key=lambda hc: overlap_x(hc.rect, cell.rect))
            col = col if overlap_x(col.rect, cell.rect) > 0 and col is not cell else None
        first = row[0]
        if (
            col is not None and len(header) >= 3 and first is not cell and not first.empty
            and id(first) not in self.boxed_cells
        ):
            return f"{tidy_label(first.text)} – {tidy_label(strip_parenthetical(col.text))}"
        if left is not None:
            return left.text
        return strip_parenthetical(col.text) if col is not None else None

    def _row_lead(self, row: list[Box]) -> Phrase | None:
        """Uvod pitanja u istom redu, levo od prvog kvadratića („Pol:  ☐ M  ☐ Ž“)."""
        first = row[0].rect
        cands = [
            p for p in self.L.phrases
            if id(p) not in self.option_phrases and self._same_line(p, first) and p.rect[2] <= first[0] + 1
            and first[0] - p.rect[2] <= 200 and letter_count(p.text) >= 2
        ]
        return max(cands, key=lambda p: p.rect[2]) if cands else None

    def _is_lead(self, p: Phrase) -> bool:
        return id(p) not in self.option_phrases and (bool(NUMBERED.match(p.text)) or p.text.rstrip().endswith(":"))

    def _continues(self, group: BoxGroup, row: list[Box]) -> bool:
        """Red kvadratića nastavlja izbor iznad: odmah ispod, poravnat sa prvim kvadratićem izbora, bez novog
        pitanja između i bez svog uvoda u redu."""
        last = group.rows[-1]
        top = min(b.rect[1] for b in row)
        bottom = max(b.rect[3] for b in last)
        if not 0 <= top - bottom <= 2.6 * self.L.body_size:
            return False
        if abs(row[0].rect[0] - group.rows[0][0].rect[0]) > 6 or self._row_lead(row) is not None:
            return False
        return not any(
            self._is_lead(p) for p in self.L.phrases if p.rect[1] >= bottom - 1 and p.rect[3] <= top + 1
        )

    def _label_above(self, row: list[Box]) -> str | None:
        """Pitanje iznad prvog reda izbora („4.4. Primopredaja je:“ pa opcije ispod)."""
        first = row[0].rect
        best, best_d = None, 1e9
        for p in self.L.phrases:
            if id(p) in self.option_phrases or letter_count(p.text) < 2:
                continue
            d = first[1] - p.rect[3]
            limit = 30 + (26 if p.text.rstrip().endswith(":") else 0)
            if -2 <= d <= limit and p.rect[0] <= first[0] + 20 and p.rect[2] >= first[0] - 10 and d < best_d:
                best, best_d = p, d
        if best is None:
            return None
        heading = self._heading_of(best)
        return heading.text if heading is not None else best.text

    def _box_groups(self) -> list[BoxGroup]:
        boxes = self.L.boxes
        rows: list[list[Box]] = []
        for b in boxes:
            row = next((r for r in rows if overlap_y(r[0].rect, b.rect) > 0.5 * (b.rect[3] - b.rect[1])), None)
            if row is None:
                rows.append([b])
            else:
                row.append(b)
        for row in rows:
            row.sort(key=lambda b: b.rect[0])

        # strana teksta: „☐ Da  ☐ Ne“ (tekst desno) ili „Da ☐  Ne ☐“ (tekst levo, kad poslednji kvadratić nema tekst desno)
        options: dict[int, BoxOption] = {}
        for row in rows:
            last = row[-1]
            side = "left" if self._box_text(last, "right") is None and self._box_text(last, "left") is not None else "right"
            for b in row:
                p = self._box_text(b, side)
                blank = self._blank_after(p.rect if p is not None else b.rect) if side == "right" or p is None else None
                options[id(b)] = BoxOption(b, p, blank)
        for o in options.values():
            if o.phrase is not None:
                self.option_phrases.add(id(o.phrase))

        groups: list[BoxGroup] = []
        by_cell: dict[int, BoxGroup] = {}
        loose: BoxGroup | None = None
        for row in rows:
            free: list[Box] = []
            for b in row:
                table, cell = self._cell_at(center(b.rect))
                if cell is None:
                    free.append(b)
                    continue
                g = by_cell.get(id(cell))
                if g is None:
                    g = by_cell[id(cell)] = BoxGroup([], [], table, cell)
                    groups.append(g)
                    self.boxed_cells.add(id(cell))
                g.options.append(options[id(b)])
            if not free:
                continue
            if loose is not None and self._continues(loose, free):
                loose.rows.append(free)
                loose.options += [options[id(b)] for b in free]
            else:
                loose = BoxGroup([options[id(b)] for b in free], [free])
                groups.append(loose)
        return self._merge_row_cells(groups)

    def _merge_row_cells(self, groups: list[BoxGroup]) -> list[BoxGroup]:
        """Tabela pitanja sa kolonama odgovora („Pitanje | Da | Ne“, kvadratić u svakoj koloni): kvadratići bez
        teksta iz istog reda tabele su jedan izbor, a oznake opcija su zaglavlja kolona."""
        out: list[BoxGroup] = []
        merged: dict[tuple[int, int], BoxGroup] = {}
        for g in groups:
            lone = g.cell is not None and len(g.options) == 1 and g.options[0].phrase is None
            header = self._header(g.table.rows()) if lone else None
            if not lone or header is None:
                out.append(g)
                continue
            col = max(header, key=lambda hc: overlap_x(hc.rect, g.cell.rect))
            if overlap_x(col.rect, g.cell.rect) <= 0 or col is g.cell:
                out.append(g)
                continue
            g.options[0].header = strip_parenthetical(col.text)
            key = (id(g.table), round(g.cell.rect[1]))
            if key in merged:
                m = merged[key]
                m.options += g.options
                m.row_cells.append(g.cell)
            else:
                g.row_cells = [g.cell]
                merged[key] = g
                out.append(g)
        return out

    def _box_fields(self) -> list[RawField]:
        if not self.L.boxes:
            return []
        cyr = is_cyrillic(" ".join(p.text for p in self.L.phrases))
        fields: list[RawField] = []
        for g in self._box_groups():
            if g.row_cells and len(g.row_cells) > 1:
                label = self._row_label(g.table, g.row_cells)
            elif g.cell is not None:
                label = self._cell_label(g.table, g.cell)
            else:
                lead = self._row_lead(g.rows[0])
                label = lead.text if lead is not None else self._label_above(g.rows[0])
            label = tidy_label(label) if label and letter_count(label) >= 2 else None
            texts = [tidy_label(o.phrase.text) if o.phrase is not None else (o.header or "") for o in g.options]
            rect = g.options[0].box.rect
            for o in g.options:
                rect = union(rect, o.box.rect)
                if o.phrase is not None:
                    rect = union(rect, o.phrase.rect)
            if g.cell is not None and not g.row_cells and len(g.options) > 1:
                rect = g.cell.rect  # izbor zauzima svoju ćeliju; redosled polja u redu tabele ide po kolonama

            if len(g.options) == 1:
                text = texts[0]
                name = f"{label} – {text}" if label and text else label or text
                if not name or letter_count(name) < 2:
                    continue
                fields.append(RawField(name, self.L.number, g.options[0].box.rect, "checkbox", "boolean"))
                base = name
            else:
                opts: list[RawOption] = []
                for k, (o, text) in enumerate(zip(g.options, texts), start=1):
                    short = _short_option(text) or (f"Опција {k}" if cyr else f"Opcija {k}")
                    value = self._answer_value(short) or slugify(short)
                    while any(x.value == value for x in opts):
                        value = f"{value}_{k}"
                    opts.append(RawOption(value, short, o.box.rect))
                name = label or ("Избор" if cyr else "Izbor")
                multi = self.rules.contains_any(name, self.rules.data["multiselect_hints"])
                fields.append(RawField(name, self.L.number, rect, "choice", "multiselect" if multi else "radio", options=opts))
                base = tidy_label(strip_parenthetical(label)) if label else None

            for o, text in zip(g.options, texts):
                if o.blank is not None:
                    fields.append(self._companion(o, text, base, cyr))
        return fields

    def _row_label(self, table: Table, cells: list[Cell]) -> str | None:
        row = next((r for r in table.rows() if any(c is cells[0] for c in r)), [])
        labels = [c for c in row if not c.empty and id(c) not in self.boxed_cells and c.rect[2] <= cells[0].rect[0] + 1]
        return max(labels, key=lambda c: len(c.text)).text if labels else None

    def _companion(self, o: BoxOption, text: str, base: str | None, cyr: bool) -> RawField:
        """Polje za upis uz opciju: „drugo: ____“ -> „Način predaje – drugo“; „odluka o prigovoru od ____“ je datum."""
        blank = o.blank
        self.used_blanks.add(id(blank))
        clause = tidy_label(re.split(r"[,;]", text)[-1]) if text else ""
        if not clause:
            clause = "упис" if cyr else "upis"
        label = f"{base} – {clause}" if base and normalize(base) != normalize(clause) else clause
        words = normalize(clause).split()
        raw = o.phrase.text.rstrip() if o.phrase is not None else ""
        is_date = (
            blank.kind == "date" or self.rules.type_hint(clause) == "date"
            or (bool(words) and words[-1] in ("od", "do") and not raw.endswith(":") and blank.rect[2] - blank.rect[0] <= 75)
        )
        return RawField(
            label, self.L.number, blank.rect, "option_line", "date" if is_date else None, segments=list(blank.segments)
        )

    # --- linije ----------------------------------------------------------------------------------
    def _line_candidates(self, table_rects: list[Rect]) -> list[Blank]:
        blanks = [b for b in self.L.blanks if id(b) not in self.used_blanks]
        for y, x0, x1 in self.L.h_lines:
            rect = (x0, y - 13, x1, y)
            # mesto za pisanje iznad linije mora biti prazno; inače je linija ivica okvira ili tabele
            writing_area = (x0, y - 12, x1, y - 1)
            covered = sum(overlap_x(p.rect, writing_area) for p in self.L.phrases if overlap_y(p.rect, writing_area) > 2)
            if covered > 0.25 * (x1 - x0):
                continue
            if any(overlap_x(b.rect, rect) > 0.5 * (x1 - x0) and abs(b.rect[3] - y) <= 8 for b in self.L.blanks):
                continue  # ista linija je već nađena kao `____`
            # linija ispod teksta (podvučen tekst, razlomak „ФИБ/САФ“) ili ivica okvira oko pasusa
            under_text = any(
                -7 <= y - p.rect[3] <= 2 and overlap_x(p.rect, rect) >= 0.5 * (p.rect[2] - p.rect[0])
                for p in self.L.phrases
            )
            box_edge = sum(
                overlap_x(p.rect, rect) for p in self.L.phrases if 0 <= p.rect[1] - y <= 9
            ) > 0.6 * (x1 - x0)
            if under_text or (box_edge and self._left_label(rect, []) is None):
                continue
            blanks.append(Blank("line", rect))
        return sorted(blanks, key=lambda b: (b.rect[1], b.rect[0]))

    def _blank_fields(self, table_rects: list[Rect]) -> list[RawField]:
        blanks = self._line_candidates(table_rects)
        rects = [b.rect for b in blanks]
        cyr = is_cyrillic(" ".join(p.text for p in self.L.phrases))

        # 1. sopstvena oznaka: datum, natpis ispod ili tekst levo
        info = []
        for b in blanks:
            own, how, hint = None, None, None
            left = self._left_label(b.rect, rects)
            caption = self._caption(b.rect)
            if left is not None and self._is_date_lead(left.text):
                own, how, hint = ("Датум" if cyr else "Datum"), "date", "date"
            elif b.kind == "date" and left is not None:
                own, how, hint = left.text, "left", "date"
            elif b.inline:
                how = "inline"
            elif left is None and caption is None and (unit := self._unit_right(b.rect)) is not None:
                line_label = self._left_label(b.rect, [])
                if line_label is not None:
                    own, how, hint = f"{tidy_label(line_label.text)} ({unit})", "left", "number"
            elif caption is not None:
                own, how = caption.text, "caption"
            elif left is not None:
                own, how = left.text, "left"
            info.append([b, own, how, hint])

        # 2. nastavak: linija odmah ispod, bez svoje oznake i bez teksta između -> isto polje
        merged: list[list] = []
        for item in info:
            b, own, how, hint = item
            prev = next(
                (
                    m for m in reversed(merged)
                    if overlap_x(m[0].rect, b.rect) >= 0.6 * min(b.rect[2] - b.rect[0], m[0].rect[2] - m[0].rect[0])
                    and m[0].rect[3] <= b.rect[1] + 1
                ),
                None,
            )
            if (
                prev is not None and how is None and b.kind not in ("comb", "date") and prev[0].kind not in ("comb", "date")
                and 0 <= b.rect[1] - prev[0].rect[3] <= 30
                and overlap_x(prev[0].rect, b.rect) >= 0.6 * min(b.rect[2] - b.rect[0], prev[0].rect[2] - prev[0].rect[0])
                and not self._phrase_between(prev[0].rect, b.rect)
            ):
                if abs(b.rect[0] - prev[0].rect[0]) <= 15 and abs(b.rect[2] - prev[0].rect[2]) <= 15:
                    prev[0] = Blank(prev[0].kind, union(prev[0].rect, b.rect), cells=prev[0].cells, segments=prev[0].segments)
                    if len(prev) == 4:
                        prev.append("lines")
                # Drugačije široka linija ispod je nastavak za dug tekst; spajanje bi prekrilo oznaku, pa se
                # vrednost upisuje u prvu liniju.
                continue
            merged.append(list(item))

        fields: list[RawField] = []
        inline_count: dict[int, int] = {}
        for item in merged:
            b, own, how, hint = item[:4]
            multi = len(item) > 4
            r = b.rect
            heading = self._heading_above(r)
            label = None
            signature = False
            if how == "inline":
                label = self._line_text(r)
                inline_count[round(r[1])] = inline_count.get(round(r[1]), 0) + 1
                label = f"{label} ({inline_count[round(r[1])]})" if label else None
            elif how == "caption":
                generic = own.lstrip().startswith("(") or bool(LETTERED.match(own))
                label = f"{tidy_label(heading.text)} – {tidy_label(own)}" if heading and generic else own
            elif how in ("left", "date"):
                label = own
            else:
                above = self._above(r)
                if above is not None:
                    own_heading = self._heading_of(above)
                    if own_heading is not None:
                        label = own_heading.text
                    else:
                        label = above.text
                        long_line = (r[2] - r[0]) >= 0.7 * self.L.width
                        if long_line and not above.text.rstrip().endswith(":"):
                            label = None  # razdvajanje delova obrasca, a ne polje
                        elif self.rules.is_signature_role(above.text):
                            signature = True
                elif heading is not None and r[1] - heading.rect[3] <= 60:
                    label = heading.text
                else:
                    # kvadratići desno od naslova pitanja („5. КАЛЕНДАРСКА ГОДИНА ...  |_|_|_|_|“)
                    side = [
                        h for h in self.headings
                        if 0 <= r[1] - h.rect[3] <= 40 and h.rect[0] < r[0] and r[0] - h.rect[2] <= 120
                    ]
                    if side:
                        label = max(side, key=lambda h: h.rect[3]).text
            if not label or letter_count(label) < 2:
                continue
            kind = "comb" if b.kind == "comb" else "lines" if multi else "line"
            type_hint = hint or ("date" if b.kind == "date" else "textarea" if multi else None)
            if b.kind == "comb" and b.cells == 1 and how == "left" and not own.rstrip().endswith(":"):
                kind, type_hint = "checkbox", "boolean"
            fields.append(
                RawField(
                    label=tidy_label(label), page=self.L.number, rect=r, kind=kind,
                    type_hint=type_hint, signature=signature, cells=b.cells,
                    segments=list(b.segments), date_line=(how == "date"),
                )
            )
        return self._group_checkboxes(fields)

    def _group_checkboxes(self, fields: list[RawField]) -> list[RawField]:
        """„Тип давања:  Стандардно |__|  Аферезно |__|“: kvadratići u istom redu posle zajedničkog uvoda su izbor."""
        out: list[RawField] = []
        used: set[int] = set()
        boxes = [f for f in fields if f.kind == "checkbox"]
        for f in fields:
            if id(f) in used:
                continue
            if f.kind != "checkbox":
                out.append(f)
                continue
            row = [g for g in boxes if id(g) not in used and overlap_y(g.rect, f.rect) > 0.5 * (f.rect[3] - f.rect[1])]
            row.sort(key=lambda g: g.rect[0])
            lead = None
            if len(row) >= 2 and ":" in row[0].label:
                # uvod i prva opcija su u istoj frazi („Тип давања:  Стандардно“)
                lead_text, first = row[0].label.split(":", 1)
                if letter_count(lead_text) >= 2 and letter_count(first) >= 2:
                    row[0].label = tidy_label(first)
                    lead = Phrase(lead_text, row[0].rect, self.L.body_size, False, -1)
            if lead is None and len(row) >= 2:
                cands = [
                    p for p in self.L.phrases
                    if self._same_line(p, f.rect) and p.rect[2] <= row[0].rect[0] and p.text.rstrip().endswith(":")
                ]
                lead = max(cands, key=lambda p: p.rect[2]) if cands else None
            if lead is None:
                used.add(id(f))
                out.append(f)
                continue
            options = [RawOption(slugify(g.label), g.label, g.rect) for g in row]
            rect = row[0].rect
            for g in row[1:]:
                rect = union(rect, g.rect)
            used.update(id(g) for g in row)
            out.append(RawField(tidy_label(lead.text), self.L.number, rect, "choice", "radio", options=options))
        return out

    def _unit_right(self, r: Rect) -> str | None:
        for p in self.L.phrases:
            if self._same_line(p, r) and 0 <= p.rect[0] - r[2] <= 30:
                if normalize(p.text) in ("din", "dinara", "rsd", "eur", "evra", "espb"):
                    return p.text.strip()
        return None

    def _is_date_lead(self, text: str) -> bool:
        norm = normalize(text)
        return bool(re.fullmatch(r"(u [a-z]+( dana)?|dana|datum)", norm))

    def _line_text(self, r: Rect) -> str:
        parts = sorted(
            [(p.rect[0], p.text) for p in self.L.phrases if self._same_line(p, r)]
            + [(b.rect[0], "…") for b in self.L.blanks if b.kind == "underscore" and overlap_y(b.rect, r) > 0]
        )
        text = ""
        for _, t in parts:
            text += t if (t == "…" or text.endswith("…") or t.startswith("/")) else f" {t}"
        return re.sub(r"\s+", " ", text).strip()

    # --- tabele ----------------------------------------------------------------------------------
    def _table_fields(self) -> list[RawField]:
        out: list[RawField] = []
        blank_centers = [center(b.rect) for b in self.L.blanks]
        for t in self.L.tables:
            cells = t.cells
            if len(cells) == 1:
                c = cells[0]
                h = c.rect[3] - c.rect[1]
                if c.empty and h >= 25 and not any(inside(bc, c.rect) for bc in blank_centers):
                    above = self._above(c.rect, max_dist=30)
                    if above is not None:
                        out.append(RawField(tidy_label(above.text), self.L.number, c.rect, "box", "textarea"))
                continue
            rows = t.rows()
            numbered = sum(
                1 for row in rows
                if re.fullmatch(r"\d{1,2}\.?", row[0].text.strip())
                and all(c.empty or re.fullmatch(r"\d{1,2}\.?", c.text.strip()) for c in row[1:])
            )
            if numbered >= 3:
                continue  # tabela sa redovima za upis više stavki (tip `array`, van MVP-a)
            selection = self._selection_table(t, rows)
            if selection is not None:
                out.append(selection)
                continue
            answered = self._questionnaire(rows)
            if answered:
                out.extend(answered)
                continue
            for row in rows:
                labels_in_row: dict[str, int] = {}
                pending: list[tuple] = []
                for idx, c in enumerate(row):
                    if id(c) in self.boxed_cells or any(inside(bc, c.rect) for bc in blank_centers):
                        continue
                    if not c.empty:
                        left = next(
                            (row[k] for k in range(idx - 1, -1, -1) if not row[k].empty and id(row[k]) not in self.boxed_cells),
                            None,
                        )
                        yn = self._yes_no(c)
                        if yn is not None and left is not None:
                            pending.append((left.text, c.rect, "yes_no", yn))
                        continue
                    label = self._cell_label(t, c)
                    if label:
                        pending.append((label, c.rect, "cell", None))
                for label, _, _, _ in pending:
                    labels_in_row[label] = labels_in_row.get(label, 0) + 1
                seen: dict[str, int] = {}
                for label, rect, kind, opts in pending:
                    text = tidy_label(label)
                    if labels_in_row[label] > 1:
                        seen[label] = seen.get(label, 0) + 1
                        text = f"{text} ({seen[label]})"
                    h = rect[3] - rect[1]
                    hint = "radio" if kind == "yes_no" else ("textarea" if h >= 40 else None)
                    out.append(RawField(text, self.L.number, rect, kind, hint, options=opts or []))
        return out

    def _answer_value(self, text: str) -> str | None:
        return self.rules.data["answer_words"].get(normalize(text))

    def _answer_words(self, p: Phrase) -> list[Phrase] | None:
        """Fraza od samih odgovora („ДА“, „ДА НЕ“, „Не знам“) podeljena na reči sa približnim položajem svake."""
        if self._answer_value(p.text):
            return [p]
        words = list(re.finditer(r"\S+", p.text))
        out, k = [], 0
        while k < len(words):
            two = " ".join(w.group(0) for w in words[k : k + 2])
            span = 2 if k + 1 < len(words) and self._answer_value(two) else 1
            text = " ".join(w.group(0) for w in words[k : k + span])
            if not self._answer_value(text):
                return None
            start, end = words[k].start(), words[k + span - 1].end()
            per = (p.rect[2] - p.rect[0]) / max(len(p.text), 1)
            rect = (p.rect[0] + start * per, p.rect[1], p.rect[0] + end * per, p.rect[3])
            out.append(Phrase(text, rect, p.size, p.bold, p.line))
            k += span
        return out

    def _questionnaire(self, rows) -> list[RawField]:
        """Tabela pitanja: „16. | Да ли сте ...? | ДА | НЕ“. Svako pitanje (i podpitanje а), б), ...) je izbor;
        opcije su odgovori iz ćelija desno, sa mestom svakog odgovora."""
        fields: list[RawField] = []
        answer_rows = 0
        for row in rows:
            # ćelija sa kvadratićima („☐ da ☐ ne“) je već izbor iz `_box_fields`
            answer_cells = [
                c for c in row
                if id(c) not in self.boxed_cells and c.phrases and all(self._answer_words(p) for p in c.phrases)
            ]
            if not answer_cells:
                continue
            answer_rows += 1
            question_cells = [
                c for c in row
                if c not in answer_cells and id(c) not in self.boxed_cells and not c.empty
                and not re.fullmatch(r"\d{1,2}\.?", c.text.strip())
            ]
            if not question_cells:
                continue
            qcell = max(question_cells, key=lambda c: len(c.text))
            seen_ids: set[int] = set()
            answers = []
            for c in answer_cells:
                for p in c.phrases:
                    if id(p) not in seen_ids:  # ista fraza preko granice dve ćelije
                        seen_ids.add(id(p))
                        answers.extend(self._answer_words(p))
            answers.sort(key=lambda p: (p.rect[1], p.rect[0]))
            lines: list[list[Phrase]] = []
            for p in answers:
                if lines and abs(lines[-1][0].rect[1] - p.rect[1]) <= 3:
                    lines[-1].append(p)
                else:
                    lines.append([p])
            qphrases = sorted(qcell.phrases, key=lambda p: (p.rect[1], p.rect[0]))
            if len(lines) == 1:
                groups = [(tidy_label(qcell.text), lines[0], qcell.rect)]
            else:
                # podpitanja: tekst pitanja do reda u kom su odgovori (pitanje u dva reda ima odgovor u drugom)
                first_sub = next((k for k, p in enumerate(qphrases) if LETTERED.match(p.text)), None)
                main = " ".join(p.text for p in qphrases[:first_sub]) if first_sub else ""
                groups, start = [], first_sub or 0
                for line in lines:
                    y = line[0].rect[3]
                    part = [p for p in qphrases[start:] if p.rect[1] <= y + 2]
                    start += len(part)
                    sub = " ".join(p.text for p in part).strip()
                    short_main = main and len(tidy_label(main)) <= 40
                    label = f"{tidy_label(main)} – {tidy_label(sub)}" if short_main and sub else tidy_label(sub or main)
                    prect = line[0].rect
                    for p in part:
                        prect = union(prect, p.rect)
                    groups.append((label, line, prect))
            for label, line, rect in groups:
                if not label:
                    continue
                options = []
                for p in sorted(line, key=lambda p: p.rect[0]):
                    value = self._answer_value(p.text)
                    if all(o.value != value for o in options):
                        options.append(RawOption(value, p.text.strip(), p.rect))
                for p in line:
                    rect = union(rect, p.rect)
                fields.append(RawField(label[:200], self.L.number, rect, "yes_no", "radio", options=options))
        if answer_rows < 2:
            return []
        return self._fill_answer_columns(fields, rows)

    def _fill_answer_columns(self, fields: list[RawField], rows) -> list[RawField]:
        """OCR ponekad ne pročita „ДА“ ili „НЕ“: mesto odgovora koji nedostaje uzima se iz iste kolone ostalih redova."""
        columns: dict[str, list] = {}
        for f in fields:
            for o in f.options:
                columns.setdefault(o.value, []).append(o)
        if not columns:
            return fields
        col = {}
        for value, opts in columns.items():
            xs0 = sorted(o.rect[0] for o in opts)
            xs1 = sorted(o.rect[2] for o in opts)
            col[value] = (xs0[len(xs0) // 2], xs1[len(xs1) // 2], max((o.label for o in opts), key=[o.label for o in opts].count))
        order = sorted(col, key=lambda v: col[v][0])
        # samo odgovori koji se javljaju u većini redova (ДА, НЕ), ne retki („Не знам“)
        common = [v for v in order if len(columns[v]) >= 0.5 * len(fields)]
        for f in fields:
            have = {o.value for o in f.options}
            if not have:
                continue
            y0, y1 = f.options[0].rect[1], f.options[0].rect[3]
            for value in common:
                if value not in have:
                    x0, x1, label = col[value]
                    f.options.append(RawOption(value, label, (x0, y0, x1, y1)))
            f.options.sort(key=lambda o: o.rect[0])
        # red u kome OCR nije pročitao nijedan odgovor, a ima prazne ćelije ispod kolona odgovora
        covered = [f.rect for f in fields]
        for row in rows:
            if any(overlap_y(r, row[0].rect) > 0.5 * (row[0].rect[3] - row[0].rect[1]) for r in covered):
                continue
            answer_slots = [c for c in row if c.empty and any(overlap_x(c.rect, (col[v][0], 0, col[v][1], 0)) > 0 for v in common)]
            questions = [c for c in row if not c.empty and not re.fullmatch(r"\d{1,2}\.?", c.text.strip())]
            if len(answer_slots) < len(common) or not questions:
                continue
            q = max(questions, key=lambda c: len(c.text))
            last = max(q.phrases, key=lambda ph: ph.rect[3])
            y0, y1 = last.rect[1], last.rect[3]
            options = [RawOption(v, col[v][2], (col[v][0], y0, col[v][1], y1)) for v in common]
            rect = union(q.rect, options[-1].rect)
            fields.append(RawField(tidy_label(q.text)[:200], self.L.number, rect, "yes_no", "radio", options=options))
        fields.sort(key=lambda f: (f.rect[1], f.rect[0]))
        return fields

    def _yes_no(self, cell) -> list[RawOption] | None:
        words = [(normalize(p.text), p) for p in cell.phrases]
        for pair in self.rules.data["yes_no_options"]:
            found = {n: p for n, p in words if n in pair}
            if len(found) == 2 and len(words) == 2:
                return [RawOption(pair[i], found[pair[i]].text, found[pair[i]].rect) for i in range(2)]
        return None

    def _selection_table(self, t, rows) -> RawField | None:
        cells = t.cells
        if sum(1 for c in cells if c.empty) > 0.1 * len(cells) or len(rows) < 2:
            return None
        tr = t.rect
        hints = self.rules.data["selection_table_hints"]
        near = [
            p for p in self.L.phrases
            if (0 <= p.rect[1] - tr[3] <= 45 or 0 <= tr[1] - p.rect[3] <= 30) and overlap_x(p.rect, tr) > 0
            and self.rules.contains_any(p.text, hints)
        ]
        if not near:
            return None
        has_digits = [any(ch.isdigit() for ch in " ".join(c.text for c in row)) for row in rows]
        data_rows = rows[1:] if (not has_digits[0] and any(has_digits[1:])) or rows[0][0].text and _looks_header(rows[0]) else rows
        options = []
        for row in data_rows:
            texts = [c.text.strip() for c in row if c.text.strip()]
            if not texts:
                continue
            value = texts[0]
            label = max(texts, key=len)
            options.append(RawOption(value, tidy_label(label) if label != value else label, row[0].rect))
        if len(options) < 2:
            return None
        table_rects = [o.rect for o in self.L.tables]
        titles = [
            p for p in self.L.phrases
            if 0 <= tr[1] - p.rect[3] <= 60 and overlap_x(p.rect, (tr[0] - 40, 0, tr[2], 0)) > 0
            and letter_count(p.text) >= 3 and not self.rules.contains_any(p.text, hints)
            and not any(inside(center(p.rect), o, 1) for o in table_rects)
        ]
        title = max(titles, key=lambda p: p.rect[3]) if titles else None
        label = tidy_label(title.text) if title is not None else ("Избор" if is_cyrillic(options[0].label) else "Izbor")
        return RawField(label, self.L.number, tr, "selection_table", "multiselect", options=options)

    # --- ponuđeni odgovori ------------------------------------------------------------------------
    def _choice_fields(self) -> list[RawField]:
        choices = sorted(self.L.choices, key=lambda c: (c.label.rect[1], c.label.rect[0]))
        groups: list[list] = []
        for c in choices:
            placed = False
            for g in reversed(groups):
                last = g[-1]
                same_col = abs(c.label.rect[0] - g[0].label.rect[0]) <= 40
                gap = c.label.rect[1] - last.label.rect[3]
                heading_between = any(
                    last.label.rect[3] <= h.rect[1] <= c.label.rect[1] and abs(h.rect[0] - c.label.rect[0]) <= 60
                    for h in self.headings
                )
                restart = _code(c.code.text) is not None and _code(last.code.text) is not None and _code(c.code.text) <= _code(last.code.text)
                if same_col and -4 <= gap <= 3.2 * c.label.size and not heading_between and not restart:
                    g.append(c)
                    placed = True
                    break
            if not placed:
                groups.append([c])

        out = []
        for g in groups:
            first = g[0]
            rect = first.label.rect
            for c in g:
                rect = union(union(rect, c.label.rect), c.code.rect)
            heading = self._heading_above(first.label.rect, max_dist=110)
            title_text = heading.text if heading is not None else None
            if title_text is None:
                above = self._above(first.label.rect, max_dist=30)
                title_text = above.text if above is not None else None
            if not title_text:
                continue
            # podnaslov „а) Оца“ / „б) Мајке“ između naslova i prve opcije
            sub = [
                p for p in self.L.phrases
                if LETTERED.match(p.text) and 0 <= first.label.rect[1] - p.rect[3] <= 30
                and (heading is None or p.rect[1] >= heading.rect[3] - 1)
                and abs(p.rect[0] - first.label.rect[0]) <= 60 and id(p) not in self.option_phrases
            ]
            if heading is not None and sub:
                sub_p = max(sub, key=lambda p: p.rect[3])
                if not inside(center(sub_p.rect), heading.rect, 1):
                    title_text = f"{tidy_label(heading.text)} – {tidy_label(sub_p.text)}"
            between = [
                p.text for p in self.L.phrases
                if heading is not None and heading.rect[1] <= p.rect[1] < first.label.rect[1]
                and abs(p.rect[0] - first.label.rect[0]) <= 120
            ]
            multi = self.rules.contains_any(" ".join([title_text] + between), self.rules.data["multiselect_hints"])
            options = []
            for c in g:
                text = self._option_text(c)
                options.append(RawOption(c.code.text.strip().rstrip("."), tidy_label(text), _pad(c.code.rect, 2)))
            out.append(
                RawField(tidy_label(title_text), self.L.number, rect, "choice", "multiselect" if multi else "radio", options)
            )
        return out

    def _letter_choices(self) -> list[RawField]:
        """„Пол:  М        Ж“: uvod sa dvotačkom i posle njega slova koja se zaokružuju."""
        out = []
        for p in self.L.phrases:
            m = re.match(r"^(.*\S)\s*:\s*(\w)$", p.text.strip()) or re.match(r"^(.*\S)\s*:$", p.text.strip())
            if not m or letter_count(m.group(1)) < 2:
                continue
            options = []
            if m.lastindex == 2:
                w = 0.75 * p.size
                options.append((m.group(2), (p.rect[2] - w, p.rect[1], p.rect[2], p.rect[3])))
            letters = sorted(
                (q for q in self.L.phrases if q is not p and self._same_line(q, p.rect) and 0 < q.rect[0] - p.rect[2] <= 160
                 and len(q.text.strip()) == 1 and q.text.strip().isalpha()),
                key=lambda q: q.rect[0],
            )
            options += [(q.text.strip(), q.rect) for q in letters]
            if len(options) < 2:
                continue
            rect = p.rect
            for _, r in options:
                rect = union(rect, r)
            out.append(RawField(
                tidy_label(m.group(1)), self.L.number, rect, "choice", "radio",
                options=[RawOption(normalize(t) or t, t, _pad(r, 2)) for t, r in options],
            ))
        return out

    def _option_text(self, c) -> str:
        text = c.label.text
        top = c.label
        while True:
            starts_lower = text[:1].islower() or text[:1] in ")"
            prev = [
                p for p in self.L.phrases
                if id(p) not in self.option_phrases and 0 <= top.rect[1] - p.rect[3] <= 0.6 * top.size
                and abs(p.rect[0] - top.rect[0]) <= 25
            ]
            if not prev:
                break
            p = prev[0]
            if not (starts_lower or p.text.rstrip().endswith((",", "("))):
                break
            text, top = f"{p.text} {text}", p
        return text


def _short_option(text: str) -> str:
    """Oznaka opcije do prvog zareza, tačke-zareza ili dvotačke: „nije izvršena u celosti, nedostaci se
    otklanjaju do ____“ -> „nije izvršena u celosti“, „drugo:“ -> „drugo“."""
    first = tidy_label(re.split(r"[,;:]", text, maxsplit=1)[0])
    return first if letter_count(first) >= 1 else tidy_label(text)


def _code(text: str) -> int | None:
    m = re.fullmatch(r"\s*(\d{1,2})\.?\s*", text)
    return int(m.group(1)) if m else None


def _looks_header(row) -> bool:
    return all(len(c.text) <= 30 for c in row)


def _pad(r: Rect, d: float) -> Rect:
    return (r[0] - d, r[1] - d, r[2] + d, r[3] + d)


def _dedupe(fields: list[RawField]) -> list[RawField]:
    """Isto mesto nađeno na dva načina (npr. ćelija i linija u njoj) ostaje jednom; prednost ima bogatiji oblik."""
    priority = {
        "choice": 0, "selection_table": 0, "yes_no": 1, "checkbox": 1, "box": 2, "cell": 3, "comb": 3, "lines": 4, "line": 5,
    }
    kept: list[RawField] = []
    for f in sorted(fields, key=lambda f: priority.get(f.kind, 9)):
        if f.kind == "option_line":
            kept.append(f)  # linija uz opciju leži unutar okvira svog izbora, a nije ista stvar
            continue
        area = max((f.rect[2] - f.rect[0]) * (f.rect[3] - f.rect[1]), 1)
        dup = False
        for k in kept:
            inter = overlap_x(f.rect, k.rect) * overlap_y(f.rect, k.rect)
            if inter >= 0.6 * area:
                dup = True
                break
        if not dup:
            kept.append(f)
    order = {id(f): i for i, f in enumerate(fields)}
    return sorted(kept, key=lambda f: order[id(f)])
