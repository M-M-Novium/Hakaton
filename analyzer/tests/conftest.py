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
