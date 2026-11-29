"""Model rezultata prati ugovor (bootstrap-architecture 5.4, spec form-analysis „Oblik rezultata analize“).

Isti primeri se proveravaju modelom i šemom iz contracts/: oba moraju da prihvate ispravne i odbiju neispravne.
"""

from __future__ import annotations

import copy
import json

import jsonschema
import pytest
from pydantic import ValidationError

from app.models import AnalysisResult, catalog_errors
from conftest import CONTRACTS_DIR

EXAMPLE = json.loads((CONTRACTS_DIR / "examples" / "analysis-result.json").read_text(encoding="utf-8"))


def _schema_ok(doc, schema) -> bool:
    try:
        jsonschema.validate(doc, schema)
        return True
    except jsonschema.ValidationError:
        return False


def _model_ok(doc) -> bool:
    try:
        AnalysisResult.model_validate(doc)
        return True
    except ValidationError:
        return False


def test_contract_example_is_accepted(analysis_schema, catalog):
    assert _schema_ok(EXAMPLE, analysis_schema)
    result = AnalysisResult.model_validate(EXAMPLE)
    assert catalog_errors(result, catalog) == []
    # model vraća isti JSON koji je primio
    assert result.to_json() == EXAMPLE


def _mutate(fn):
    doc = copy.deepcopy(EXAMPLE)
    fn(doc)
    return doc


INVALID = {
    "profile_bez_kljuca": lambda d: d["fields"][0].update(profile_key=None),
    "manual_sa_kljucem": lambda d: d["fields"][4].update(profile_key="personal.first_name"),
    "nepoznat_izvor": lambda d: d["fields"][0].update(source="guess"),
    "visak_polja": lambda d: d["fields"][0].update(confidence=0.9),
    "los_oblik_kljuca": lambda d: d["fields"][0].update(profile_key="Personal-First"),
    "bez_placement": lambda d: d["fields"][0].pop("placement"),
    "rect_sa_tri_broja": lambda d: d["fields"][0].update(placement={"page": 0, "rect": [1, 2, 3]}),
    "nedostaje_verzija": lambda d: d.pop("analyzer_version"),
    "los_document_type": lambda d: d.update(document_type="Upis Master"),
    "auto_bez_vrednosti": lambda d: d["fields"][7].pop("auto_value"),
    "auto_vrednost_uz_manual": lambda d: d["fields"][5].update(auto_value="current_date"),
    "auto_nije_datum": lambda d: d["fields"][7].update(type="text"),
    "nepoznata_auto_vrednost": lambda d: d["fields"][7].update(auto_value="tomorrow"),
    "jedan_deo": lambda d: d["fields"][0].update(placement={"page": 0, "rect": [1, 2, 3, 4], "segments": [[1, 2, 3, 4]]}),
}


@pytest.mark.parametrize("name", sorted(INVALID))
def test_invalid_examples_rejected_by_both(name, analysis_schema):
    doc = _mutate(INVALID[name])
    assert not _schema_ok(doc, analysis_schema), f"šema prihvata '{name}'"
    assert not _model_ok(doc), f"model prihvata '{name}'"


def test_segments_are_accepted_by_both(analysis_schema):
    segs = [[10.0, 5.0, 20.0, 15.0], [22.0, 5.0, 32.0, 15.0], [34.0, 5.0, 60.0, 15.0]]
    doc = _mutate(lambda d: d["fields"][7].update(placement={"page": 0, "rect": [10.0, 5.0, 60.0, 15.0], "segments": segs}))
    assert _schema_ok(doc, analysis_schema)
    assert _model_ok(doc)


def test_rect_placement_is_accepted_by_both(analysis_schema):
    doc = _mutate(lambda d: d["fields"][0].update(placement={"page": 0, "rect": [150.0, 210.0, 350.0, 230.0]}))
    assert _schema_ok(doc, analysis_schema)
    assert _model_ok(doc)


def test_unknown_catalog_key_is_named(catalog):
    doc = _mutate(lambda d: d["fields"][1].update(profile_key="personal.shoe_size"))
    errors = catalog_errors(AnalysisResult.model_validate(doc), catalog)
    assert len(errors) == 1
    assert "'f2'" in errors[0] and "personal.shoe_size" in errors[0]


def test_unknown_required_stays_null():
    result = AnalysisResult.model_validate(EXAMPLE)
    assert result.fields[3].required is None
    assert result.to_json()["fields"][3]["required"] is None
