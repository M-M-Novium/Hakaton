"""Običan PDF bez AcroForm polja: mesta za upis iz rasporeda (spec field-extraction, „Polja običnog PDF-a“).

Obrasci se crtaju u testu (izmišljen sadržaj, latinica bez dijakritika zbog ugrađenog fonta).
"""

from __future__ import annotations

import jsonschema
import pymupdf

from app.analysis import analyze
from app.pdf_input import open_pdf


def _doc():
    doc = pymupdf.open()
    return doc, doc.new_page(width=595, height=842)


def _result(doc, catalog, analysis_schema):
    data = doc.tobytes()
    doc.close()
    pdf = open_pdf(data)
    try:
        result = analyze(pdf, catalog, "obrazac.pdf")
    finally:
        pdf.close()
    jsonschema.validate(result.to_json(), analysis_schema)
    return result


def _line(page, x0, x1, y):
    page.draw_line((x0, y), (x1, y), color=(0, 0, 0), width=0.5)


def _by_label(result):
    return {f.label: f for f in result.fields}


def test_line_with_left_label_caption_and_heading(catalog, analysis_schema):
    doc, page = _doc()
    page.insert_text((50, 100), "Prezime:", fontsize=11)
    _line(page, 120, 400, 102)
    _line(page, 120, 220, 150)
    page.insert_text((140, 160), "(broj indeksa)", fontsize=8)
    page.insert_text((50, 200), "IME I PREZIME STUDENTA", fontsize=11, fontname="hebo")
    _line(page, 50, 300, 225)
    f = _by_label(_result(doc, catalog, analysis_schema))
    assert f["Prezime"].profile_key == "personal.last_name"
    assert f["broj indeksa"].profile_key == "education.student_index"
    assert f["Ime i prezime studenta"].profile_key == "personal.full_name"
    # mesto upisa je pravougaonik iznad linije na stranici 0
    p = f["Prezime"].placement
    assert p.page == 0 and p.rect[0] == 120 and p.rect[2] == 400 and p.rect[1] < 102 <= p.rect[3] + 0.5


def test_table_cells_and_yes_no(catalog, analysis_schema):
    doc, page = _doc()
    rows = [("E-mail", ""), ("Pripadnik afirmativnih mera", "DA            NE")]
    y = 100
    for label, value in rows:
        page.draw_rect(pymupdf.Rect(50, y, 250, y + 30), color=(0, 0, 0), width=0.5)
        page.draw_rect(pymupdf.Rect(250, y, 550, y + 30), color=(0, 0, 0), width=0.5)
        page.insert_text((55, y + 19), label, fontsize=10)
        if value:
            page.insert_text((300, y + 19), value, fontsize=10)
        y += 30
    f = _by_label(_result(doc, catalog, analysis_schema))
    assert f["E-mail"].profile_key == "contact.email" and f["E-mail"].type == "email"
    yn = f["Pripadnik afirmativnih mera"]
    assert yn.type == "radio" and [o.value for o in yn.options] == ["da", "ne"]
    assert all(o.rect is not None for o in yn.options)


def test_choice_list_with_codes(catalog, analysis_schema):
    doc, page = _doc()
    page.insert_text((50, 100), "9. POL", fontsize=10)
    page.insert_text((60, 114), "Muski ............................ 1", fontsize=10)
    page.insert_text((60, 128), "Zenski ........................... 2", fontsize=10)
    page.insert_text((50, 170), "7. NACIN FINANSIRANJA STUDIJA", fontsize=10)
    page.insert_text((60, 184), "Budzet ........................... 1", fontsize=10)
    page.insert_text((60, 198), "Samofinansiranje ................. 2", fontsize=10)
    f = _by_label(_result(doc, catalog, analysis_schema))
    sex = f["Pol"]
    assert sex.profile_key == "personal.sex" and sex.type == "select"
    assert [o.value for o in sex.options] == ["male", "female"]
    fin = f["Nacin finansiranja studija"]
    assert fin.source == "manual" and fin.type == "radio"
    assert [(o.value, o.label) for o in fin.options] == [("1", "Budzet"), ("2", "Samofinansiranje")]
    assert all(len(o.rect) == 4 for o in fin.options)


def test_comb_boxes_and_big_box(catalog, analysis_schema):
    doc, page = _doc()
    page.insert_text((50, 100), "1. JMBG", fontsize=10)
    for i in range(13):
        _line(page, 120 + i * 13, 120 + i * 13 + 12.5, 115)
    page.insert_text((50, 160), "Kratak opis teme rada:", fontsize=10)
    page.draw_rect(pymupdf.Rect(50, 170, 550, 280), color=(0, 0, 0), width=0.5)
    f = _by_label(_result(doc, catalog, analysis_schema))
    assert f["JMBG"].profile_key == "personal.jmbg"
    assert f["Kratak opis teme rada"].type == "textarea" and f["Kratak opis teme rada"].source == "manual"


def test_signature_and_service_section_are_not_requested(catalog, analysis_schema):
    doc, page = _doc()
    page.insert_text((50, 100), "Ime:", fontsize=11)
    _line(page, 90, 300, 102)
    page.insert_text((400, 150), "Student", fontsize=11)
    _line(page, 380, 520, 180)
    page.insert_text((50, 400), "SLUZBA ZA STUDENTSKA PITANJA", fontsize=11, fontname="hebo")
    page.insert_text((50, 440), "Napomena:", fontsize=11)
    _line(page, 130, 500, 442)
    f = _by_label(_result(doc, catalog, analysis_schema))
    assert f["Ime"].source == "profile"
    assert f["Student"].source == "ignored"  # linija za potpis ispod uloge
    assert f["Napomena"].source == "ignored"  # deo za službu


def test_numbered_rows_table_is_skipped(catalog, analysis_schema):
    doc, page = _doc()
    page.insert_text((50, 80), "Ime:", fontsize=11)
    _line(page, 90, 300, 82)
    y = 120
    for n in range(1, 6):
        for x0, x1 in ((50, 80), (80, 400), (400, 450)):
            page.draw_rect(pymupdf.Rect(x0, y, x1, y + 20), color=(0, 0, 0), width=0.5)
        page.insert_text((55, y + 14), f"{n}.", fontsize=10)
        y += 20
    result = _result(doc, catalog, analysis_schema)
    assert [f.label for f in result.fields] == ["Ime"]


def test_separator_and_box_edges_are_not_fields(catalog, analysis_schema):
    doc, page = _doc()
    page.insert_text((50, 80), "Ime:", fontsize=11)
    _line(page, 90, 300, 82)
    page.insert_text((50, 120), "Tekst pasusa koji se ne popunjava.", fontsize=11)
    _line(page, 40, 555, 140)  # razdvajanje delova, bez oznake
    page.insert_text((50, 170), "Podvucen naslov", fontsize=11)
    _line(page, 50, 140, 172)  # podvučen tekst
    result = _result(doc, catalog, analysis_schema)
    assert [f.label for f in result.fields] == ["Ime"]


def test_date_in_parts_is_filling_date(catalog, analysis_schema):
    """„У Нишу, дана __.__.______. године“: jedan datum sa delovima za dan, mesec i godinu, popunjava ga server."""
    doc, page = _doc()
    page.insert_text((50, 100), "Datum rodjenja: ______________", fontsize=11)
    page.insert_text((50, 140), "U Nisu, dana __.__.______. godine", fontsize=11)
    page.insert_text((50, 180), "JMBG", fontsize=11)
    for i in range(13):
        _line(page, 100 + i * 13, 100 + i * 13 + 12.5, 182)
    f = _by_label(_result(doc, catalog, analysis_schema))
    birth = f["Datum rodjenja"]
    assert (birth.source, birth.profile_key, birth.auto_value) == ("profile", "personal.date_of_birth", None)
    today = f["Datum"]
    assert (today.type, today.source, today.auto_value) == ("date", "auto", "current_date")
    assert today.field_slug is None and today.profile_key is None
    segs = today.placement.segments
    assert len(segs) == 3 and segs[0][2] < segs[1][0] < segs[2][0]
    assert today.placement.rect[0] == segs[0][0] and today.placement.rect[2] == segs[2][2]
    assert len(f["JMBG"].placement.segments) == 13


def test_date_line_with_year_word(catalog, analysis_schema):
    doc, page = _doc()
    page.insert_text((50, 100), "Ime: ______________", fontsize=11)
    page.insert_text((50, 140), "U Beogradu, ______________ godine", fontsize=11)
    f = _by_label(_result(doc, catalog, analysis_schema))
    assert (f["Datum"].source, f["Datum"].auto_value) == ("auto", "current_date")
    assert f["Datum"].placement.segments is None


def test_personal_data_in_service_section_comes_from_profile(catalog, analysis_schema):
    doc, page = _doc()
    page.insert_text((50, 300), "POPUNJAVA SLUZBA ZA STUDENTSKA PITANJA", fontsize=11, fontname="hebo")
    page.insert_text((50, 340), "JMBG:", fontsize=11)
    _line(page, 100, 300, 342)
    page.insert_text((50, 380), "Broj predmeta:", fontsize=11)
    _line(page, 140, 300, 382)
    page.insert_text((50, 420), "Napomena:", fontsize=11)
    _line(page, 130, 500, 422)
    f = _by_label(_result(doc, catalog, analysis_schema))
    assert (f["JMBG"].source, f["JMBG"].profile_key) == ("profile", "personal.jmbg")
    assert f["Broj predmeta"].source == "ignored"
    assert f["Napomena"].source == "ignored"


def test_scan_with_ocr_text_does_not_crash(catalog, analysis_schema):
    """Sken prošao kroz OCR (slika preko cele strane + nevidljiv tekst): analiza vraća rezultat, a ne grešku.

    Regresija: grana za skenove je listu kvadratića (`boxes`) prepisivala okvirima teksta.
    """
    src = pymupdf.open()
    page = src.new_page(width=595, height=842)
    page.insert_text((72, 120), "SIMULACIJA", fontsize=11)
    page.insert_text((72, 200), "Ime i prezime:", fontsize=11)
    page.draw_line((160, 202), (420, 202), width=0.8)
    pix = page.get_pixmap(dpi=150)
    scan = pymupdf.open()
    out = scan.new_page(width=595, height=842)
    out.insert_image(out.rect, pixmap=pix)
    out.insert_text((72, 120), "SIMULACIJA", fontsize=11, render_mode=3)
    out.insert_text((72, 200), "Ime i prezime:", fontsize=11, render_mode=3)
    pdf = open_pdf(scan.tobytes())
    try:
        result = analyze(pdf, catalog, "sken-ocr.pdf")
    finally:
        pdf.close()
    body = result.model_dump(mode="json", exclude_unset=True)
    jsonschema.validate(body, analysis_schema)
    assert any(f["label"].startswith("Ime i prezime") for f in body["fields"])
