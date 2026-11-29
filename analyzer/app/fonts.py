"""Font za popunjavanje dokumenta (TAPNI_SPEC.md 7.5).

Podrazumevano je Times New Roman ako je instaliran na računaru. Taj font ima licencu Microsoft-a i ne sme da se
stavi u repo ni u Docker sliku, pa je zamena Liberation Serif (SIL OFL): iste mere slova kao Times New Roman,
latinica sa dijakriticima i ćirilica. Poslednja zamena je DejaVu Serif. Putanja do drugog fonta (TTF/OTF) se
zadaje promenljivom `TAPNI_FILL_FONT`.
"""

from __future__ import annotations

import logging
import os
from dataclasses import dataclass
from functools import lru_cache
from pathlib import Path

import pymupdf

log = logging.getLogger(__name__)

FONT_ENV = "TAPNI_FILL_FONT"

# Redosled traženja: Times New Roman (Linux msttcorefonts, Windows, macOS), Liberation Serif, DejaVu Serif.
FONT_CANDIDATES = (
    "/usr/share/fonts/truetype/msttcorefonts/Times_New_Roman.ttf",
    "/usr/share/fonts/truetype/msttcorefonts/times.ttf",
    "/usr/share/fonts/TTF/times.ttf",
    "C:/Windows/Fonts/times.ttf",
    "/Library/Fonts/Times New Roman.ttf",
    "/System/Library/Fonts/Supplemental/Times New Roman.ttf",
    "/usr/share/fonts/truetype/liberation/LiberationSerif-Regular.ttf",
    "/usr/share/fonts/truetype/liberation2/LiberationSerif-Regular.ttf",
    "/usr/share/fonts/liberation-serif/LiberationSerif-Regular.ttf",
    "/usr/share/fonts/TTF/LiberationSerif-Regular.ttf",
    "/usr/share/fonts/truetype/dejavu/DejaVuSerif.ttf",
    "/usr/share/fonts/TTF/DejaVuSerif.ttf",
)

# Slova koja font mora da ima: latinica sa dijakriticima i srpska ćirilica.
REQUIRED_CHARS = "ČĆŽŠĐčćžšđЂЈЉЊЋЏђјљњћџЖжШшЧчАаЯя"


class FontNotFound(Exception):
    pass


@dataclass(frozen=True)
class FillFont:
    path: Path
    buffer: bytes
    font: pymupdf.Font

    @property
    def name(self) -> str:
        return self.font.name


def _usable(path: Path) -> FillFont | None:
    try:
        buffer = path.read_bytes()
        font = pymupdf.Font(fontbuffer=buffer)
    except Exception:
        return None
    if not all(font.has_glyph(ord(ch)) for ch in REQUIRED_CHARS):
        log.warning("Font '%s' nema sva slova latinice i ćirilice; preskače se.", path)
        return None
    return FillFont(path=path, buffer=buffer, font=font)


@lru_cache(maxsize=4)
def find_font(explicit: str | None = None) -> FillFont:
    """Prvi upotrebljiv font: zadat putanjom (`TAPNI_FILL_FONT`), pa redom iz `FONT_CANDIDATES`."""
    explicit = explicit if explicit is not None else os.environ.get(FONT_ENV)
    if explicit:
        found = _usable(Path(explicit))
        if found is None:
            raise FontNotFound(f"Font iz {FONT_ENV} ('{explicit}') ne postoji ili nema latinicu i ćirilicu.")
        return found
    for candidate in FONT_CANDIDATES:
        path = Path(candidate)
        if path.is_file():
            found = _usable(path)
            if found is not None:
                return found
    raise FontNotFound(
        "Nije pronađen font za popunjavanje (Times New Roman, Liberation Serif ili DejaVu Serif). "
        f"Instalirajte paket fonts-liberation ili zadajte putanju u {FONT_ENV}."
    )
