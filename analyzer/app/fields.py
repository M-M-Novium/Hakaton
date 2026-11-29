"""Sirova polja pronađena u dokumentu, pre predloga ključa i izvora."""

from __future__ import annotations

from dataclasses import dataclass, field

from .layout import Rect


@dataclass
class RawOption:
    value: str
    label: str
    rect: Rect | None = None


@dataclass
class RawField:
    label: str
    page: int
    rect: Rect
    kind: str  # line | lines | comb | cell | box | choice | yes_no | selection_table | checkbox | option_line | acroform
    type_hint: str | None = None  # tip koji sledi iz oblika (textarea, date, radio, multiselect, boolean, ...)
    options: list[RawOption] = field(default_factory=list)
    pdf_field_name: str | None = None
    name: str | None = None  # naziv AcroForm polja, za poređenje sa sinonimima
    service: bool = False  # u delu obrasca koji popunjava služba
    signature: bool = False
    cells: int = 0
    segments: list[Rect] = field(default_factory=list)  # delovi mesta (dan/mesec/godina, kvadratići)
    date_line: bool = False  # „У Нишу, ____ године“: datum popunjavanja
