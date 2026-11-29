"""Raspored stranice običnog PDF-a: tekst, linije, ćelije i mesta za upis.

Sve koordinate su PDF tačke sa početkom u gornjem levom uglu (PyMuPDF), kao `placement.rect` u ugovoru.
Modul samo opisuje stranicu; odluke o poljima donosi `plain.py`.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field
from statistics import median

import numpy as np
import pymupdf

Rect = tuple[float, float, float, float]

UNDERSCORES = {"_", "＿"}
LEADER_CHARS = {".", "…", "·"}
SPACES = {" ", "\t", "\xa0", " ", " ", " "}
PIPES = {"|", "\u2502", "\u2503"}
OCR_LINE_CHARS = {"-", "~", "—", "–", "!", "|", "¦"}

# Kvadratić za označavanje ispisan znakom: vrednost kaže da li je već označen.
BOX_CHARS = {
    "☐": False, "□": False, "▢": False, "◻": False, "◽": False, "⬜": False, "❏": False, "❐": False, "❑": False,
    "❒": False, "\U0001f5c6": False, "☑": True, "☒": True, "\U0001f5f9": True, "\U0001f5f7": True,
}
# Isti kvadratić iz fonta sa simbolima (Word: Wingdings „q“, „o“, „¨“; LaTeX i stari alati: ZapfDingbats „o“–„r“).
# PDF tada nosi slovo ili znak iz privatnog dela Unicode-a, pa se kvadratić prepoznaje po fontu.
SYMBOL_FONT_BOXES = {
    "wingdings": {
        "o": False, "q": False, "¨": False, "": False, "": False, "": False,
        "þ": True, "ý": True, "x": True, "": True, "": True, "": True,
    },
    "dingbats": {"o": False, "p": False, "q": False, "r": False},
}


def box_char(c: str, font: str) -> bool | None:
    """Da li je znak kvadratić za označavanje: `False` prazan, `True` označen, `None` nije kvadratić."""
    if c in BOX_CHARS:
        return BOX_CHARS[c]
    name = font.lower()
    for family, chars in SYMBOL_FONT_BOXES.items():
        if family in name and c in chars:
            return chars[c]
    return None


def _glyph_square(bbox: Rect) -> Rect:
    """Kvadrat znaka „☐“: okvir znaka je visok kao red teksta, a sam kvadrat je manji i stoji na liniji reda."""
    w, h = bbox[2] - bbox[0], bbox[3] - bbox[1]
    s = min(0.9 * w, 0.7 * h)
    cx, cy = (bbox[0] + bbox[2]) / 2, bbox[1] + 0.55 * h
    return (cx - s / 2, cy - s / 2, cx + s / 2, cy + s / 2)


def union(a: Rect, b: Rect) -> Rect:
    return (min(a[0], b[0]), min(a[1], b[1]), max(a[2], b[2]), max(a[3], b[3]))


def overlap_x(a: Rect, b: Rect) -> float:
    return max(0.0, min(a[2], b[2]) - max(a[0], b[0]))


def overlap_y(a: Rect, b: Rect) -> float:
    return max(0.0, min(a[3], b[3]) - max(a[1], b[1]))


def center(r: Rect) -> tuple[float, float]:
    return ((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)


def inside(point: tuple[float, float], r: Rect, pad: float = 0.0) -> bool:
    return r[0] - pad <= point[0] <= r[2] + pad and r[1] - pad <= point[1] <= r[3] + pad


def rounded(r: Rect) -> list[float]:
    return [round(v, 1) for v in r]


@dataclass
class Phrase:
    """Deo reda teksta između dva veća razmaka, linije `____` ili vodećih tačaka."""

    text: str
    rect: Rect
    size: float
    bold: bool
    line: int  # redni broj reda na stranici

    @property
    def is_upper(self) -> bool:
        letters = [ch for ch in self.text if ch.isalpha()]
        return len(letters) >= 3 and all(ch.isupper() for ch in letters)


@dataclass
class Blank:
    """Mesto za upis: linija `____` u tekstu, nacrtana linija ili niz kvadratića."""

    kind: str  # underscore | line | comb
    rect: Rect
    line: int | None = None  # red teksta za `underscore`
    cells: int = 0  # broj kvadratića za `comb`
    inline: bool = False  # `202__`: dopuna reči ili broja u rečenici
    segments: list[Rect] = field(default_factory=list)  # delovi: kvadratići ili dan/mesec/godina


@dataclass
class Box:
    """Kvadratić za označavanje: znak („☐“, Wingdings) ili mali nacrtan kvadrat koji ne pripada nizu kvadratića."""

    rect: Rect  # kvadrat u koji se upisuje „X“
    checked: bool = False
    drawn: bool = False


@dataclass
class ChoiceLine:
    """Red ponuđenog odgovora: „Мушки ............ 1“."""

    label: Phrase
    code: Phrase


@dataclass
class Cell:
    rect: Rect
    phrases: list[Phrase] = field(default_factory=list)
    other_text: bool = False  # rotiran tekst ili slika u ćeliji

    @property
    def text(self) -> str:
        return " ".join(p.text for p in sorted(self.phrases, key=lambda p: (round(p.rect[1]), p.rect[0])))

    @property
    def empty(self) -> bool:
        return not self.other_text and not any(ch.isalnum() for ch in self.text)


@dataclass
class Table:
    cells: list[Cell]

    @property
    def rect(self) -> Rect:
        r = self.cells[0].rect
        for c in self.cells[1:]:
            r = union(r, c.rect)
        return r

    def rows(self) -> list[list[Cell]]:
        rows: list[list[Cell]] = []
        for c in sorted(self.cells, key=lambda c: (c.rect[1], c.rect[0])):
            if rows and abs(rows[-1][0].rect[1] - c.rect[1]) <= 3:
                rows[-1].append(c)
            else:
                rows.append([c])
        return [sorted(r, key=lambda c: c.rect[0]) for r in rows]


@dataclass
class PageLayout:
    number: int
    width: float
    height: float
    phrases: list[Phrase]
    blanks: list[Blank]
    choices: list[ChoiceLine]
    tables: list[Table]
    h_lines: list[tuple[float, float, float]]  # (y, x0, x1) linije van tabela, bez kvadratića
    v_lines: list[tuple[float, float, float]]  # (x, y0, y1) uspravne linije (ivice ćelija i okvira)
    body_size: float
    boxes: list[Box] = field(default_factory=list)

    def phrases_in(self, r: Rect, pad: float = 1.0) -> list[Phrase]:
        return [p for p in self.phrases if inside(center(p.rect), r, pad)]


# --------------------------------------------------------------------------------------------------
# Tekst


def _extract_text(
    page: pymupdf.Page, scanned: bool = False
) -> tuple[list[Phrase], list[Blank], list[ChoiceLine], list[Rect], list[Box]]:
    phrases: list[Phrase] = []
    rotated: list[Rect] = []
    blanks: list[Blank] = []
    choices: list[ChoiceLine] = []
    boxes: list[Box] = []
    breaks: list[Rect] = []  # okviri znakova kvadratića: tekst se na tom mestu deli (svaka opcija je svoja fraza)
    rows: list[tuple[int, list]] = []
    raw = page.get_text("rawdict", flags=pymupdf.TEXT_PRESERVE_WHITESPACE)
    line_no = 0
    for block in raw.get("blocks", []):
        if block.get("type") != 0:
            continue
        for line in block.get("lines", []):
            direction = line.get("dir", (1, 0))
            if abs(direction[0] - 1) > 0.01 or abs(direction[1]) > 0.01:
                rotated.append(tuple(line["bbox"]))  # rotiran tekst (npr. „Фотографија“ uz okvir za sliku)
                continue
            line_no += 1
            chars = []
            for span in line.get("spans", []):
                font = span.get("font", "")
                bold = bool(span.get("flags", 0) & 16) or "bold" in font.lower()
                for ch in span.get("chars", []):
                    c = ch["c"]
                    bbox = tuple(ch["bbox"])
                    checked = box_char(c, font)
                    if checked is not None:
                        # znak kvadratića nije deo teksta; Word ga često piše posebnim fontom, pa i kao poseban red
                        boxes.append(Box(_glyph_square(bbox), checked))
                        breaks.append(bbox)
                        continue
                    if scanned and (c in OCR_LINE_CHARS or c in UNDERSCORES):
                        continue  # OCR linije za upis čita kao `_`, `-`, `~`, `!`; mesta se uzimaju iz piksela
                    chars.append((c, bbox, span.get("size", 10.0), bold))
            rows.append((line_no, chars))
    for line_no, chars in rows:
        _split_line(chars, line_no, phrases, blanks, choices, breaks)
    return phrases, blanks, choices, rotated, boxes


def _split_line(chars, line_no, phrases, blanks, choices, breaks: list[Rect] | None = None) -> None:
    """Deli red na fraze, linije `____` i vodeće tačke.

    Znakovi se prvo grupišu po vrsti (slovo, razmak, `_`, tačka), pa se iz grupa sklapaju delovi reda. Red se deli
    i na mestu kvadratića (`breaks`), i kad je kvadratić u drugom redu PDF-a: „☐ da ☐ ne“ daje fraze „da“ i „ne“.
    """
    breaks = breaks or []

    def crosses(x0: float, x1: float, y0: float, y1: float) -> bool:
        for b in breaks:
            cx = (b[0] + b[2]) / 2
            if x0 - 1 <= cx <= x1 + 1 and min(y1, b[3]) - max(y0, b[1]) > 0.3 * (y1 - y0):
                return True
        return False

    groups: list[list] = []  # [vrsta, [(znak, bbox, veličina, podebljano), ...]]
    for c, bbox, size, bold in chars:
        kind = (
            "_" if c in UNDERSCORES else "." if c in LEADER_CHARS else " " if c in SPACES
            else "|" if c in PIPES else "t"
        )
        if groups and groups[-1][0] == kind:
            groups[-1][1].append((c, bbox, size, bold))
        else:
            groups.append([kind, [(c, bbox, size, bold)]])
    # Kvadratići ispisani znakovima („|__|__|__|“): niz uspravnih crta i linija `_` bez razmaka je jedan niz.
    out: list[list] = []
    k = 0
    while k < len(groups):
        if groups[k][0] in ("|", "_"):
            m = k
            while m < len(groups) and groups[m][0] in ("|", "_"):
                m += 1
            run = groups[k:m]
            n_cells = sum(1 for g in run if g[0] == "_")
            if n_cells and any(g[0] == "|" for g in run):
                parts = [g[1] for g in run if g[0] == "_"]
                out.append(["comb", [it for g in run for it in g[1]], n_cells, parts])
            else:
                out.extend(["t" if g[0] == "|" else g[0], g[1]] for g in run)
            k = m
        else:
            out.append(groups[k])
            k += 1
    groups = out

    pieces: list[tuple[str, object]] = []  # ("text", Phrase) | ("blank", Blank) | ("leader", Rect)
    buf: list[tuple[str, Rect, float, bool]] = []

    def span_rect(items) -> Rect:
        r = items[0][1]
        for it in items[1:]:
            r = union(r, it[1])
        return r

    def flush():
        nonlocal buf
        solid = [b for b in buf if b[0] not in SPACES]
        text = re.sub(r"\s+", " ", "".join(b[0] for b in buf)).strip()
        if solid and text:
            size = max(b[2] for b in solid)
            bold = sum(1 for b in solid if b[3]) > len(solid) / 2
            pieces.append(("text", Phrase(text, span_rect(solid), size, bold, line_no)))
        buf = []

    for group in groups:
        kind, items = group[0], group[1]
        size = max((it[2] for it in items), default=10.0)
        if kind == "comb":
            flush()
            segs = [span_rect(part) for part in group[3]] if group[2] > 1 else []
            pieces.append(("blank", Blank("comb", span_rect(items), line=line_no, cells=group[2], segments=segs)))
        elif kind == "_" and len(items) >= 2:
            flush()
            pieces.append(("blank", Blank("underscore", span_rect(items), line=line_no)))
        elif kind == "." and len(items) >= 4:
            flush()
            pieces.append(("leader", span_rect(items)))
        elif kind == " ":
            r = span_rect(items)
            ref = max((b[2] for b in buf), default=size)
            if r[2] - r[0] > max(12.0, 2.2 * ref) or crosses(r[0], r[2], r[1], r[3]):
                flush()
            else:
                buf.extend(items)
        else:
            if kind == "t" and buf:
                last = [b for b in buf if b[0] not in SPACES]
                if last:
                    x0, x1 = last[-1][1][2], items[0][1][0]
                    if x1 - x0 > max(12.0, 2.2 * size) or (x1 > x0 and crosses(x0, x1, items[0][1][1], items[0][1][3])):
                        flush()
            buf.extend(items)
    flush()
    pieces = _join_date_parts(pieces)

    for i, (kind, obj) in enumerate(pieces):
        prev = pieces[i - 1] if i > 0 else None
        nxt = pieces[i + 1] if i + 1 < len(pieces) else None
        if kind == "text":
            phrases.append(obj)  # type: ignore[arg-type]
        elif kind == "blank":
            blank: Blank = obj  # type: ignore[assignment]
            # „202__/202__“: dopuna broja u rečenici, a ne posebno polje sa svojom oznakom
            if prev and prev[0] == "text" and prev[1].text[-1:].isdigit() and blank.rect[0] - prev[1].rect[2] < 2:
                blank.inline = True
            blanks.append(blank)
        elif kind == "leader":
            if (
                prev and prev[0] == "text" and nxt and nxt[0] == "text"
                and re.fullmatch(r"\d{1,2}\.?", nxt[1].text.strip())
            ):
                choices.append(ChoiceLine(prev[1], nxt[1]))  # type: ignore[arg-type]


DATE_SEPARATORS = {".", "/", "-"}


def _join_date_parts(pieces: list[tuple[str, object]]) -> list[tuple[str, object]]:
    """„__.__.______“: dve ili tri linije razdvojene samo tačkom (ili `/`, `-`) su jedan datum sa delovima."""
    out: list[tuple[str, object]] = []
    i = 0
    while i < len(pieces):
        kind, obj = pieces[i]
        if kind == "blank" and obj.kind == "underscore":  # type: ignore[union-attr]
            parts = [obj]
            j = i
            while (
                j + 2 < len(pieces) and pieces[j + 1][0] == "text"
                and pieces[j + 1][1].text.strip() in DATE_SEPARATORS  # type: ignore[union-attr]
                and pieces[j + 2][0] == "blank" and pieces[j + 2][1].kind == "underscore"  # type: ignore[union-attr]
                and pieces[j + 2][1].rect[0] - parts[-1].rect[2] < 12  # type: ignore[union-attr]
            ):
                parts.append(pieces[j + 2][1])  # type: ignore[arg-type]
                j += 2
            if len(parts) in (2, 3):
                r = parts[0].rect
                for p in parts[1:]:
                    r = union(r, p.rect)
                out.append(("blank", Blank("date", r, line=parts[0].line, segments=[p.rect for p in parts])))
                i = j + 1
                continue
        out.append((kind, obj))
        i += 1
    return out


# --------------------------------------------------------------------------------------------------
# Linije i ćelije


def _is_ink(color) -> bool:
    """Crna ili siva linija. Obojene linije su ukras ili razdvajanje delova, a bele su pozadina."""
    if not color:
        return False
    rgb = list(color)[:3]
    if len(rgb) == 1:
        rgb = rgb * 3
    return max(rgb) - min(rgb) <= 0.15 and max(rgb) <= 0.75


def _is_box_square(r: pymupdf.Rect) -> bool:
    return 4 <= r.width <= 16 and 4 <= r.height <= 16 and abs(r.width - r.height) <= 0.25 * max(r.width, r.height)


def _edges(r: Rect, hs: list, vs: list) -> None:
    hs.extend([(r[1], r[0], r[2]), (r[3], r[0], r[2])])
    vs.extend([(r[0], r[1], r[3]), (r[2], r[1], r[3])])


def _lone_squares(squares: list[Rect], hs: list, vs: list) -> list[Rect]:
    """Mali nacrtani kvadrati: usamljen kvadrat je kvadratić za označavanje, a kvadrati jedan do drugog su niz
    kvadratića (JMBG, godina) i njihove ivice ostaju linije, kako ih čita `_combs`."""
    unique = sorted({tuple(round(v, 1) for v in s) for s in squares})
    lone = []
    for i, s in enumerate(unique):
        h = s[3] - s[1]
        neighbour = any(
            j != i and overlap_y(o, s) > 0.5 * h and (abs(o[0] - s[2]) <= 2 or abs(s[0] - o[2]) <= 2)
            for j, o in enumerate(unique)
        )
        if neighbour:
            _edges(s, hs, vs)
        else:
            lone.append(s)
    return lone


def _segments(page: pymupdf.Page):
    hs: list[tuple[float, float, float]] = []  # (y, x0, x1)
    vs: list[tuple[float, float, float]] = []  # (x, y0, y1)
    squares: list[Rect] = []

    def add_rect(r: pymupdf.Rect, stroked: bool):
        if r.height <= 2.5 and r.width >= 2:
            hs.append(((r.y0 + r.y1) / 2, r.x0, r.x1))
        elif r.width <= 2.5 and r.height >= 2:
            vs.append(((r.x0 + r.x1) / 2, r.y0, r.y1))
        elif stroked and _is_box_square(r):
            squares.append((r.x0, r.y0, r.x1, r.y1))
        elif stroked:
            _edges((r.x0, r.y0, r.x1, r.y1), hs, vs)

    for path in page.get_drawings():
        stroked = _is_ink(path.get("color")) and "s" in (path.get("type") or "")
        filled = _is_ink(path.get("fill")) and "f" in (path.get("type") or "")
        if not (stroked or filled):
            continue
        for item in path["items"]:
            op = item[0]
            if op == "l":
                a, b = item[1], item[2]
                if abs(a.y - b.y) <= 1.5 and abs(a.x - b.x) >= 2:
                    hs.append(((a.y + b.y) / 2, min(a.x, b.x), max(a.x, b.x)))
                elif abs(a.x - b.x) <= 1.5 and abs(a.y - b.y) >= 2:
                    vs.append(((a.x + b.x) / 2, min(a.y, b.y), max(a.y, b.y)))
            elif op == "re":
                add_rect(item[1], stroked)
            elif op == "qu":
                add_rect(item[1].rect, stroked)
    return hs, vs, _lone_squares(squares, hs, vs)


SCAN_DPI = 200


def is_scanned(page: pymupdf.Page) -> bool:
    """Strana je sken: jedna slika pokriva skoro celu stranu (tekst, ako ga ima, dodao je OCR alat)."""
    area = page.rect.width * page.rect.height
    for info in page.get_image_info():
        x0, y0, x1, y1 = info["bbox"]
        if (x1 - x0) * (y1 - y0) >= 0.85 * area:
            return True
    return False


def _runs(mask: np.ndarray, min_len: int):
    """Neprekinuti nizovi tačnih vrednosti po redovima: [(red, početak, kraj)], kraj isključen."""
    padded = np.zeros((mask.shape[0], mask.shape[1] + 2), dtype=np.int8)
    padded[:, 1:-1] = mask
    diff = np.diff(padded, axis=1)
    out = []
    for row in np.nonzero((diff == 1).any(axis=1))[0]:
        starts = np.nonzero(diff[row] == 1)[0]
        ends = np.nonzero(diff[row] == -1)[0]
        for a, b in zip(starts, ends):
            if b - a >= min_len:
                out.append((int(row), int(a), int(b)))
    return out


def _stack(runs, max_gap: int = 3):
    """Spaja nizove iz susednih redova (debela linija) u jednu liniju: [(sredina, početak, kraj)]."""
    groups: list[list[float]] = []  # [prvi red, poslednji red, početak, kraj]
    for row, a, b in sorted(runs):
        for g in reversed(groups):
            if row - g[1] > max_gap:
                continue
            if min(b, g[3]) - max(a, g[2]) >= 0.7 * min(b - a, g[3] - g[2]):
                g[1] = row
                g[2], g[3] = min(g[2], a), max(g[3], b)
                break
        else:
            groups.append([row, row, a, b])
    return [((g[0] + g[1]) / 2, g[2], g[3]) for g in groups if g[1] - g[0] <= 8]


def _close(mask: np.ndarray, axis: int, gap: int = 3) -> np.ndarray:
    """Popunjava rupe do `gap` piksela duž ose (prekidi u liniji skena)."""
    out = mask.copy()
    n = mask.shape[axis]
    for left in range(1, gap + 1):
        for right in range(1, gap + 2 - left):
            a = np.take(mask, range(0, n - left - right), axis=axis)
            b = np.take(mask, range(left + right, n), axis=axis)
            both = a & b
            for k in range(1, left + right):
                idx = range(k, n - left - right + k)
                view = np.take(out, idx, axis=axis) | both
                if axis == 1:
                    out[:, k : n - left - right + k] = view
                else:
                    out[k : n - left - right + k, :] = view
    return out


def _pixel_segments(page: pymupdf.Page):
    """Linije nacrtane na skeniranoj slici: duge tamne horizontalne i uspravne crte, u PDF tačkama."""
    pix = page.get_pixmap(dpi=SCAN_DPI, colorspace=pymupdf.csGRAY)
    img = np.frombuffer(pix.samples, dtype=np.uint8).reshape(pix.height, pix.stride)[:, : pix.width]
    # Linija skena je tanka i svetla i razlivena preko 2–3 reda piksela: za horizontalne linije gleda se najtamniji
    # od tri susedna reda (za uspravne od tri kolone), pa se popune rupe do 3 piksela duž linije.
    rows_min = img.copy()
    rows_min[1:, :] = np.minimum(rows_min[1:, :], img[:-1, :])
    rows_min[:-1, :] = np.minimum(rows_min[:-1, :], img[1:, :])
    cols_min = img.copy()
    cols_min[:, 1:] = np.minimum(cols_min[:, 1:], img[:, :-1])
    cols_min[:, :-1] = np.minimum(cols_min[:, :-1], img[:, 1:])
    closed_h = _close(rows_min < 200, axis=1)
    closed_v = _close(cols_min < 200, axis=0)
    scale = 72.0 / SCAN_DPI
    sx = page.rect.width / (pix.width * scale)
    sy = page.rect.height / (pix.height * scale)
    hs = [
        (y * scale * sy, a * scale * sx, b * scale * sx)
        for y, a, b in _stack(_runs(closed_h, int(14 / scale)))
    ]
    vs = [
        (x * scale * sx, a * scale * sy, b * scale * sy)
        for x, a, b in _stack(_runs(closed_v.T, int(5 / scale)))
    ]
    return hs, vs


def _merge(segs: list[tuple[float, float, float]], gap: float = 1.6, tol: float = 1.2):
    """Spaja delove iste linije (Word crta liniju iz više komada)."""
    # prvo grupe po položaju (iste visine za horizontalne), pa spajanje susednih delova unutar grupe
    clusters: list[list[tuple[float, float, float]]] = []
    for s in sorted(segs):
        if clusters and s[0] - clusters[-1][-1][0] <= tol:
            clusters[-1].append(s)
        else:
            clusters.append([s])
    out: list[list[float]] = []
    for cluster in clusters:
        merged: list[list[float]] = []
        for pos, a, b in sorted(cluster, key=lambda s: s[1]):
            if merged and a <= merged[-1][2] + gap:
                merged[-1][2] = max(merged[-1][2], b)
            else:
                merged.append([pos, a, b])
        out.extend(merged)
    return [tuple(s) for s in out]


def _combs(hs: list[tuple[float, float, float]], vs: list[tuple[float, float, float]]):
    """Nizovi kvadratića (JMBG, godina): bar četiri jednaka kratka dela iste linije ili kratke crte na liniji."""
    combs: list[tuple[Rect, int, list[Rect]]] = []
    used: set[int] = set()
    order = sorted(range(len(hs)), key=lambda i: (round(hs[i][0]), hs[i][1]))
    run: list[int] = []

    def close(run):
        if len(run) >= 4:
            widths = [hs[i][2] - hs[i][1] for i in run]
            if max(widths) / max(min(widths), 0.1) <= 1.6:
                y = hs[run[0]][0]
                x0, x1 = hs[run[0]][1], hs[run[-1]][2]
                height = min(16.0, max(widths) * 1.1)
                segs = [(hs[i][1], y - height, hs[i][2], y) for i in run]
                combs.append(((x0, y - height, x1, y), len(run), segs))
                used.update(run)

    for i in order:
        y, a, b = hs[i]
        w = b - a
        if not (6 <= w <= 28):
            close(run)
            run = []
            continue
        if run:
            py, pa, pb = hs[run[-1]]
            if abs(py - y) <= 1.0 and 0 <= a - pb <= 1.6:
                run.append(i)
                continue
            close(run)
        run = [i]
    close(run)

    # Kratke uspravne crte koje stoje na jednoj liniji (|_|_|_|) takođe čine niz kvadratića.
    merged = _merge([hs[i] for i in range(len(hs)) if i not in used])
    for y, a, b in merged:
        ticks = sorted(
            x for x, y0, y1 in vs if 4 <= y1 - y0 <= 18 and abs(y1 - y) <= 1.5 and a - 1 <= x <= b + 1
        )
        ticks = [t for k, t in enumerate(ticks) if k == 0 or t - ticks[k - 1] > 2]
        if len(ticks) >= 5:
            gaps = [ticks[k + 1] - ticks[k] for k in range(len(ticks) - 1)]
            if max(gaps) / max(min(gaps), 0.1) <= 1.6 and 6 <= median(gaps) <= 28:
                h = min(16.0, median(gaps) * 1.1)
                segs = [(ticks[k], y - h, ticks[k + 1], y) for k in range(len(ticks) - 1)]
                combs.append(((ticks[0], y - h, ticks[-1], y), len(ticks) - 1, segs))
    remaining = [hs[i] for i in range(len(hs)) if i not in used]
    # Kvadratići nacrtani kao pravougaonici daju dva niza (gornje i donje ivice); mesto je iznad donjih ivica.
    combs = [
        c for c in combs
        if not any(
            o is not c and o[1] == c[1] and abs(o[0][0] - c[0][0]) <= 2 and abs(o[0][2] - c[0][2]) <= 2
            and 0 < o[0][3] - c[0][3] <= 20
            for o in combs
        )
    ]
    return combs, remaining


def _cells(hs, vs) -> list[Rect]:
    cells: set[tuple[float, float, float, float]] = set()
    for ty, tx0, tx1 in hs:
        crossing = sorted(
            {round(x, 1) for x, y0, y1 in vs if tx0 - 2 <= x <= tx1 + 2 and y0 <= ty + 2 and y1 >= ty + 4}
        )
        crossing = [x for k, x in enumerate(crossing) if k == 0 or x - crossing[k - 1] > 2]
        for left, right in zip(crossing, crossing[1:]):
            if right - left < 6:
                continue
            lv = [s for s in vs if abs(s[0] - left) <= 1.2 and s[1] <= ty + 2 and s[2] >= ty + 4]
            rv = [s for s in vs if abs(s[0] - right) <= 1.2 and s[1] <= ty + 2 and s[2] >= ty + 4]
            if not lv or not rv:
                continue
            limit = min(max(s[2] for s in lv), max(s[2] for s in rv)) + 2
            bottoms = [y for y, x0, x1 in hs if ty + 4 < y <= limit and x0 <= left + 2 and x1 >= right - 2]
            if bottoms:
                cells.add((left, ty, right, round(min(bottoms), 1)))
    # Ćelija koja sadrži drugu ćeliju je okvir oko više redova; zadržava se samo najmanja.
    result = sorted(cells)
    return [
        c for c in result
        if not any(o != c and o[0] >= c[0] - 1 and o[2] <= c[2] + 1 and o[1] >= c[1] - 1 and o[3] <= c[3] + 1 for o in result)
    ]


def _tables(cell_rects: list[Rect], phrases: list[Phrase], other: list[Rect]) -> list[Table]:
    cells = [Cell(r) for r in cell_rects]
    for c in cells:
        c.phrases = [p for p in phrases if inside(center(p.rect), c.rect, 0.5)]
        c.other_text = any(inside(center(o), c.rect, 0.5) for o in other)
    parent = list(range(len(cells)))

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for i, a in enumerate(cells):
        for j in range(i + 1, len(cells)):
            b = cells[j].rect
            ar = a.rect
            touch_x = (abs(ar[2] - b[0]) <= 2 or abs(b[2] - ar[0]) <= 2) and overlap_y(ar, b) > 2
            touch_y = (abs(ar[3] - b[1]) <= 2 or abs(b[3] - ar[1]) <= 2) and overlap_x(ar, b) > 2
            if touch_x or touch_y:
                parent[find(i)] = find(j)
    groups: dict[int, list[Cell]] = {}
    for i, c in enumerate(cells):
        groups.setdefault(find(i), []).append(c)
    return [Table(g) for g in groups.values()]


def read_page(page: pymupdf.Page) -> PageLayout:
    scanned = is_scanned(page)
    phrases, blanks, choices, rotated, boxes = _extract_text(page, scanned)
    images = [] if scanned else [tuple(info["bbox"]) for info in page.get_image_info()]
    hs, vs, squares = _segments(page)
    # nacrtan kvadrat oko znaka „☐“ je isti kvadratić
    boxes += [Box(s, drawn=True) for s in squares if not any(inside(center(b.rect), s, 1) for b in boxes)]
    if scanned:
        # Sken prošao kroz OCR: tekst je dobar za oznake, ali `____` iz OCR-a nema tačan položaj ni dužinu.
        # Mesta za upis se uzimaju iz piksela slike, a crte iz teksta se odbacuju.
        blanks = []
        phs, pvs = _pixel_segments(page)
        # potezi slova nisu linije: crta unutar okvira prepoznatog teksta se odbacuje
        text_rects = [p.rect for p in phrases if any(ch.isalnum() for ch in p.text)]
        hs += [
            (y, a, b) for y, a, b in phs
            if not any(r[1] + 1 < y < r[3] - 0.5 and overlap_x((a, 0, b, 0), r) > 0.5 * (b - a) for r in text_rects)
        ]
        vs += [
            (x, a, b) for x, a, b in pvs
            if not any(r[0] - 0.5 <= x <= r[2] + 0.5 and overlap_y((0, a, 0, b), r) > 0.5 * (b - a) for r in text_rects)
        ]
    combs, hs_rest = _combs(hs, vs)
    hs_merged = _merge(hs_rest)
    vs_merged = _merge(vs)
    cell_rects = _cells(hs_merged, vs_merged)
    tables = _tables(cell_rects, phrases, rotated + images)

    def on_cell_edge(y, x0, x1) -> bool:
        for c in cell_rects:
            if (abs(c[1] - y) <= 1.5 or abs(c[3] - y) <= 1.5) and overlap_x((x0, 0, x1, 0), c) > 2:
                return True
        return False

    lines = [(y, x0, x1) for y, x0, x1 in hs_merged if x1 - x0 >= 20 and not on_cell_edge(y, x0, x1)]
    for rect, n, segs in combs:
        blanks.append(Blank("comb", rect, cells=n, segments=segs))
    body = median([p.size for p in phrases]) if phrases else 10.0
    return PageLayout(
        number=page.number,
        width=page.rect.width,
        height=page.rect.height,
        phrases=phrases,
        blanks=blanks,
        choices=choices,
        tables=tables,
        h_lines=lines,
        v_lines=[v for v in vs_merged if v[2] - v[1] >= 8],
        body_size=body,
        boxes=sorted(boxes, key=lambda b: (b.rect[1], b.rect[0])),
    )
