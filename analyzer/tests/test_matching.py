"""Normalizacija i predlog ključa po pravilima (mvp-flow-a 4.2–4.3, spec field-extraction)."""

from __future__ import annotations

import numpy as np
import pytest

from app.analysis import build_fields
from app.config import Settings
from app.field_matching import SemanticFieldMatcher
from app.fields import RawField
from app.rules import KeyMatcher, Rules
from app.text import normalize, stem, tidy_label


@pytest.fixture(scope="module")
def matcher(catalog):
    return KeyMatcher(catalog, Rules.load())


@pytest.mark.parametrize(
    ("raw", "expected"),
    [
        ("ЈМБГ", "jmbg"),
        ("Datum rođenja:", "datum rodjenja"),
        ("Датум рођења", "datum rodjenja"),
        ("E-mail adresa", "e mail adresa"),
        ("  Ime   i  PREZIME ", "ime i prezime"),
        ("Ђорђе Шћепановић", "djordje scepanovic"),
        ("Љубовија, Њива, Џеп", "ljubovija njiva dzep"),
    ],
)
def test_normalize(raw, expected):
    assert normalize(raw) == expected


def test_stem_joins_case_forms():
    assert stem("telefona") == stem("telefon")
    assert stem("mobilnog") == stem("mobilni")
    assert stem("ime") == "ime"  # kratke reči se ne diraju


@pytest.mark.parametrize(
    ("label", "key"),
    [
        ("Ime", "personal.first_name"),
        ("ЈМБГ", "personal.jmbg"),
        ("Datum rodjenja:", "personal.date_of_birth"),
        ("E-mail adresa", "contact.email"),
        ("Презиме", "personal.last_name"),
        ("Име и презиме студента", "personal.full_name"),
        ("бр. индекса", "education.student_index"),
        ("Број мобилног телефона", "contact.phone"),
        ("12. Место рођења", "personal.place_of_birth"),
        ("Svrha zahteva", None),
        ("Ime oca", "personal.parent_name"),
        ("JMBG supružnika", None),
        ("Име (име једног родитеља) презиме", "personal.full_name"),
    ],
)
def test_key_proposals(matcher, label, key):
    m = matcher.match(label)
    assert (m.key if m else None) == key


def test_parent_name_is_never_applicant_first_name(matcher):
    for label in ("Ime oca", "Ime majke", "Име родитеља", "Ime staratelja"):
        m = matcher.match(label)
        assert m is None or m.key != "personal.first_name", label


def test_acroform_name_is_used_when_label_is_generic(matcher):
    m = matcher.match("Polje 1", name="jmbg")
    assert m is not None and m.key == "personal.jmbg"


def _raw(label, **kw):
    return RawField(label=label, page=0, rect=(10, 10, 100, 20), kind=kw.pop("kind", "line"), **kw)


def test_semantic_fallback_only_for_unresolved_fields(catalog, monkeypatch):
    semantic = SemanticFieldMatcher(catalog, Settings.from_env())
    keys = [key.key for key in semantic.keys]
    vectors = np.eye(len(keys))
    accepted = vectors[keys.index("contact.email")]
    alternative = vectors[keys.index("contact.phone")]
    borderline = 0.80 * accepted + 0.60 * alternative
    calls = []

    def embed(texts):
        calls.append(texts)
        if len(calls) == 1:
            return vectors
        return np.array([accepted, borderline])

    monkeypatch.setattr(semantic, "_embed", embed)
    fields = build_fields(
        [_raw("Ime"), _raw("Elektronsko sanduče"), _raw("Dodatna napomena"), _raw("Potpis", signature=True)],
        catalog, Rules.load(), semantic=semantic,
    )

    assert calls[1:] == [["elektronsko sanduce", "dodatna napomena"]]
    assert [(field.source, field.profile_key) for field in fields] == [
        ("profile", "personal.first_name"),
        ("profile", "contact.email"),
        ("manual", None),
        ("ignored", None),
    ]
    assert fields[2].field_slug == "dodatna_napomena"


def test_rules_for_sources_and_types(catalog):
    rules = Rules.load()
    fields = build_fields(
        [
            _raw("Ime"),
            _raw("ЈМБГ"),
            _raw("Datum rodjenja:"),
            _raw("Svrha zahteva"),
            _raw("Ime oca"),
            _raw("JMBG supružnika"),
            _raw("Potpis podnosioca"),
            _raw("Popunjava služba: broj predmeta"),
            _raw("Datum prijema"),
        ],
        catalog,
        rules,
    )
    got = {f.label: (f.source, f.profile_key, f.type) for f in fields}
    assert got["Ime"] == ("profile", "personal.first_name", "text")
    assert got["ЈМБГ"] == ("profile", "personal.jmbg", "text")
    # tip polja je tip ključa iz kataloga
    assert got["Datum rodjenja:"] == ("profile", "personal.date_of_birth", "date")
    assert got["Svrha zahteva"][:2] == ("manual", None)
    assert got["Ime oca"][1] != "personal.first_name"
    assert got["JMBG supružnika"][:2] == ("manual", None)
    assert got["Potpis podnosioca"][:2] == ("ignored", None)
    assert got["Popunjava služba: broj predmeta"][:2] == ("ignored", None)
    assert got["Datum prijema"][:2] == ("ignored", None)
    # obaveznost se nikad ne pretpostavlja
    assert all(f.required is None for f in fields)
    # ručni unos dobija predlog field_slug, ostali ne
    slug = {f.label: f.field_slug for f in fields}
    assert slug["Svrha zahteva"] == "svrha_zahteva"
    assert slug["Ime"] is None and slug["Potpis podnosioca"] is None


def test_two_fields_for_same_key(catalog):
    """Ključ dobija polje sa boljim poklapanjem (tačno pre poklapanja po rečima), a drugo postaje ručni unos."""
    fields = build_fields([_raw("Ime podnosioca zahteva iz prijave"), _raw("Ime")], catalog, Rules.load())
    assert fields[1].profile_key == "personal.first_name"
    assert fields[0].source == "manual" and fields[0].profile_key is None
    # pri istom kvalitetu ključ dobija prvo po redosledu
    fields = build_fields([_raw("JMBG"), _raw("JMBG")], catalog, Rules.load())
    assert [f.profile_key for f in fields] == ["personal.jmbg", None]


def test_choice_options_align_with_catalog_values(catalog):
    from app.fields import RawOption

    raw = _raw(
        "Пол",
        kind="choice",
        type_hint="radio",
        options=[RawOption("1", "Мушки", (1, 1, 5, 5)), RawOption("2", "Женски", (1, 6, 5, 9))],
    )
    (f,) = build_fields([raw], catalog, Rules.load())
    assert f.profile_key == "personal.sex"
    assert f.type == "select"
    assert [(o.value, o.label, o.rect) for o in f.options] == [
        ("male", "Мушки", [1, 1, 5, 5]),
        ("female", "Женски", [1, 6, 5, 9]),
    ]


@pytest.mark.parametrize(
    ("raw", "expected"),
    [
        ("ИМЕ И ПРЕЗИМЕ СТУДЕНТА", "Име и презиме студента"),
        ("(бр. индекса)", "бр. индекса"),
        ("12. МЕСТО РОЂЕЊА", "Место рођења"),
        ("а) тачан назив средње школе", "тачан назив средње школе"),
        ("1. ЈМБГ", "ЈМБГ"),
        ("Datum rođenja:", "Datum rođenja"),
    ],
)
def test_tidy_label_keeps_script(raw, expected):
    assert tidy_label(raw) == expected
