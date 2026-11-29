"""Popunjavanje dokumenta (`POST /fill`, mvp-flow-a 2.1 i 2.5, contracts/analyzer-api.md).

Obrasci se prave u testu, a vrednosti su izmišljene (SIMULACIJA). Mapiranje običnog PDF-a je napisano ručno, da
test proverava popunjavanje nezavisno od analize; poslednji testovi proveravaju i ceo put analiza → popunjavanje.
"""

from __future__ import annotations

import io
import json
import logging

import jsonschema
import pymupdf
import pypdf
import pytest
from referencing import Registry, Resource

from app.fonts import find_font
from conftest import CONTRACTS_DIR, DOCS_DIR, make_form_pdf, make_widget_pdf

pytestmark = pytest.mark.filterwarnings("ignore::DeprecationWarning")

NAME_LAT = "Đorđe Šćepanović"
NAME_CYR = "Ђорђе Шћепановић"
JMBG = "0101990710006"  # izmišljen

# --- običan PDF nacrtan u testu --------------------------------------------------------------------------------

NAME_RECT = [150, 106, 450, 120]
NOTE_RECT = [72, 150, 520, 220]
DATE_SEGS = [[150, 250, 170, 262], [175, 250, 195, 262], [200, 250, 240, 262]]
JMBG_SEGS = [[150 + i * 14, 280, 164 + i * 14, 294] for i in range(13)]
CHECK_RECT = [72, 320, 82, 330]
DA_RECT = [298, 350, 316, 364]
NE_RECT = [338, 350, 356, 364]
MALE_BOX = [72, 400, 82, 410]
FEMALE_BOX = [150, 400, 160, 410]


def plain_pdf() -> bytes:
    doc = pymupdf.open()
    page = doc.new_page(width=595, height=842)
    page.insert_text((72, 60), "Zahtev - SIMULACIJA", fontsize=12)
    page.insert_text((72, 118), "Ime i prezime:", fontsize=11)
    page.draw_line((150, 120), (450, 120), width=0.5)
    page.insert_text((72, 145), "Obrazlozenje:", fontsize=11)
    page.draw_rect(NOTE_RECT, width=0.5)
    page.insert_text((72, 260), "U Nisu, dana", fontsize=11)
    for seg in DATE_SEGS:
        page.draw_line((seg[0], seg[3]), (seg[2], seg[3]), width=0.5)
    page.insert_text((72, 290), "JMBG:", fontsize=11)
    for seg in JMBG_SEGS:
        page.draw_rect(seg, width=0.5)
    page.draw_rect(CHECK_RECT, width=0.5)
    page.insert_text((90, 329), "Saglasan sam", fontsize=11)
    page.insert_text((72, 361), "Da li ste ranije davali krv?", fontsize=11)
    page.insert_text((DA_RECT[0] + 2, 361), "DA", fontsize=11)
    page.insert_text((NE_RECT[0] + 2, 361), "NE", fontsize=11)
    page.draw_rect(MALE_BOX, width=0.5)
    page.insert_text((88, 409), "Muski", fontsize=11)
    page.draw_rect(FEMALE_BOX, width=0.5)
    page.insert_text((166, 409), "Zenski", fontsize=11)
    data = doc.tobytes()
    doc.close()
    return data


def _field(fid, label, ftype, placement, source="manual", options=None, **extra):
    f = {
        "id": fid,
        "label": label,
        "type": ftype,
        "source": source,
        "profile_key": None,
        "required": None,
        "placement": placement,
        **extra,
    }
    if source == "manual":
        f["field_slug"] = fid
    if options is not None:
        f["options"] = options
    return f


def plain_mapping() -> dict:
    return {
        "document_type": "request",
        "document_name": "Zahtev (SIMULACIJA)",
        "analyzer_version": "rules-4",
        "fields": [
            _field("ime", "Ime i prezime", "text", {"page": 0, "rect": NAME_RECT}),
            _field("obrazlozenje", "Obrazloženje", "textarea", {"page": 0, "rect": NOTE_RECT}),
            _field(
                "datum",
                "Datum",
                "date",
                {"page": 0, "rect": [150, 250, 240, 262], "segments": DATE_SEGS},
                source="auto",
                auto_value="current_date",
            ),
            _field("jmbg", "JMBG", "text", {"page": 0, "rect": [150, 280, 332, 294], "segments": JMBG_SEGS}),
            _field("saglasnost", "Saglasan sam", "boolean", {"page": 0, "rect": CHECK_RECT}),
            _field(
                "davao",
                "Da li ste ranije davali krv?",
                "boolean",
                {"page": 0, "rect": [298, 350, 356, 364]},
                options=[{"value": "da", "label": "DA", "rect": DA_RECT}, {"value": "ne", "label": "NE", "rect": NE_RECT}],
            ),
            _field(
                "pol",
                "Pol",
                "select",
                {"page": 0, "rect": [72, 400, 200, 410]},
                options=[
                    {"value": "male", "label": "Muški", "rect": MALE_BOX},
                    {"value": "female", "label": "Ženski", "rect": FEMALE_BOX},
                ],
            ),
            _field("potpis", "Potpis", "text", {"page": 0, "rect": [300, 700, 500, 714]}, source="ignored"),
        ],
    }


def fill(client, pdf: bytes, mapping: dict, values: list[dict], name="Zahtev (SIMULACIJA)"):
    request = {"v": 1, "document_name": name, "mapping": mapping, "values": values}
    return client.post(
        "/fill",
        files={"file": ("obrazac.pdf", pdf, "application/pdf")},
        data={"request": json.dumps(request, ensure_ascii=False)},
    )


def v(field_id, value, text=None):
    return {"field_id": field_id, "value": value, "text": text if text is not None else str(value)}


def opened(response) -> pymupdf.Document:
    assert response.status_code == 200, response.text
    assert response.headers["content-type"] == "application/pdf"
    assert response.content.startswith(b"%PDF-")
    return pymupdf.open(stream=response.content, filetype="pdf")


def words_in(page, rect) -> str:
    """Tekst čiji je ceo okvir unutar pravougaonika (uz pola tačke tolerancije)."""
    r = pymupdf.Rect(rect) + (-0.5, -0.5, 0.5, 0.5)
    return " ".join(w[4] for w in page.get_text("words") if pymupdf.Rect(w[:4]) in r)


def new_drawings(before: bytes, after: pymupdf.Document) -> list[dict]:
    old = {(round(d["rect"].x0), round(d["rect"].y0), round(d["rect"].x1), round(d["rect"].y1)) for d in pymupdf.open(stream=before)[0].get_drawings()}
    return [d for d in after[0].get_drawings() if (round(d["rect"].x0), round(d["rect"].y0), round(d["rect"].x1), round(d["rect"].y1)) not in old]


# --- običan PDF ---------------------------------------------------------------------------------------------------


@pytest.mark.parametrize("name", [NAME_LAT, NAME_CYR])
def test_text_is_written_inside_its_rect_in_latin_and_cyrillic(client, name):
    doc = opened(fill(client, plain_pdf(), plain_mapping(), [v("ime", name)]))
    page = doc[0]
    assert words_in(page, NAME_RECT) == name
    assert name in page.get_text()


def test_font_is_embedded_and_is_the_fill_font(client):
    doc = opened(fill(client, plain_pdf(), plain_mapping(), [v("ime", NAME_CYR)]))
    fonts = [f for f in doc[0].get_fonts() if f[1] in ("ttf", "otf", "cff")]
    assert fonts, "font upisanog teksta je ugrađen u dokument"
    # ugrađen je podskup (samo upotrebljena slova), ime počinje oznakom podskupa „ABCDEF+“
    assert any(find_font().name.split()[0] in f[3] for f in fonts)


def test_no_frame_or_background_is_drawn_for_text(client):
    """Upisuje se samo tekst: nijedan nov pravougaonik, linija ni pozadina na stranici."""
    pdf = plain_pdf()
    doc = opened(fill(client, pdf, plain_mapping(), [v("ime", NAME_LAT), v("obrazlozenje", "Tekst - SIMULACIJA"), v("jmbg", JMBG)]))
    assert new_drawings(pdf, doc) == []


def test_long_text_shrinks_to_fit_the_line(client):
    text = "Bulevar oslobođenja broj 123, ulaz B, stan 45, 18000 Niš, Republika Srbija - SIMULACIJA"
    doc = opened(fill(client, plain_pdf(), plain_mapping(), [v("ime", text)]))
    assert words_in(doc[0], NAME_RECT) == text


def test_textarea_wraps_into_several_lines_inside_the_box(client):
    text = " ".join(["Obrazloženje zahteva sa dosta reči koje ne mogu da stanu u jedan red."] * 6)
    doc = opened(fill(client, plain_pdf(), plain_mapping(), [v("obrazlozenje", text)]))
    words = [w for w in doc[0].get_text("words") if pymupdf.Rect(w[:4]).intersects(pymupdf.Rect(NOTE_RECT))]
    assert " ".join(w[4] for w in words) == text
    assert all(pymupdf.Rect(w[:4]) in pymupdf.Rect(NOTE_RECT) + (-0.5, -0.5, 0.5, 0.5) for w in words)
    assert len({round(w[3]) for w in words}) > 1, "tekst je u više redova"


def test_date_is_split_into_day_month_year_segments(client):
    doc = opened(fill(client, plain_pdf(), plain_mapping(), [v("datum", "2026-11-29", "29.11.2026.")]))
    page = doc[0]
    assert [words_in(page, s) for s in DATE_SEGS] == ["29", "11", "2026"]


def test_comb_gets_one_character_per_box(client):
    doc = opened(fill(client, plain_pdf(), plain_mapping(), [v("jmbg", JMBG)]))
    page = doc[0]
    assert [words_in(page, s) for s in JMBG_SEGS] == list(JMBG)


def test_comb_with_more_characters_than_boxes_gets_the_whole_text(client):
    doc = opened(fill(client, plain_pdf(), plain_mapping(), [v("jmbg", "01019907100061234")]))
    assert "01019907100061234" in doc[0].get_text()


@pytest.mark.parametrize(("value", "marked"), [(True, True), (False, False)])
def test_checkbox_gets_x_only_for_yes(client, value, marked):
    doc = opened(fill(client, plain_pdf(), plain_mapping(), [v("saglasnost", value, "Da" if value else "Ne")]))
    assert (words_in(doc[0], CHECK_RECT) == "X") is marked


def test_empty_box_option_gets_x_in_the_chosen_box_only(client):
    doc = opened(fill(client, plain_pdf(), plain_mapping(), [v("pol", "female", "Ženski")]))
    page = doc[0]
    assert words_in(page, FEMALE_BOX) == "X"
    assert words_in(page, MALE_BOX) == ""


@pytest.mark.parametrize(("value", "chosen", "other"), [(False, NE_RECT, DA_RECT), (True, DA_RECT, NE_RECT)])
def test_printed_word_option_is_circled(client, value, chosen, other):
    pdf = plain_pdf()
    doc = opened(fill(client, pdf, plain_mapping(), [v("davao", value, "Da" if value else "Ne")]))
    added = new_drawings(pdf, doc)
    assert len(added) == 1
    oval = added[0]
    assert any(item[0] == "c" for item in oval["items"]), "oznaka je krug (krive), ne pravougaonik"
    assert oval["rect"].intersects(pymupdf.Rect(chosen)) and not oval["rect"].intersects(pymupdf.Rect(other))
    assert "X" not in doc[0].get_text()


def test_only_the_chosen_code_is_circled_in_a_dense_list(client):
    """Lista „Мушки .... 1 / Женски .... 2“ sa redovima od 12 pt: mesto šifre (sa marginom) dodiruje susedni red."""
    doc = pymupdf.open()
    page = doc.new_page(width=595, height=842)
    page.insert_text((72, 100), "Muski ..........", fontsize=11)
    page.insert_text((200, 100), "1", fontsize=11)
    page.insert_text((72, 112), "Zenski ..........", fontsize=11)
    page.insert_text((200, 112), "2", fontsize=11)
    one, two = page.search_for("1")[0], page.search_for("2")[0]
    pdf = doc.tobytes()
    pad = lambda r: [r.x0 - 2, r.y0 - 2, r.x1 + 2, r.y1 + 2]  # noqa: E731 (kao analizator: _pad(rect, 2))
    mapping = plain_mapping()
    mapping["fields"] = [
        _field(
            "pol",
            "Pol",
            "select",
            {"page": 0, "rect": [72, 88, 215, 116]},
            options=[{"value": "1", "label": "Muški", "rect": pad(one)}, {"value": "2", "label": "Ženski", "rect": pad(two)}],
        )
    ]
    added = new_drawings(pdf, opened(fill(client, pdf, mapping, [v("pol", "1", "Muški")])))
    assert len(added) == 1
    assert added[0]["rect"].contains(one) and not added[0]["rect"].contains(two)


def test_ignored_field_stays_empty_and_auto_date_is_written(client):
    values = [v("potpis", "Potpis - SIMULACIJA"), v("datum", "2026-11-29", "29.11.2026.")]
    doc = opened(fill(client, plain_pdf(), plain_mapping(), values))
    text = doc[0].get_text()
    assert "Potpis - SIMULACIJA" not in text and "2026" in text


def test_rect_outside_page_is_field_missing_in_template(client):
    mapping = plain_mapping()
    mapping["fields"][0]["placement"]["rect"] = [500, 830, 700, 860]
    r = fill(client, plain_pdf(), mapping, [v("ime", NAME_LAT)])
    assert r.status_code == 422
    body = r.json()
    assert body["code"] == "field_missing_in_template" and body["field_id"] == "ime"
    assert NAME_LAT not in r.text


def test_page_that_does_not_exist_is_field_missing_in_template(client):
    mapping = plain_mapping()
    mapping["fields"][0]["placement"]["page"] = 3
    r = fill(client, plain_pdf(), mapping, [v("ime", NAME_LAT)])
    assert r.status_code == 422 and r.json()["field_id"] == "ime"


# --- AcroForm -----------------------------------------------------------------------------------------------------

ACRO = [
    ("ime", "Ime", "text", None, None),
    ("svrha", "Svrha zahteva", "multiline", None, None),
    ("saglasnost", "Saglasan sam", "check", None, None),
    ("finansiranje", "Način finansiranja", "radio", ["budzet", "samofinansiranje"], None),
    ("program", "Studijski program", "combo", ["Softversko inženjerstvo", "Nauka o podacima"], None),
]


def acro_mapping() -> dict:
    return {
        "document_type": "request",
        "document_name": "Prijava (SIMULACIJA)",
        "analyzer_version": "rules-4",
        "fields": [
            _field("f1", "Ime", "text", {"pdf_field_name": "ime"}),
            _field("f2", "Svrha zahteva", "textarea", {"pdf_field_name": "svrha"}),
            _field("f3", "Saglasan sam", "boolean", {"pdf_field_name": "saglasnost"}),
            _field(
                "f4",
                "Način finansiranja",
                "radio",
                {"pdf_field_name": "finansiranje"},
                options=[{"value": "budzet", "label": "Budžet"}, {"value": "samofinansiranje", "label": "Samofinansiranje"}],
            ),
            _field(
                "f5",
                "Studijski program",
                "select",
                {"pdf_field_name": "program"},
                options=[{"value": "Softversko inženjerstvo", "label": "Softversko inženjerstvo"}],
            ),
        ],
    }


def _widget_rects(pdf: bytes) -> dict[str, list[pymupdf.Rect]]:
    out: dict[str, list[pymupdf.Rect]] = {}
    for w in pymupdf.open(stream=pdf)[0].widgets():
        out.setdefault(w.field_name, []).append(pymupdf.Rect(w.rect))
    return out


def test_acroform_values_are_written_and_form_is_flattened(client):
    pdf = make_widget_pdf(ACRO)
    rects = _widget_rects(pdf)
    values = [
        v("f1", NAME_CYR),
        v("f2", "Upis u narednu godinu - SIMULACIJA"),
        v("f3", True, "Da"),
        v("f4", "samofinansiranje", "Samofinansiranje"),
        v("f5", "Softversko inženjerstvo"),
    ]
    r = fill(client, pdf, acro_mapping(), values)
    doc = opened(r)
    page = doc[0]
    assert page.first_widget is None, "vidžeti su uklonjeni (poravnat dokument)"
    assert not pypdf.PdfReader(io.BytesIO(r.content)).get_fields()
    assert words_in(page, rects["ime"][0]) == NAME_CYR
    assert words_in(page, rects["svrha"][0]) == "Upis u narednu godinu - SIMULACIJA"
    assert words_in(page, rects["saglasnost"][0]) == "X"
    budzet, samo = rects["finansiranje"]
    assert words_in(page, samo) == "X" and words_in(page, budzet) == ""
    assert words_in(page, rects["program"][0]) == "Softversko inženjerstvo"


def test_acroform_without_values_is_still_flattened_and_frames_disappear(client):
    pdf = make_widget_pdf(ACRO)
    doc = opened(fill(client, pdf, acro_mapping(), []))
    page = doc[0]
    assert page.first_widget is None
    assert page.get_drawings() == [], "okviri i pozadina polja nestaju sa vidžetima"


def test_unknown_acroform_field_is_field_missing_in_template(client):
    mapping = acro_mapping()
    mapping["fields"][0]["placement"]["pdf_field_name"] = "nema_ga"
    r = fill(client, make_widget_pdf(ACRO), mapping, [v("f1", NAME_LAT)])
    assert r.status_code == 422
    assert r.json()["code"] == "field_missing_in_template" and r.json()["field_id"] == "f1"


# --- neispravni zahtevi -----------------------------------------------------------------------------------------


def test_missing_parts_are_invalid_request(client):
    pdf = plain_pdf()
    r = client.post("/fill", files={"file": ("obrazac.pdf", pdf, "application/pdf")})
    assert r.status_code == 400 and r.json()["code"] == "invalid_request"
    req = json.dumps({"v": 1, "document_name": "x", "mapping": plain_mapping(), "values": []})
    r = client.post("/fill", data={"request": req})
    assert r.status_code == 400 and r.json()["code"] == "invalid_request"
    r = client.post("/fill", json={"v": 1})
    assert r.status_code == 400 and r.json()["code"] == "invalid_request"


@pytest.mark.parametrize(
    "broken",
    [
        lambda q: q.update(v=2),
        lambda q: q["values"].append(v("nepostojece", NAME_LAT)),
        lambda q: q["values"].append(v("ime", NAME_LAT)),  # isto polje dva puta
        lambda q: q["values"][0].update(text=""),
        lambda q: q["values"][0].update(extra=NAME_LAT),
        lambda q: q["mapping"]["fields"][0].update(source="nepoznat"),
    ],
)
def test_request_against_schema_is_invalid_request_without_values(client, broken):
    req = {"v": 1, "document_name": "Zahtev", "mapping": plain_mapping(), "values": [v("ime", NAME_LAT)]}
    broken(req)
    r = client.post(
        "/fill",
        files={"file": ("obrazac.pdf", plain_pdf(), "application/pdf")},
        data={"request": json.dumps(req)},
    )
    assert r.status_code == 400 and r.json()["code"] == "invalid_request"
    assert NAME_LAT not in r.text and "Šć" not in r.text


def test_request_that_is_not_json_is_invalid_request(client):
    r = client.post("/fill", files={"file": ("obrazac.pdf", plain_pdf(), "application/pdf")}, data={"request": "{nije json"})
    assert r.status_code == 400 and r.json()["code"] == "invalid_request"


def test_request_sent_as_json_file_part_is_accepted(client):
    req = json.dumps({"v": 1, "document_name": "Zahtev", "mapping": plain_mapping(), "values": [v("ime", NAME_LAT)]})
    r = client.post(
        "/fill",
        files={"file": ("obrazac.pdf", plain_pdf(), "application/pdf"), "request": ("request.json", req, "application/json")},
    )
    assert words_in(opened(r)[0], NAME_RECT) == NAME_LAT


@pytest.mark.parametrize("data", [b"ovo nije pdf", b"%PDF-1.7\n" + b"\x00" * 200])
def test_unreadable_template_is_unreadable_file(client, data):
    r = fill(client, data, plain_mapping(), [v("ime", NAME_LAT)])
    assert r.status_code == 422 and r.json()["code"] == "unreadable_file"


def test_missing_font_is_fill_failed(catalog, tmp_path):
    from fastapi.testclient import TestClient

    from app.config import Settings
    from app.main import create_app
    from conftest import CATALOG_DIR

    app = create_app(Settings(catalog_dir=CATALOG_DIR, fill_font=str(tmp_path / "nema.ttf")), catalog)
    with TestClient(app) as c:
        r = fill(c, plain_pdf(), plain_mapping(), [v("ime", NAME_LAT)])
    assert r.status_code == 500 and r.json()["code"] == "fill_failed"


# --- lični podaci se ne loguju -----------------------------------------------------------------------------------


def test_log_contains_no_values(client, caplog):
    caplog.set_level(logging.DEBUG)
    values = [v("ime", NAME_LAT), v("jmbg", JMBG), v("obrazlozenje", "Tajna napomena SIMULACIJA")]
    opened(fill(client, plain_pdf(), plain_mapping(), values))
    mapping = plain_mapping()
    mapping["fields"][0]["placement"]["rect"] = [500, 830, 700, 860]
    fill(client, plain_pdf(), mapping, values)
    bad = {"v": 1, "document_name": "Zahtev", "mapping": plain_mapping(), "values": values + [v("x", NAME_CYR)]}
    client.post("/fill", files={"file": ("o.pdf", plain_pdf(), "application/pdf")}, data={"request": json.dumps(bad)})
    log = caplog.text
    assert "Popunjen dokument 'Zahtev (SIMULACIJA)': 3 polja" in log
    assert "field_missing_in_template, polje ime" in log
    for secret in (NAME_LAT, NAME_CYR, JMBG, "Tajna napomena"):
        assert secret not in log


# --- ugovor -------------------------------------------------------------------------------------------------------


@pytest.fixture(scope="module")
def fill_validator():
    schemas = CONTRACTS_DIR / "schemas"
    analysis = json.loads((schemas / "analysis-result.schema.json").read_text(encoding="utf-8"))
    fill_schema = json.loads((schemas / "fill-request.schema.json").read_text(encoding="utf-8"))
    registry = Registry().with_resource(analysis["$id"], Resource.from_contents(analysis))
    return jsonschema.Draft202012Validator(fill_schema, registry=registry)


def test_contract_example_is_filled_end_to_end(client, fill_validator):
    """`contracts/examples/fill-request.json` prolazi šemu i model, a obrazac sa njegovim poljima se popunjava."""
    example = json.loads((CONTRACTS_DIR / "examples" / "fill-request.json").read_text(encoding="utf-8"))
    fill_validator.validate(example)
    names = [f["placement"]["pdf_field_name"] for f in example["mapping"]["fields"]]
    specs = []
    for f, name in zip(example["mapping"]["fields"], names):
        if f["type"] == "select":
            specs.append((name, f["label"], "combo", [o["value"] for o in f["options"]], None))
        else:
            specs.append((name, f["label"], "multiline" if f["type"] == "textarea" else "text", None, None))
    r = client.post(
        "/fill",
        files={"file": ("obrazac.pdf", make_widget_pdf(specs), "application/pdf")},
        data={"request": json.dumps(example, ensure_ascii=False)},
    )
    text = opened(r)[0].get_text()
    for expected in ("Đorđe", "Šćepanović", "15.05.2002.", "Softversko inženjerstvo", "29.11.2026."):
        assert expected in text


@pytest.mark.parametrize(
    "broken",
    [
        lambda q: q.update(v=2),
        lambda q: q.pop("values"),
        lambda q: q["values"][0].update(text=""),
        lambda q: q["values"][0].update(value=None),
        lambda q: q["values"][0].update(extra=1),
        lambda q: q.update(extra=1),
    ],
)
def test_schema_and_model_reject_the_same_requests(fill_validator, broken):
    from pydantic import ValidationError

    from app.fill import FillRequest

    example = json.loads((CONTRACTS_DIR / "examples" / "fill-request.json").read_text(encoding="utf-8"))
    broken(example)
    assert list(fill_validator.iter_errors(example))
    with pytest.raises(ValidationError):
        FillRequest.model_validate(example)


# --- analiza pa popunjavanje -------------------------------------------------------------------------------------


def _values_for(mapping: dict) -> list[dict]:
    out = []
    for f in mapping["fields"]:
        if f["source"] == "ignored":
            continue
        if f["type"] == "date":
            out.append(v(f["id"], "2026-11-29", "29.11.2026."))
        elif f.get("options"):
            o = f["options"][0]
            out.append(v(f["id"], True if f["type"] == "boolean" else o["value"], o["label"]))
        elif f["type"] == "boolean":
            out.append(v(f["id"], True, "Da"))
        else:
            out.append(v(f["id"], NAME_CYR))
    return out


def test_analyzed_plain_form_is_filled(client):
    pdf = make_form_pdf()
    mapping = client.post("/analyze", files={"file": ("zahtev.pdf", pdf, "application/pdf")}).json()
    doc = opened(fill(client, pdf, mapping, _values_for(mapping)))
    assert doc[0].get_text().count(NAME_CYR) == len(mapping["fields"])


DOCS = sorted(DOCS_DIR.glob("*.pdf")) if DOCS_DIR.is_dir() else []


@pytest.fixture(scope="module")
def docs_client(catalog):
    """Stvarni obrasci su veći od 1 MB probnog klijenta; ovde važi ograničenje servisa (10 MB)."""
    from fastapi.testclient import TestClient

    from app.config import Settings
    from app.main import create_app
    from conftest import CATALOG_DIR

    with TestClient(create_app(Settings(catalog_dir=CATALOG_DIR), catalog)) as c:
        yield c


@pytest.mark.skipif(not DOCS, reason="docs/ sa stvarnim obrascima nije u repou")
@pytest.mark.parametrize("path", DOCS, ids=lambda p: p.name)
def test_every_analyzed_example_is_filled(docs_client, path):
    client = docs_client
    pdf = path.read_bytes()
    r = client.post("/analyze", files={"file": (path.name, pdf, "application/pdf")})
    if r.status_code != 200:
        pytest.skip(f"obrazac se ne analizira ({r.status_code}: {r.json().get('detail')})")
    mapping = r.json()
    values = _values_for(mapping)
    doc = opened(fill(client, pdf, mapping, values, name=mapping["document_name"][:200]))
    assert doc.page_count == pymupdf.open(stream=pdf).page_count
    if values:
        assert "2026" in "".join(p.get_text() for p in doc) or NAME_CYR in "".join(p.get_text() for p in doc)


def test_cli_filled_makes_a_pdf(tmp_path):
    """`python -m app.cli obrazac.pdf --filled popunjen.pdf` popunjava obrazac izmišljenim vrednostima."""
    from app.cli import main

    src, out = tmp_path / "zahtev.pdf", tmp_path / "popunjen.pdf"
    src.write_bytes(make_form_pdf())
    assert main([str(src), "--out", str(tmp_path / "r.json"), "--filled", str(out)]) == 0
    text = pymupdf.open(out)[0].get_text()
    assert "(SIMULACIJA)" in text
