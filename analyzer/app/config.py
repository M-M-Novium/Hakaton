"""Podešavanja analizatora iz okruženja."""

from __future__ import annotations

import os
from dataclasses import dataclass
from pathlib import Path

# Verzija pravila izvlačenja i mapiranja. Povećava se pri svakoj izmeni pravila (TAPNI_SPEC.md 7.3).
# rules-0: servis prima PDF i vraća praznu listu polja (bootstrap-architecture).
# rules-1: AcroForm i običan PDF (raspored), poklapanje sa sinonimima iz kataloga (mvp-flow-a, grupa 4).
# rules-2: datum u delovima (__.__.____) i datum popunjavanja kao `auto` (`current_date`); delovi kvadratića.
# rules-3: lični podaci (polja sa ključem iz kataloga) u delu za službu ostaju iz profila.
# rules-4: sken sa OCR tekstom (linije iz piksela), odeljci za službu i korisnika, izbor slovom, dopuna ДА/НЕ.
# rules-5: kvadratići za označavanje (☐, Wingdings, nacrtan kvadrat) kao izbor, linija uz opciju, oznaka ćelije
#          „red – kolona“ u tabeli sa zaglavljem, naslov bez numerisanog dela, niz kvadratića iz pravougaonika jednom.
ANALYZER_VERSION = "rules-5"

DEFAULT_MAX_UPLOAD_BYTES = 10 * 1024 * 1024


def _default_catalog_dir() -> Path:
    # analyzer/app/config.py -> koren repoa/catalog
    return Path(__file__).resolve().parents[2] / "catalog"


@dataclass(frozen=True)
class Settings:
    catalog_dir: Path
    max_upload_bytes: int = DEFAULT_MAX_UPLOAD_BYTES
    # putanja do fonta za /fill; bez nje se traži Times New Roman, pa Liberation Serif (app/fonts.py)
    fill_font: str | None = None

    @classmethod
    def from_env(cls) -> "Settings":
        catalog_dir = os.environ.get("TAPNI_CATALOG_DIR")
        max_bytes = os.environ.get("TAPNI_MAX_UPLOAD_BYTES")
        return cls(
            catalog_dir=Path(catalog_dir) if catalog_dir else _default_catalog_dir(),
            max_upload_bytes=int(max_bytes) if max_bytes else DEFAULT_MAX_UPLOAD_BYTES,
            fill_font=os.environ.get("TAPNI_FILL_FONT") or None,
        )
