"""Servis: zdravlje i prijem obrasca (bootstrap-architecture 5.1–5.3, spec form-analysis)."""

from __future__ import annotations

import jsonschema

from app.config import ANALYZER_VERSION
from conftest import make_form_pdf, make_pdf


def test_health_reports_version_and_catalog_size(client, catalog):
    res = client.get("/health")
    assert res.status_code == 200
    assert res.json() == {"status": "healthy", "version": ANALYZER_VERSION, "catalog_keys": len(catalog.profile_keys)}
    assert res.json()["catalog_keys"] == 29


def test_valid_pdf_returns_result_of_contract_shape(client, analysis_schema):
    res = client.post("/analyze", files={"file": ("zahtev-za-potvrdu.pdf", make_form_pdf(), "application/pdf")})
    assert res.status_code == 200
    body = res.json()
    jsonschema.validate(body, analysis_schema)
    assert body["analyzer_version"] == ANALYZER_VERSION == client.get("/health").json()["version"]
    assert body["document_name"] == "zahtev za potvrdu"
    assert [f["label"] for f in body["fields"]] == ["Ime", "Svrha zahteva"]
    assert res.headers["x-tapni-semantic-candidates"] == body["fields"][1]["id"]


def test_pdf_without_fields_is_rejected(client):
    res = client.post("/analyze", files={"file": ("prazan.pdf", make_pdf(), "application/pdf")})
    assert res.status_code == 422
    assert res.json()["code"] == "unreadable_file"
    assert "nisu pronađena polja" in res.json()["detail"]


def test_document_name_from_pdf_title(client):
    pdf = make_form_pdf(title="Zahtev za potvrdu o studiranju")
    body = client.post("/analyze", files={"file": ("x.pdf", pdf, "application/pdf")}).json()
    assert body["document_name"] == "Zahtev za potvrdu o studiranju"


def test_non_pdf_is_rejected(client):
    res = client.post("/analyze", files={"file": ("slika.png", b"\x89PNG\r\n\x1a\n" + b"0" * 100, "image/png")})
    assert res.status_code == 400
    assert res.headers["content-type"].startswith("application/problem+json")
    assert res.json()["code"] == "unsupported_file"
    assert "nije PDF" in res.json()["detail"]


def test_too_large_file_is_rejected(client):
    big = b"%PDF-1.7\n" + b"0" * (1024 * 1024 + 10)
    res = client.post("/analyze", files={"file": ("veliki.pdf", big, "application/pdf")})
    assert res.status_code == 400
    assert res.json()["code"] == "file_too_large"
    assert "MB" in res.json()["detail"]


def test_corrupted_pdf_gives_controlled_error_and_service_keeps_working(client):
    broken = b"%PDF-1.7\n" + b"\x00ostecen sadrzaj" * 200
    res = client.post("/analyze", files={"file": ("ostecen.pdf", broken, "application/pdf")})
    assert res.status_code == 422
    assert res.json()["code"] == "unreadable_file"
    assert "ne može da se pročita" in res.json()["title"]
    # servis i dalje prima zahteve
    assert client.post("/analyze", files={"file": ("ok.pdf", make_form_pdf(), "application/pdf")}).status_code == 200


def test_truncated_pdf_is_unreadable(client):
    data = make_pdf()
    res = client.post("/analyze", files={"file": ("pola.pdf", data[: len(data) // 3], "application/pdf")})
    assert res.status_code == 422
    assert res.json()["code"] == "unreadable_file"


def test_missing_file_field(client):
    res = client.post("/analyze", data={"nesto": "drugo"})
    assert res.status_code == 400
    assert res.json()["code"] == "invalid_request"


def test_no_outbound_calls(client, monkeypatch):
    """Analiza radi bez mreže: svaki pokušaj otvaranja konekcije obara test."""
    import socket

    def blocked(*args, **kwargs):
        raise AssertionError("analizator ne sme da otvara mrežne konekcije")

    monkeypatch.setattr(socket, "create_connection", blocked)
    monkeypatch.setattr(socket.socket, "connect", blocked)
    res = client.post("/analyze", files={"file": ("ok.pdf", make_form_pdf(), "application/pdf")})
    assert res.status_code == 200
