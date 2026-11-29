"""Izvlačenje AcroForm polja (mvp-flow-a 4.1, spec field-extraction „Izvlačenje polja iz PDF obrasca“, „Oznaka polja“).

Obrasci se prave u testu (izmišljen sadržaj); stvarni obrasci ustanova nisu u repou.
"""

from __future__ import annotations

import io

import jsonschema
import pymupdf
import pypdf

from app.analysis import analyze
from app.pdf_input import open_pdf
from conftest import make_widget_pdf as _widget_pdf


def _analyze(data: bytes, catalog, filename="obrazac.pdf"):
    pdf = open_pdf(data)
    try:
        return analyze(pdf, catalog, filename)
    finally:
        pdf.close()


# Izmišljen obrazac (SIMULACIJA) sa svim vrstama AcroForm polja.
MASTER = [
    ("ime", "Ime", "text", None, None),
    ("prezime", "Prezime", "text", None, None),
    ("ime_oca", "Ime oca", "text", None, None),
    ("jmbg", "JMBG", "text", None, None),
    ("datum_rodjenja", "Datum rođenja", "text", None, None),
    ("email", "E-mail adresa", "text", None, None),
    ("telefon", "Broj mobilnog telefona", "text", None, None),
    ("studijski_program", "Studijski program", "combo", ["Softversko inženjerstvo", "Nauka o podacima"], None),
    ("finansiranje", "Način finansiranja", "radio", ["budzet", "samofinansiranje"], None),
    ("saglasnost", "Saglasan sam sa uslovima studiranja", "check", None, None),
    ("svrha", "Svrha zahteva", "multiline", None, None),
    ("datum", "Datum", "text", None, None),
    ("datum_podnosenja", "Datum podnošenja", "text", None, None),
    ("potpis", "Potpis kandidata", "text", None, None),
    ("broj_predmeta", "Popunjava služba: broj predmeta", "text", None, None),
]
EXPECTED = {
    "ime": ("profile", "text", "personal.first_name"),
    "prezime": ("profile", "text", "personal.last_name"),
    "ime_oca": ("profile", "text", "personal.parent_name"),
    "jmbg": ("profile", "text", "personal.jmbg"),
    "datum_rodjenja": ("profile", "date", "personal.date_of_birth"),
    "email": ("profile", "email", "contact.email"),
    "telefon": ("profile", "tel", "contact.phone"),
    "studijski_program": ("manual", "select", None),
    "finansiranje": ("manual", "radio", None),
    "saglasnost": ("manual", "boolean", None),
    "svrha": ("manual", "textarea", None),
    "datum": ("auto", "date", None),
    "datum_podnosenja": ("manual", "date", None),
    "potpis": ("ignored", "text", None),
    "broj_predmeta": ("ignored", "text", None),
}


def test_every_field_exactly_once_with_source_type_and_key(catalog, analysis_schema):
    data = _widget_pdf(MASTER, title="Prijava za upis na master akademske studije")
    result = _analyze(data, catalog)
    jsonschema.validate(result.to_json(), analysis_schema)
    names = [f.placement.pdf_field_name for f in result.fields]
    pdf_names = list(pypdf.PdfReader(io.BytesIO(data)).get_fields())
    assert sorted(names) == sorted(pdf_names), "svako polje PDF-a tačno jednom (i radio grupa sa dva dugmeta)"
    assert len({f.id for f in result.fields}) == len(result.fields)
    by_name = {f.placement.pdf_field_name: f for f in result.fields}
    for name, (source, ftype, key) in EXPECTED.items():
        f = by_name[name]
        assert (f.source, f.type, f.profile_key) == (source, ftype, key), name
    assert by_name["datum"].auto_value == "current_date"
    assert by_name["datum_podnosenja"].auto_value is None
    assert [o.value for o in by_name["finansiranje"].options] == ["budzet", "samofinansiranje"]
    assert [o.label for o in by_name["studijski_program"].options] == ["Softversko inženjerstvo", "Nauka o podacima"]
    assert all(o.rect is None for o in by_name["finansiranje"].options)  # AcroForm: mesto je samo naziv polja
    assert result.document_name == "Prijava za upis na master akademske studije"


def test_text_fields_have_their_placement(catalog):
    data = _widget_pdf([("ime", None, "text", None, None), ("prezime", None, "text", None, None), ("jmbg", None, "text", None, None)])
    result = _analyze(data, catalog)
    assert [(f.placement.pdf_field_name, f.profile_key) for f in result.fields] == [
        ("ime", "personal.first_name"),
        ("prezime", "personal.last_name"),
        ("jmbg", "personal.jmbg"),
    ]


def test_label_sources(catalog):
    data = _widget_pdf([
        ("f_1", "Datum rođenja", "text", None, None),  # opis polja
        ("datum_rodjenja", None, "text", None, None),  # samo naziv
        ("x7", None, "text", None, "Mesto stanovanja"),  # tekst uz polje
        ("prezime_cyr", "Презиме", "text", None, None),  # ćirilica ostaje ćirilica
    ])
    labels = [f.label for f in _analyze(data, catalog).fields]
    assert labels == ["Datum rođenja", "Datum rodjenja", "Mesto stanovanja", "Презиме"]
