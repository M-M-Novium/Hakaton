from __future__ import annotations

import io
import json
import sys
from pathlib import Path

import pymupdf
import pytest
from fastapi.testclient import TestClient

ANALYZER_DIR = Path(__file__).resolve().parents[1]
REPO_ROOT = ANALYZER_DIR.parent
sys.path.insert(0, str(ANALYZER_DIR))

from app.catalog import load_catalog  # noqa: E402
from app.config import Settings  # noqa: E402
from app.main import create_app  # noqa: E402

CATALOG_DIR = REPO_ROOT / "catalog"
CONTRACTS_DIR = REPO_ROOT / "contracts"


@pytest.fixture(scope="session")
def catalog():
    return load_catalog(CATALOG_DIR)


@pytest.fixture()
def client(catalog):
    app = create_app(Settings(catalog_dir=CATALOG_DIR, max_upload_bytes=1024 * 1024), catalog)
    with TestClient(app) as c:
        yield c


@pytest.fixture(scope="session")
def analysis_schema():
    return json.loads((CONTRACTS_DIR / "schemas" / "analysis-result.schema.json").read_text(encoding="utf-8"))


DOCS_DIR = REPO_ROOT / "docs"


def make_pdf(text: str = "Zahtev - SIMULACIJA", title: str | None = None, lines: list[tuple] | None = None) -> bytes:
    """Mali ispravan PDF napravljen u testu (izmišljen sadržaj). `lines`: [(x, y, tekst), ...] za obrazac
    sa poljima; bez njih PDF ima samo naslov i nijedno mesto za upis."""
    doc = pymupdf.open()
    page = doc.new_page(width=595, height=842)
    page.insert_text((72, 72), text, fontsize=11)
    for x, y, t in lines or []:
        page.insert_text((x, y), t, fontsize=11)
    if title:
        doc.set_metadata({"title": title})
    buf = io.BytesIO()
    doc.save(buf)
    doc.close()
    return buf.getvalue()


def make_form_pdf(title: str | None = None) -> bytes:
    """Običan PDF sa dve linije za upis: „Ime: ____“ i „Svrha zahteva: ____“."""
    return make_pdf(
        title=title,
        lines=[(72, 120, "Ime: ______________________"), (72, 160, "Svrha zahteva: ____________________")],
    )


def rename_on_state(doc, page, name: str, index: int, value: str) -> None:
    """PyMuPDF ne zadaje ime uključenog stanja radio dugmeta; preimenuje se u vrednost opcije."""
    xref = [w for w in page.widgets() if w.field_name == name][index].xref
    for key in ("AP/N", "AP/D"):
        kind, val = doc.xref_get_key(xref, key)
        if kind == "dict":
            doc.xref_set_key(xref, key, val.replace("/None", f"/{value}").replace("/Yes", f"/{value}"))


def make_widget_pdf(specs, title: str | None = None) -> bytes:
    """specs: [(naziv, opis ili None, vrsta, opcije, tekst levo od polja ili None)]
    vrste: text, multiline, check, combo, radio (opcije su vrednosti dugmića iste grupe)."""
    doc = pymupdf.open()
    page = doc.new_page(width=595, height=842)
    y = 80
    for name, label, kind, options, side_text in specs:
        if side_text:
            page.insert_text((50, y + 12), side_text, fontsize=11)
        buttons = options if kind == "radio" else [None]
        for i, value in enumerate(buttons):
            w = pymupdf.Widget()
            w.field_name = name
            if label:
                w.field_label = label
            w.rect = pymupdf.Rect(250, y, 500, y + 16)
            if kind in ("text", "multiline"):
                w.field_type = pymupdf.PDF_WIDGET_TYPE_TEXT
                if kind == "multiline":
                    w.field_flags = 1 << 12
                    w.rect = pymupdf.Rect(250, y, 500, y + 50)
            elif kind == "check":
                w.field_type = pymupdf.PDF_WIDGET_TYPE_CHECKBOX
                w.rect = pymupdf.Rect(250, y, 264, y + 14)
            elif kind == "combo":
                w.field_type = pymupdf.PDF_WIDGET_TYPE_COMBOBOX
                w.choice_values = options
            elif kind == "radio":
                w.field_type = pymupdf.PDF_WIDGET_TYPE_RADIOBUTTON
                w.rect = pymupdf.Rect(250 + i * 120, y, 264 + i * 120, y + 14)
            page.add_widget(w)
            if kind == "radio":
                rename_on_state(doc, page, name, i, value)
        y += 60 if kind == "multiline" else 30
    if title:
        doc.set_metadata({"title": title})
    data = doc.tobytes()
    doc.close()
    return data
