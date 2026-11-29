"""Kvadratići za označavanje u običnom PDF-u: znak „☐“/„□“, kvadratić iz fonta sa simbolima i mali nacrtan kvadrat.

Obrasci se crtaju u testu (izmišljen sadržaj). Znak „□“ traži font koji ga ima (Liberation Sans u kontejneru
analizatora, Arial na Windows-u); bez takvog fonta ti testovi se preskaču, a ostali rade sa ugrađenim fontovima.
"""

from __future__ import annotations

import json
from pathlib import Path

import jsonschema
import pymupdf
import pytest

from app.analysis import analyze
from app.pdf_input import open_pdf

BOX = "□"
_FONT_CANDIDATES = [
    "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
    "C:/Windows/Fonts/arial.ttf",
    "/Library/Fonts/Arial.ttf",
]


def _box_font() -> str | None:
    for path in _FONT_CANDIDATES:
        if Path(path).is_file() and pymupdf.Font(fontfile=path).has_glyph(ord(BOX)):
            return path
    return None


BOX_FONT = _box_font()
needs_box_font = pytest.mark.skipif(BOX_FONT is None, reason="nema fonta sa znakom □")


def _doc():
    doc = pymupdf.open()
    return doc, doc.new_page(width=595, height=842)


def _text(page, x, y, text, size=11, bold=False):
    if BOX in text:
        page.insert_text((x, y), text, fontsize=size, fontname="boxfont", fontfile=BOX_FONT)
    else:
        page.insert_text((x, y), text, fontsize=size, fontname="hebo" if bold else "helv")


def _grid(page, xs, ys):
    for y in ys:
        page.draw_line((xs[0], y), (xs[-1], y), color=(0, 0, 0), width=0.5)
    for x in xs:
        page.draw_line((x, ys[0]), (x, ys[-1]), color=(0, 0, 0), width=0.5)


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


def _by_label(result):
    return {f.label: f for f in result.fields}


def _boxes(data: bytes) -> list[pymupdf.Rect]:
    doc = pymupdf.open(stream=data, filetype="pdf")
    rects = [r for page in doc for r in page.search_for(BOX)]
    doc.close()
    return rects


def _center_in(option, rects) -> bool:
    x0, y0, x1, y1 = option.rect
    point = pymupdf.Point((x0 + x1) / 2, (y0 + y1) / 2)
    return any(point in r for r in rects)


@needs_box_font
def test_yes_no_boxes_in_header_table_and_note_column(catalog, analysis_schema):
    """„Materijal | Predato | Napomena“: „□ da □ ne“ u ćeliji je izbor, a prazna ćelija desno je napomena
    tog reda; oznaka je „<red> – <kolona>“, ne tekst susedne ćelije."""
    doc, page = _doc()
    _grid(page, [60, 250, 330, 530], [100, 125, 150, 175])
    _text(page, 65, 117, "Materijal", bold=True)
    _text(page, 255, 117, "Predato", bold=True)
    _text(page, 335, 117, "Napomena (oblik)", bold=True)
    _text(page, 65, 142, "a) Izvorni kod")
    _text(page, 255, 142, f"{BOX} da  {BOX} ne")
    _text(page, 65, 167, "b) Dokumentacija")
    _text(page, 255, 167, f"{BOX} da  {BOX} ne")
    data = doc.tobytes()
    boxes = _boxes(data)
    f = _by_label(_result(doc, catalog, analysis_schema))

    delivered = f["Izvorni kod – Predato"]
    assert delivered.type == "radio" and delivered.source == "manual"
    assert [(o.value, o.label) for o in delivered.options] == [("da", "da"), ("ne", "ne")]
    assert all(_center_in(o, boxes) for o in delivered.options), "„X“ ide u kvadratić opcije"
    assert f["Izvorni kod – Napomena"].type == "text"
    assert f["Dokumentacija – Predato"].type == "radio"
    assert f["Dokumentacija – Napomena"].placement.rect[0] == 330
    assert not any("da ne" in label for label in f)


def test_signature_column_of_header_table_is_not_requested(catalog, analysis_schema):
    doc, page = _doc()
    _grid(page, [60, 180, 360, 530], [100, 125, 160, 195])
    _text(page, 65, 117, "Svojstvo", bold=True)
    _text(page, 185, 117, "Ime i prezime", bold=True)
    _text(page, 365, 117, "Potpis", bold=True)
    _text(page, 65, 147, "Clan tima 1", bold=True)
    _text(page, 185, 147, "Petar Petrovic")
    _text(page, 65, 182, "Clan tima 2", bold=True)
    _text(page, 185, 182, "Jovana Jovanovic")
    f = _by_label(_result(doc, catalog, analysis_schema))
    assert f["Clan tima 1 – Potpis"].source == "ignored"
    assert f["Clan tima 2 – Potpis"].source == "ignored"
    assert "Petar Petrovic" not in f and "Jovana Jovanovic" not in f


@needs_box_font
def test_options_in_a_value_cell_with_a_line_after_an_option(catalog, analysis_schema):
    """„Prigovor | □ nije izjavljen □ odluka od ____“: izbor iz ćelije desno od oznake; linija posle opcije je
    posebno polje (datum za „od ____“), a „drugo: ____“ je tekst uz izbor."""
    doc, page = _doc()
    _grid(page, [60, 200, 530], [100, 125, 165])
    _text(page, 65, 117, "Prigovor", bold=True)
    _text(page, 205, 117, f"{BOX} nije izjavljen   {BOX} odluka od _________")
    _text(page, 65, 147, "Nacin predaje", bold=True)
    _text(page, 205, 140, f"{BOX} prenos repozitorijuma")
    _text(page, 205, 157, f"{BOX} elektronski medij   {BOX} drugo: ______________")
    data = doc.tobytes()
    boxes = _boxes(data)
    f = _by_label(_result(doc, catalog, analysis_schema))

    objection = f["Prigovor"]
    assert objection.type == "radio"
    assert [o.label for o in objection.options] == ["nije izjavljen", "odluka od"]
    assert all(_center_in(o, boxes) for o in objection.options)
    assert f["Prigovor – odluka od"].type == "date"

    delivery = f["Nacin predaje"]
    assert [o.label for o in delivery.options] == ["prenos repozitorijuma", "elektronski medij", "drugo"]
    other = f["Nacin predaje – drugo"]
    assert other.type == "text" and other.placement.rect[0] > 300


@needs_box_font
def test_stacked_options_under_a_numbered_question(catalog, analysis_schema):
    """„4.4. Primopredaja je:“ pa opcije jedna ispod druge; sledeće pitanje („4.5. …:“) počinje novi izbor."""
    doc, page = _doc()
    _text(page, 60, 100, "4.4. Primopredaja je:")
    _text(page, 75, 116, f"{BOX} izvrsena u celosti;")
    _text(page, 75, 132, f"{BOX} nije izvrsena, nedostaci se otklanjaju do _________; vise u tacki 4.3")
    _text(page, 60, 160, "4.5. Podaci za obracun:")
    _text(page, 75, 176, f"{BOX} dostavljeni od svih   {BOX} nisu dostavljeni od: ______________")
    _text(page, 60, 210, "4.6. Primedbe:")
    page.draw_line((140, 212), (500, 212), color=(0, 0, 0), width=0.5)
    f = _by_label(_result(doc, catalog, analysis_schema))

    handover = f["Primopredaja je"]
    assert handover.type == "radio"
    assert [o.label for o in handover.options] == ["izvrsena u celosti", "nije izvrsena"]
    assert f["Primopredaja je – nedostaci se otklanjaju do"].type == "date"
    data = f["Podaci za obracun"]
    assert [o.label for o in data.options] == ["dostavljeni od svih", "nisu dostavljeni od"]
    assert f["Podaci za obracun – nisu dostavljeni od"].type == "text"  # „od:“ sa dvotačkom je „od koga“
    assert "Primedbe" in f, "višestruka numeracija „4.6.“ se skida sa oznake"


def test_symbol_font_boxes_with_a_lead_on_the_same_line(catalog, analysis_schema):
    """Kvadratić iz fonta sa simbolima (ZapfDingbats „o“, kao Wingdings „q“ iz Word-a)."""
    doc, page = _doc()
    page.insert_text((60, 100), "Nacin dostave:", fontsize=11)
    for x, word in ((150, "Posta"), (230, "Licno"), (310, "Elektronski")):
        page.insert_text((x, 100), "o", fontsize=11, fontname="zadb")
        page.insert_text((x + 12, 100), word, fontsize=11)
    f = _by_label(_result(doc, catalog, analysis_schema))
    delivery = f["Nacin dostave"]
    assert delivery.type == "radio"
    assert [o.label for o in delivery.options] == ["Posta", "Licno", "Elektronski"]
    assert all(o.rect[2] <= 160 or o.rect[0] >= 225 for o in delivery.options[:2])


def test_drawn_squares_single_checkbox_and_yes_no_columns(catalog, analysis_schema):
    """Mali nacrtan kvadrat sa tekstom je potvrdno polje; kvadrati u kolonama „Da | Ne“ tabele su izbor sa
    oznakama iz zaglavlja. Kvadrati jedan do drugog ostaju niz kvadratića (JMBG)."""
    doc, page = _doc()
    page.draw_rect((60, 92, 68, 100), color=(0, 0, 0), width=0.5)
    page.insert_text((74, 100), "Saglasan sam sa uslovima", fontsize=11)
    _grid(page, [60, 300, 360, 420], [120, 140, 160])
    _text(page, 65, 135, "Pitanje", bold=True)
    _text(page, 305, 135, "Da", bold=True)
    _text(page, 365, 135, "Ne", bold=True)
    _text(page, 65, 155, "Da li ste pusac?")
    page.draw_rect((326, 146, 334, 154), color=(0, 0, 0), width=0.5)
    page.draw_rect((386, 146, 394, 154), color=(0, 0, 0), width=0.5)
    page.insert_text((60, 200), "JMBG:", fontsize=11)
    for i in range(13):
        page.draw_rect((100 + i * 12, 190, 112 + i * 12, 202), color=(0, 0, 0), width=0.5)
    f = _by_label(_result(doc, catalog, analysis_schema))

    consent = f["Saglasan sam sa uslovima"]
    assert consent.type == "boolean" and consent.placement.rect == [60, 92, 68, 100]
    smoker = f["Da li ste pusac?"]
    assert smoker.type == "radio" and [o.label for o in smoker.options] == ["Da", "Ne"]
    assert smoker.options[0].rect == [326, 146, 334, 154]
    assert f["JMBG"].profile_key == "personal.jmbg"


@needs_box_font
def test_chosen_glyph_box_gets_an_x_not_a_circle(client):
    """Popunjavanje: izabrana opcija „□ ne“ dobija „X“ u kvadratiću; znak kvadratića nije reč koja se zaokružuje."""
    doc, page = _doc()
    _text(page, 60, 100, "Prigovor:")
    _text(page, 120, 100, f"{BOX} izjavljen   {BOX} nije izjavljen")
    pdf = doc.tobytes()
    doc.close()
    mapping = client.post("/analyze", files={"file": ("zapisnik.pdf", pdf, "application/pdf")}).json()
    field = next(f for f in mapping["fields"] if f["label"] == "Prigovor")
    chosen = next(o for o in field["options"] if o["label"] == "nije izjavljen")
    request = {
        "v": 1,
        "document_name": "Zapisnik (SIMULACIJA)",
        "mapping": mapping,
        "values": [{"field_id": field["id"], "value": chosen["value"], "text": chosen["label"]}],
    }
    r = client.post(
        "/fill",
        files={"file": ("obrazac.pdf", pdf, "application/pdf")},
        data={"request": json.dumps(request, ensure_ascii=False)},
    )
    assert r.status_code == 200, r.text
    filled = pymupdf.open(stream=r.content, filetype="pdf")[0]
    before = len(pymupdf.open(stream=pdf, filetype="pdf")[0].get_drawings())
    assert len(filled.get_drawings()) == before, "bez kruga oko kvadratića"
    x_words = [w for w in filled.get_text("words") if w[4] == "X"]
    assert len(x_words) == 1
    x = pymupdf.Rect(x_words[0][:4])
    box = pymupdf.Rect(chosen["rect"])
    assert pymupdf.Point((x.x0 + x.x1) / 2, (x.y0 + x.y1) / 2) in pymupdf.Rect(box.x0 - 1, box.y0 - 1, box.x1 + 1, box.y1 + 1)
    # „X“ je u drugom kvadratiću, ne u prvom
    first = next(o for o in field["options"] if o["label"] == "izjavljen")
    assert not pymupdf.Rect(first["rect"]).intersects(x)


def test_uppercase_title_does_not_take_the_first_numbered_section(catalog, analysis_schema):
    doc, page = _doc()
    _text(page, 260, 60, "ZAPISNIK", bold=True)
    _text(page, 60, 76, "1. Podaci o primopredaji", bold=True)
    _text(page, 60, 100, "Naziv resenja:")
    page.draw_line((150, 102), (450, 102), color=(0, 0, 0), width=0.5)
    assert _result(doc, catalog, analysis_schema).document_name == "Zapisnik"
