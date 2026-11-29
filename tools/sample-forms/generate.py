"""Pravi tri izmišljena AcroForm obrasca u samples/ (TAPNI_SPEC.md 9: samo izmišljeni podaci, oznaka SIMULACIJA).

    python tools/sample-forms/generate.py [--font putanja/do/NotoSans-Regular.ttf]

Potreban je PyMuPDF (`pip install pymupdf`, ili okruženje analizatora: analyzer/.venv/bin/python). Font mora da
ima srpsku latinicu (č, ć, đ, š, ž) i ćirilicu; podrazumevano se traži Noto Sans ili DejaVu Sans na sistemu.
Polja imaju stabilne nazive (`/T`) jer ih koriste mapiranja u samples/*.mapping.json i testovi analizatora.
"""

from __future__ import annotations

import argparse
from pathlib import Path

import pymupdf

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "samples"
INSTITUTION = "Fakultet primenjenih nauka – simulacija"
FONT_CANDIDATES = [
    "/usr/share/fonts/truetype/noto/NotoSans-Regular.ttf",
    "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
    "/Library/Fonts/Arial Unicode.ttf",
    "C:/Windows/Fonts/arial.ttf",
]

# (naziv polja, opis /TU, vrsta, opcije)
MASTER = [
    ("ime", "Ime", "text", None),
    ("prezime", "Prezime", "text", None),
    ("ime_oca", "Ime oca", "text", None),
    ("jmbg", "JMBG", "text", None),
    ("datum_rodjenja", "Datum rođenja", "text", None),
    ("mesto_rodjenja", "Mesto rođenja", "text", None),
    ("ulica", "Ulica i broj", "text", None),
    ("mesto", "Mesto stanovanja", "text", None),
    ("email", "E-mail adresa", "text", None),
    ("telefon", "Broj mobilnog telefona", "text", None),
    ("zavrsen_fakultet", "Završen fakultet", "text", None),
    ("prosek", "Prosečna ocena", "text", None),
    ("studijski_program", "Studijski program", "combo", ["Softversko inženjerstvo", "Nauka o podacima", "Informaciona bezbednost"]),
    ("finansiranje", "Način finansiranja", "radio", ["budzet", "samofinansiranje"]),
    ("potpis", "Potpis kandidata", "text", None),
    ("broj_predmeta", "Popunjava služba: broj predmeta", "text", None),
]
IZJAVA = [
    ("ime_i_prezime", "Име и презиме", "text", None),
    ("jmbg", "ЈМБГ", "text", None),
    ("broj_indeksa", "Број индекса", "text", None),
    ("saglasnost", "Сагласан/на сам са условима студирања", "check", None),
    ("datum", "Датум", "text", None),
    ("potpis", "Потпис студента", "text", None),
]
POTVRDA = [
    ("ime", "Ime", "text", None),
    ("prezime", "Prezime", "text", None),
    ("broj_indeksa", "Broj indeksa", "text", None),
    ("godina_studija", "Godina studija", "combo", ["1", "2", "3", "4", "5"]),
    ("svrha", "Svrha zahteva", "multiline", None),
    ("datum_podnosenja", "Datum podnošenja", "text", None),
    ("broj_predmeta", "Broj predmeta (popunjava služba)", "text", None),
    ("potpis", "Potpis podnosioca", "text", None),
]

FORMS = [
    ("prijava-za-upis-na-master.pdf", "Prijava za upis na master akademske studije", MASTER),
    ("izjava-uz-upis.pdf", "Изјава уз упис", IZJAVA),
    ("zahtev-za-potvrdu-o-studiranju.pdf", "Zahtev za potvrdu o studiranju", POTVRDA),
]


def _font(path: str | None) -> str:
    for candidate in [path, *FONT_CANDIDATES]:
        if candidate and Path(candidate).exists():
            return candidate
    raise SystemExit("Nije pronađen font sa ćirilicom; prosledi --font putanja/do/NotoSans-Regular.ttf")


def build(title: str, fields, font_path: str) -> bytes:
    doc = pymupdf.open()
    page = doc.new_page(width=595, height=842)
    page.insert_font(fontname="noto", fontfile=font_path)
    page.insert_text((50, 50), INSTITUTION, fontname="noto", fontsize=10)
    page.insert_text((430, 50), "SIMULACIJA", fontname="noto", fontsize=12, color=(0.8, 0, 0))
    page.insert_text((50, 90), title, fontname="noto", fontsize=16)
    y = 130
    for name, label, kind, options in fields:
        page.insert_text((50, y + 12), label, fontname="noto", fontsize=10)
        w = pymupdf.Widget()
        w.field_name = name
        w.field_label = label
        if kind in ("text", "multiline"):
            w.field_type = pymupdf.PDF_WIDGET_TYPE_TEXT
            height = 50 if kind == "multiline" else 16
            w.rect = pymupdf.Rect(250, y, 540, y + height)
            if kind == "multiline":
                w.field_flags = 1 << 12
            page.add_widget(w)
            y += height + 12
        elif kind == "combo":
            w.field_type = pymupdf.PDF_WIDGET_TYPE_COMBOBOX
            w.rect = pymupdf.Rect(250, y, 540, y + 16)
            w.choice_values = options
            page.add_widget(w)
            y += 28
        elif kind == "check":
            w.field_type = pymupdf.PDF_WIDGET_TYPE_CHECKBOX
            w.rect = pymupdf.Rect(250, y, 264, y + 14)
            page.add_widget(w)
            y += 28
        elif kind == "radio":
            for i, value in enumerate(options):
                r = pymupdf.Widget()
                r.field_name = name
                r.field_label = label
                r.field_type = pymupdf.PDF_WIDGET_TYPE_RADIOBUTTON
                r.rect = pymupdf.Rect(250 + i * 140, y, 264 + i * 140, y + 14)
                page.add_widget(r)
                _rename_on_state(doc, page, name, i, value)
                page.insert_text((270 + i * 140, y + 11), value, fontname="noto", fontsize=9)
            y += 28
    page.insert_text((50, 800), "Obrazac je izmišljen i služi samo za demo (SIMULACIJA).", fontname="noto", fontsize=8)
    doc.set_metadata({"title": title})
    data = doc.tobytes(garbage=3, deflate=True)
    doc.close()
    return data


def _rename_on_state(doc, page, name: str, index: int, value: str) -> None:
    """PyMuPDF ne zadaje ime „uključenog“ stanja radio dugmeta; ovde se stanje preimenuje u vrednost opcije."""
    widgets = [w for w in page.widgets() if w.field_name == name]
    xref = widgets[index].xref
    for key in ("AP/N", "AP/D"):
        kind, val = doc.xref_get_key(xref, key)
        if kind == "dict":
            doc.xref_set_key(xref, key, val.replace("/None", f"/{value}").replace("/Yes", f"/{value}"))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--font")
    args = parser.parse_args()
    font_path = _font(args.font)
    OUT.mkdir(exist_ok=True)
    for filename, title, fields in FORMS:
        (OUT / filename).write_bytes(build(title, fields, font_path))
        print(f"samples/{filename}: {len(fields)} polja")


if __name__ == "__main__":
    main()
