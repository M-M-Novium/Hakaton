"""Provera analizatora nad jednim PDF-om, bez pokretanja servisa.

    python -m app.cli putanja/obrazac.pdf                      # JSON na izlaz (isto što dobija backend)
    python -m app.cli obrazac.pdf --out rezultat.json --preview pregled.pdf
    python -m app.cli obrazac.pdf --filled popunjen.pdf         # popunjavanje izmišljenim vrednostima

`--preview` pravi kopiju PDF-a sa iscrtanim mestima upisa: zeleno = iz profila, plavo = ručni unos,
sivo = ne traži se, ljubičasto = popunjava server (današnji datum), narandžasto = mesto opcije, tanke crte =
delovi (dan/mesec/godina, kvadratići). Uz svako mesto je `id` polja iz JSON-a.
`--filled` popunjava obrazac kao `POST /fill`, izmišljenim vrednostima (SIMULACIJA), da se vidi gde i kako
tekst staje: današnji datum, primer iz kataloga ili oznaka polja, prva opcija izbora, „da“ za potvrdna polja.
Rezultat se proverava prema contracts/schemas/analysis-result.schema.json i katalogu; greške idu na stderr.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

import jsonschema
import pymupdf

from .analysis import analyze
from .catalog import load_catalog
from .config import Settings
from .fill import FillRequest, fill_document
from .fonts import find_font
from .models import catalog_errors
from .pdf_input import InputError, check_pdf_bytes, open_pdf

SCHEMA = Path(__file__).resolve().parents[2] / "contracts" / "schemas" / "analysis-result.schema.json"
COLORS = {"profile": (0.1, 0.6, 0.2), "manual": (0.1, 0.3, 0.9), "ignored": (0.55, 0.55, 0.55), "auto": (0.6, 0.1, 0.7)}
OPTION_COLOR = (0.95, 0.5, 0.0)


def preview(data: bytes, result: dict, out: Path) -> None:
    doc = pymupdf.open(stream=data, filetype="pdf")
    for f in result["fields"]:
        placement = f["placement"]
        color = COLORS[f["source"]]
        if "pdf_field_name" in placement:
            rects = [(w.parent.number, w.rect) for page in doc for w in page.widgets() if w.field_name == placement["pdf_field_name"]]
        elif "rect" in placement:
            rects = [(placement["page"], pymupdf.Rect(placement["rect"]))]
        else:
            continue
        for page_no, rect in rects:
            page = doc[page_no]
            page.draw_rect(rect, color=color, width=1)
            page.insert_text((rect.x0 + 1, rect.y0 - 1), f["id"], fontsize=6, color=color)
            for seg in placement.get("segments") or []:
                page.draw_rect(pymupdf.Rect(seg), color=color, width=0.3)
            for o in f.get("options") or []:
                if o.get("rect"):
                    page.draw_rect(pymupdf.Rect(o["rect"]), color=OPTION_COLOR, width=0.8)
    doc.save(out)
    doc.close()

def demo_values(result: dict) -> list[dict]:
    """Izmišljene vrednosti za --filled (SIMULACIJA): bez ličnih podataka, samo oznaka polja i primeri oblika."""
    from datetime import date

    today = date.today()
    out = []
    for f in result["fields"]:
        if f["source"] == "ignored":
            continue
        placement = f["placement"]
        segments = placement.get("segments") or [] if isinstance(placement, dict) else []
        if f["type"] == "date":
            d = today if f["source"] == "auto" else date(2000, 1, 1)
            value, text = d.isoformat(), d.strftime("%d.%m.%Y.")
        elif f.get("options"):
            o = f["options"][0]
            value, text = (True if f["type"] == "boolean" else o["value"]), o["label"]
        elif f["type"] == "boolean":
            value, text = True, "Da"
        elif segments:
            value = text = ("1234567890" * 7)[: len(segments)]
        else:
            value = text = f["label"][:60] + " (SIMULACIJA)"
        out.append({"field_id": f["id"], "value": value, "text": text})
    return out


def filled(data: bytes, result: dict, out: Path, settings: Settings) -> None:
    request = FillRequest.model_validate({"v": 1, "document_name": result["document_name"], "mapping": result, "values": demo_values(result)})
    pdf = open_pdf(data)
    try:
        out.write_bytes(fill_document(pdf, request, find_font(settings.fill_font)))
    finally:
        pdf.close()


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(prog="python -m app.cli", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("pdf", type=Path)
    parser.add_argument("--out", type=Path, help="upiši JSON u fajl umesto na izlaz")
    parser.add_argument("--preview", type=Path, help="napravi PDF sa iscrtanim mestima upisa")
    parser.add_argument("--filled", type=Path, help="napravi PDF popunjen izmišljenim vrednostima (kao POST /fill)")
    args = parser.parse_args(argv)

    settings = Settings.from_env()
    catalog = load_catalog(settings.catalog_dir)
    data = args.pdf.read_bytes()
    try:
        check_pdf_bytes(data, settings.max_upload_bytes)
        pdf = open_pdf(data)
        try:
            result = analyze(pdf, catalog, args.pdf.name)
        finally:
            pdf.close()
    except InputError as ex:
        print(json.dumps({"status": ex.status, "code": ex.code, "title": ex.title, "detail": ex.detail}, ensure_ascii=False), file=sys.stderr)
        return 2

    body = result.model_dump(mode="json", exclude_unset=True)
    text = json.dumps(body, ensure_ascii=False, indent=2)
    if args.out:
        args.out.write_text(text + "\n", encoding="utf-8")
    else:
        print(text)

    problems = [e.message for e in jsonschema.Draft202012Validator(json.loads(SCHEMA.read_text(encoding="utf-8"))).iter_errors(body)]
    problems += catalog_errors(result, catalog)
    counts = {s: sum(1 for f in result.fields if f.source == s) for s in ("profile", "manual", "ignored", "auto")}
    print(
        f"{args.pdf.name}: {len(result.fields)} polja (iz profila {counts['profile']}, ručno {counts['manual']}, "
        f"ne traži se {counts['ignored']}, današnji datum {counts['auto']}); {result.analyzer_version}; "
        + ("ugovor i katalog: OK" if not problems else f"GREŠKE: {problems}"),
        file=sys.stderr,
    )
    if args.preview:
        preview(data, body, args.preview)
        print(f"pregled: {args.preview}", file=sys.stderr)
    if args.filled:
        filled(data, body, args.filled, settings)
        print(f"popunjen: {args.filled} (font: {find_font(settings.fill_font).name})", file=sys.stderr)
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
