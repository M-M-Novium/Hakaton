"""Katalog (bootstrap-architecture 5.4, spec field-catalog): validacija prema šemi i pravila koja šema ne pokriva."""

from __future__ import annotations

import json
import shutil

import pytest

from app.catalog import CatalogError, load_catalog
from conftest import CATALOG_DIR

MVP_TYPES = {"text", "textarea", "number", "date", "email", "tel", "select", "radio", "multiselect", "boolean"}


def test_repo_catalog_is_valid(catalog):
    assert len(catalog.profile_keys) == 29
    assert {t for t, ft in catalog.field_types.items() if ft.status == "mvp"} == MVP_TYPES
    assert catalog.field_types["matrix"].status == "later"


def test_first_name_entry(catalog):
    k = catalog.profile_keys["personal.first_name"]
    assert k.type == "text"
    assert (k.labels["lat"], k.labels["cyr"], k.labels["en"]) == ("Ime", "Име", "First name")
    assert {"ime", "име", "first name"} <= set(k.synonyms)


def test_every_key_type_exists_and_is_unique(catalog):
    raw = json.loads((CATALOG_DIR / "profile-keys.json").read_text(encoding="utf-8"))
    keys = [k["key"] for k in raw["profile_keys"]]
    assert len(keys) == len(set(keys))
    for k in catalog.profile_keys.values():
        assert k.type in catalog.field_types


def test_key_validity(catalog):
    assert not catalog.is_valid_key("personal.shoe_size")
    assert catalog.is_valid_key("custom.fpn.broj_dosijea")
    assert catalog.is_valid_key("personal.jmbg")


@pytest.fixture()
def broken_catalog(tmp_path):
    for name in ("catalog.schema.json", "field-types.json", "profile-keys.json"):
        shutil.copy(CATALOG_DIR / name, tmp_path / name)

    def edit(fn):
        path = tmp_path / "profile-keys.json"
        doc = json.loads(path.read_text(encoding="utf-8"))
        fn(doc)
        path.write_text(json.dumps(doc, ensure_ascii=False), encoding="utf-8")
        return tmp_path

    return edit


def test_duplicate_key_is_rejected_and_named(broken_catalog):
    d = broken_catalog(lambda doc: doc["profile_keys"].append(dict(doc["profile_keys"][0])))
    with pytest.raises(CatalogError) as ex:
        load_catalog(d)
    assert "personal.first_name" in str(ex.value)
    assert "ponavlja" in str(ex.value)


def test_unknown_type_is_rejected(broken_catalog):
    def change(doc):
        doc["profile_keys"][0]["type"] = "hologram"

    with pytest.raises(CatalogError) as ex:
        load_catalog(broken_catalog(change))
    assert "hologram" in str(ex.value)


def test_missing_labels_are_rejected(broken_catalog):
    def change(doc):
        del doc["profile_keys"][1]["labels"]["cyr"]

    with pytest.raises(CatalogError):
        load_catalog(broken_catalog(change))
