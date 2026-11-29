"""Polja interaktivnog PDF-a (AcroForm): naziv, opis, tip, opcije i mesto upisa.

Svako polje PDF-a se javlja tačno jednom, i kad ima više vidžeta (radio grupa, isto polje na dve stranice).
Oznaka je opis polja (`/TU`) ako postoji, inače tekst levo ili iznad polja na stranici, inače čitljiv oblik naziva.
"""

from __future__ import annotations

import pymupdf

from .fields import RawField, RawOption
from .layout import read_page
from .plain import PageReader
from .rules import Rules
from .text import humanize_name, tidy_label

FF_MULTILINE = 1 << 12
FF_MULTISELECT = 1 << 21


def has_acroform(doc: pymupdf.Document) -> bool:
    return any(page.first_widget is not None for page in doc)


def extract_acroform(doc: pymupdf.Document, rules: Rules) -> list[RawField]:
    by_name: dict[str, RawField] = {}
    order: list[str] = []
    for page in doc:
        widgets = list(page.widgets())
        if not widgets:
            continue
        reader = PageReader(read_page(page), rules)
        rects = [tuple(w.rect) for w in widgets]
        for w in widgets:
            name = w.field_name or ""
            if not name:
                continue
            rect = tuple(w.rect)
            wt = w.field_type
            if wt == pymupdf.PDF_WIDGET_TYPE_BUTTON:
                continue  # dugme nije polje za popunjavanje
            if name in by_name:
                f = by_name[name]
                if wt == pymupdf.PDF_WIDGET_TYPE_RADIOBUTTON:
                    _add_radio_option(f, w, rect)
                continue
            label = (w.field_label or "").strip()
            if not label:
                near = reader._left_label(rect, rects) or reader._above(rect)
                label = near.text if near is not None else humanize_name(name)
            f = RawField(
                label=tidy_label(label) or humanize_name(name),
                page=page.number,
                rect=rect,
                kind="acroform",
                pdf_field_name=name,
                name=name,
            )
            if wt == pymupdf.PDF_WIDGET_TYPE_TEXT:
                f.type_hint = "textarea" if (w.field_flags or 0) & FF_MULTILINE else "text"
            elif wt == pymupdf.PDF_WIDGET_TYPE_CHECKBOX:
                f.type_hint = "boolean"
            elif wt == pymupdf.PDF_WIDGET_TYPE_RADIOBUTTON:
                f.type_hint = "radio"
                _add_radio_option(f, w, rect)
            elif wt in (pymupdf.PDF_WIDGET_TYPE_COMBOBOX, pymupdf.PDF_WIDGET_TYPE_LISTBOX):
                multi = wt == pymupdf.PDF_WIDGET_TYPE_LISTBOX and (w.field_flags or 0) & FF_MULTISELECT
                f.type_hint = "multiselect" if multi else "select"
                f.options = _choice_options(w.choice_values or [])
            elif wt == pymupdf.PDF_WIDGET_TYPE_SIGNATURE:
                f.type_hint = "text"
                f.signature = True
            else:
                f.type_hint = "text"
            by_name[name] = f
            order.append(name)
    return [by_name[n] for n in order]


def _add_radio_option(f: RawField, w, rect) -> None:
    try:
        state = w.on_state()
    except Exception:
        state = None
    if state in (None, False, True, "", "Off"):
        return
    value = str(state)
    if all(o.value != value for o in f.options):
        f.options.append(RawOption(value, humanize_name(value)))


def _choice_options(values) -> list[RawOption]:
    out = []
    for v in values:
        if isinstance(v, (list, tuple)) and len(v) == 2:
            export, display = str(v[0]), str(v[1])
        else:
            export = display = str(v)
        if export.strip() and all(o.value != export for o in out):
            out.append(RawOption(export, display.strip() or export))
    return out
