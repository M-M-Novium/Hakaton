"""Prijem otpremljenog fajla: tip, veličina i čitljivost.

Sadržaj obrasca je nepouzdan ulaz: tretira se isključivo kao podaci, a svaka greška pri čitanju postaje
kontrolisana greška `unreadable_file` umesto pada servisa.
"""

from __future__ import annotations

import io
import logging
from dataclasses import dataclass

import pymupdf
from pypdf import PdfReader

log = logging.getLogger(__name__)

PDF_MAGIC = b"%PDF-"
# Neki alati pre zaglavlja upišu par bajtova; PDF dozvoljava zaglavlje u prvih 1024 bajta.
MAGIC_WINDOW = 1024

# PyMuPDF inače ispisuje upozorenja o oštećenim fajlovima na stderr.
pymupdf.TOOLS.mupdf_display_errors(False)
pymupdf.TOOLS.mupdf_display_warnings(False)


class InputError(Exception):
    def __init__(self, status: int, code: str, title: str, detail: str):
        self.status = status
        self.code = code
        self.title = title
        self.detail = detail
        super().__init__(detail)


def unsupported_file() -> InputError:
    return InputError(400, "unsupported_file", "Tip fajla nije podržan", "Fajl nije PDF. Otpremite obrazac u PDF formatu.")


def file_too_large(limit: int) -> InputError:
    mb = limit / (1024 * 1024)
    return InputError(400, "file_too_large", "Fajl je prevelik", f"Fajl je veći od dozvoljenih {mb:g} MB.")


def unreadable_file(detail: str = "Fajl ne može da se pročita. Proverite da PDF nije oštećen ili zaštićen lozinkom.") -> InputError:
    return InputError(422, "unreadable_file", "Fajl ne može da se pročita", detail)


@dataclass
class OpenedPdf:
    """PDF otvoren sa obe biblioteke: pypdf za AcroForm strukturu, PyMuPDF za tekst i raspored."""

    data: bytes
    reader: PdfReader
    doc: pymupdf.Document

    @property
    def page_count(self) -> int:
        return self.doc.page_count

    @property
    def title(self) -> str | None:
        title = (self.doc.metadata or {}).get("title") or ""
        title = title.strip()
        return title or None

    def close(self) -> None:
        self.doc.close()


def check_pdf_bytes(data: bytes, limit: int) -> None:
    if len(data) > limit:
        raise file_too_large(limit)
    if PDF_MAGIC not in data[:MAGIC_WINDOW]:
        raise unsupported_file()


def open_pdf(data: bytes) -> OpenedPdf:
    try:
        doc = pymupdf.open(stream=data, filetype="pdf")
    except Exception:
        log.info("PyMuPDF ne može da otvori fajl")
        raise unreadable_file() from None
    try:
        if doc.needs_pass or doc.is_encrypted:
            raise unreadable_file("PDF je zaštićen lozinkom. Otpremite obrazac bez zaštite.")
        if doc.page_count < 1:
            raise unreadable_file()
        # Ako fajl nema ispravnu strukturu, MuPDF ga "popravi" u prazan dokument; to nije obrazac.
        if doc.is_repaired and not any(page.get_text().strip() or page.first_widget for page in doc):
            raise unreadable_file()
        reader = PdfReader(io.BytesIO(data), strict=False)
        _ = len(reader.pages)
        return OpenedPdf(data=data, reader=reader, doc=doc)
    except InputError:
        doc.close()
        raise
    except Exception:
        doc.close()
        log.info("pypdf ne može da pročita fajl")
        raise unreadable_file() from None
