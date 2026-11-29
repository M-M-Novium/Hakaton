"""Stvarni prazni obrasci iz docs/ (obični PDF-ovi bez AcroForm polja, ćirilica).

Proverava se da rezultat prolazi ugovor i da su ključna polja svakog obrasca prepoznata kako treba. Ako docs/
nije u repou, testovi se preskaču.
"""

from __future__ import annotations

import jsonschema
import pytest

from app.analysis import analyze
from app.models import catalog_errors
from app.pdf_input import open_pdf
from conftest import DOCS_DIR

pytestmark = pytest.mark.skipif(not DOCS_DIR.is_dir(), reason="docs/ sa primerima obrazaca nije prisutan")

# skenovi bez ijednog znaka teksta se odbijaju (test_scan_without_text_is_explained)
NO_TEXT = {"Upitnik-za-davaoce.pdf", "upitnik-davaoci-nis.pdf"}
ALL = sorted(p.name for p in DOCS_DIR.glob("*.pdf") if p.name not in NO_TEXT) if DOCS_DIR.is_dir() else []


def _analyze(name, catalog):
    pdf = open_pdf((DOCS_DIR / name).read_bytes())
    try:
        return analyze(pdf, catalog, name)
    finally:
        pdf.close()


def _fields(result):
    return {f.label: f for f in result.fields}


@pytest.mark.parametrize("name", ALL)
def test_every_example_gives_valid_result(name, catalog, analysis_schema):
    result = _analyze(name, catalog)
    jsonschema.validate(result.to_json(), analysis_schema)
    assert catalog_errors(result, catalog) == []
    assert result.fields, "obrazac ima bar jedno polje"
    assert len({f.id for f in result.fields}) == len(result.fields)
    keys = [f.profile_key for f in result.fields if f.profile_key]
    assert len(keys) == len(set(keys)), "isti ključ ima najviše jedno polje"
    for f in result.fields:
        x0, y0, x1, y1 = f.placement.rect
        assert 0 <= x0 < x1 <= 700 and 0 <= y0 < y1 <= 900


def test_thesis_topic_request(catalog):
    r = _analyze("zahtev-za-dodelu-teme-2024.pdf", catalog)
    f = _fields(r)
    assert r.document_name.startswith("Захтев за доделу теме")
    assert f["бр. индекса"].profile_key == "education.student_index"
    assert f["име и презиме"].profile_key == "personal.full_name"
    assert f["Кратак опис теме завршног / дипломског / мастер рада"].type == "textarea"
    # linije za potpis i sve ispod „СЛУЖБА ЗА СТУДЕНТСКА ПИТАЊА“ se ne traže od studenta
    for label in ("Ментор", "Студент", "Катедра за", "Шеф Катедре", "Број пријаве"):
        assert f[label].source == "ignored", label
    assert sum(1 for x in r.fields if x.source != "ignored") == 9


def test_statistics_form(catalog):
    f = _fields(_analyze("obrazac-sv20-2026-2027.pdf", catalog))
    assert f["ЈМБГ"].profile_key == "personal.jmbg"
    sex = f["Пол"]
    assert sex.profile_key == "personal.sex" and [o.value for o in sex.options] == ["male", "female"]
    assert all(o.rect for o in sex.options)
    study = f["Врста и степен студија"]
    assert study.type == "radio" and [o.value for o in study.options] == [str(n) for n in range(1, 10)]
    assert f["Извор средстава за живот током студија"].type == "multiselect"  # „могуће је заокружити више“
    assert f["Школска спрема родитеља – Оца"].type == "radio"
    assert f["Школска спрема родитеља – Мајке"].type == "radio"
    assert f["Година рођења"].type == "number"
    assert f["Потпис студента"].source == "ignored"


def test_enrollment_sheet(catalog):
    r = _analyze("prijavni-list-za-upis-semestra-2026-2027.pdf", catalog)
    f = _fields(r)
    assert f["Број мобилног телефона"].profile_key == "contact.phone"
    assert f["E-mail"].profile_key == "contact.email"
    assert [o.value for o in f["Припадник афирмативних мера"].options] == ["da", "ne"]
    # tabela sa redovima 1.–15. (ponavljanje) se preskače
    assert not any(x.label[:1].isdigit() for x in r.fields)


def test_elective_courses_selection(catalog):
    f = _fields(_analyze("izborni-oas-2019-rii-3.pdf", catalog))
    sel = f["Списак изборних предмета у V семестру"]
    assert sel.type == "multiselect"
    assert [o.value for o in sel.options] == ["3ОЕР5А01", "3ОЕР5А02", "3ОЕР5А03"]
    assert sel.options[0].label == "Увод у теорију игара"


def test_statement_multiline_title(catalog):
    f = _fields(_analyze("izjava-o-samostalnosti-i-orignalnosti-izrade-rada-2024.pdf", catalog))
    title = next(x for label, x in f.items() if label.startswith("Изјављујем"))
    assert title.type == "textarea"
    assert f["Датум"].type == "date"


def test_filling_dates_are_automatic(catalog):
    f = _analyze("zahtev-za-dodelu-teme-2024.pdf", catalog)
    auto = [x for x in f.fields if x.source == "auto"]
    assert auto and all(x.type == "date" and x.auto_value == "current_date" for x in auto)
    # datumi u delu za službu ostaju polja koja se ne traže
    assert any(x.type == "date" and x.source == "ignored" for x in f.fields)


OBRASCI_DIR = DOCS_DIR  # obrasci su premešteni u docs/


@pytest.mark.skipif(not (OBRASCI_DIR / "izjava-pristanak-obarade-podataka-o-licnosti2026.pdf").exists(), reason="nema obrasca")
def test_consent_date_in_parts(catalog):
    pdf = open_pdf((OBRASCI_DIR / "izjava-pristanak-obarade-podataka-o-licnosti2026.pdf").read_bytes())
    try:
        r = analyze(pdf, catalog, "izjava.pdf")
    finally:
        pdf.close()
    f = _fields(r)
    date = f["Датум"]
    assert (date.type, date.source, date.auto_value) == ("date", "auto", "current_date")
    assert len(date.placement.segments) == 3
    assert f["име и презиме"].profile_key == "personal.full_name"
    assert f["својеручни потпис"].source == "ignored"


@pytest.mark.skipif(not (DOCS_DIR / "upitnik_za_davaoce.pdf").exists(), reason="nema upitnika")
def test_questionnaire(catalog):
    r = _analyze("upitnik_za_davaoce.pdf", catalog)
    first_page = {x.label: x for x in r.fields if x.placement.page == 0}
    # „ову страну попуњава службено лице“: službenik piše, ali lični podaci davaoca dolaze iz profila
    personal = {
        "Име и презиме": "personal.full_name", "ЈМБГ": "personal.jmbg", "Датум рођења": "personal.date_of_birth",
        "Пол": "personal.sex", "Место": "address.city", "Адреса": "address.street", "мобилни тел": "contact.phone",
        "Предузеће": "employment.employer", "Занимање": "employment.occupation",
    }
    for label, key in personal.items():
        assert (first_page[label].source, first_page[label].profile_key) == ("profile", key), label
    # ono što nije lični podatak (šifra, krvna grupa, nalazi, potpisi) popunjava službenik
    for label in ("Шиф. даваоца", "Крвна група", "Датум давања", "Напомена", "Потпис лекара"):
        assert first_page[label].source == "ignored", label
    questions = [x for x in r.fields if x.placement.page == 1 and x.type == "radio"]
    assert len(questions) >= 27
    assert all({o.value for o in q.options} <= {"da", "ne", "ne_znam"} for q in questions)


SCAN_OCR = OBRASCI_DIR / "Upitnik-za-davaoce-ocr.pdf"


@pytest.mark.skipif(not SCAN_OCR.exists(), reason="nema skena sa OCR tekstom")
def test_scanned_form_with_ocr_text(catalog, analysis_schema):
    pdf = open_pdf(SCAN_OCR.read_bytes())
    try:
        r = analyze(pdf, catalog, SCAN_OCR.name)
    finally:
        pdf.close()
    jsonschema.validate(r.to_json(), analysis_schema)
    top = {x.label: x for x in r.fields if x.placement.page == 0 and x.placement.rect[1] < 300}
    # mesta su iz piksela: kvadratići za broj davaoca (6), linija za adresu postoji
    assert len(top["Број даваоца"].placement.segments) == 6
    assert top["Адреса становања"].profile_key == "address.street"
    # deo „ПОПУЊАВА ДАВАЛАЦ“ nije deo za službu, iako je ispod njega „ПОПУЊАВА СЛУЖБЕНО ЛИЦЕ“
    assert (top["Датум"].source, top["Датум"].auto_value) == ("auto", "current_date")
    sex = top["Пол"]
    assert sex.profile_key == "personal.sex" and [o.value for o in sex.options] == ["male", "female"]
    assert all(o.rect for o in sex.options)
    for label, key in {"ЈМБГ": "personal.jmbg", "Датум и година рођења": "personal.date_of_birth",
                       "Место": "address.city", "моб. тел": "contact.phone"}.items():
        assert top[label].profile_key == key, label
    # linija ispod oznake leži na liniji iz slike, ne na proceni OCR-a
    date = top["Датум"].placement.rect
    assert 120 <= date[3] <= 126 and date[2] - date[0] < 90
    questions = [x for x in r.fields if x.placement.page == 1 and x.type == "radio"]
    assert len(questions) >= 33
    assert all([o.value for o in q.options] == ["da", "ne"] for q in questions)


@pytest.mark.skipif(not (OBRASCI_DIR / "upitnik-davaoci-nis.pdf").exists(), reason="nema skena")
def test_scan_without_text_is_explained(catalog):
    from app.pdf_input import InputError

    pdf = open_pdf((OBRASCI_DIR / "upitnik-davaoci-nis.pdf").read_bytes())
    try:
        with pytest.raises(InputError) as ex:
            analyze(pdf, catalog, "sken.pdf")
    finally:
        pdf.close()
    assert ex.value.code == "unreadable_file" and "OCR" in ex.value.detail
