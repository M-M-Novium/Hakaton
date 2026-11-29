"""Učitavanje i provera kataloga polja (catalog/*.json).

Katalog je jedini izvor ključeva i tipova (TAPNI_SPEC.md 6.1). Šema pokriva strukturu; ovde se dodatno
proverava ono što šema ne može: jedinstvenost, postojanje tipa i grupe i opcije za tipove koji ih traže.
Sve greške se skupljaju i prijavljuju zajedno, a poruka imenuje sporni ključ.
"""

from __future__ import annotations

import json
import re
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

from jsonschema import Draft202012Validator

KEY_PATTERN = re.compile(r"^[a-z][a-z0-9_]*\.[a-z][a-z0-9_]*$")
CUSTOM_KEY_PATTERN = re.compile(r"^custom\.[a-z0-9][a-z0-9_]*\.[a-z0-9][a-z0-9_]*$")


class CatalogError(Exception):
    """Katalog ne prolazi proveru; `errors` navodi svaku grešku posebno."""

    def __init__(self, errors: list[str]):
        self.errors = errors
        super().__init__("Katalog nije ispravan:\n- " + "\n- ".join(errors))


@dataclass(frozen=True)
class FieldType:
    type: str
    status: str
    has_options: bool


@dataclass(frozen=True)
class ProfileKey:
    key: str
    group: str
    type: str
    labels: dict[str, str]
    synonyms: tuple[str, ...]
    options: tuple[dict[str, Any], ...] | None = None


@dataclass(frozen=True)
class Catalog:
    version: Any
    field_types: dict[str, FieldType]
    profile_keys: dict[str, ProfileKey] = field(default_factory=dict)

    def is_valid_key(self, key: str) -> bool:
        return key in self.profile_keys or bool(CUSTOM_KEY_PATTERN.match(key))


def _read_json(path: Path, errors: list[str]) -> Any:
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except FileNotFoundError:
        errors.append(f"Fajl '{path.name}' ne postoji u '{path.parent}'.")
    except json.JSONDecodeError as ex:
        errors.append(f"Fajl '{path.name}' nije ispravan JSON: {ex.msg} (red {ex.lineno}).")
    return None


def _schema_errors(validator: Draft202012Validator, doc: Any, name: str) -> list[str]:
    out = []
    for err in sorted(validator.iter_errors(doc), key=lambda e: list(e.absolute_path)):
        where = "/".join(str(p) for p in err.absolute_path) or "(koren)"
        out.append(f"'{name}' ne odgovara šemi na '{where}': {err.message}")
    return out


def load_catalog(catalog_dir: Path) -> Catalog:
    errors: list[str] = []
    schema = _read_json(catalog_dir / "catalog.schema.json", errors)
    types_doc = _read_json(catalog_dir / "field-types.json", errors)
    keys_doc = _read_json(catalog_dir / "profile-keys.json", errors)
    if errors:
        raise CatalogError(errors)

    validator = Draft202012Validator(schema)
    errors += _schema_errors(validator, types_doc, "field-types.json")
    errors += _schema_errors(validator, keys_doc, "profile-keys.json")
    if errors:
        raise CatalogError(errors)

    field_types: dict[str, FieldType] = {}
    for item in types_doc["field_types"]:
        name = item["type"]
        if name in field_types:
            errors.append(f"Tip '{name}' se ponavlja.")
            continue
        field_types[name] = FieldType(name, item["status"], bool(item["has_options"]))

    groups = {g["id"] for g in keys_doc.get("groups", [])}

    profile_keys: dict[str, ProfileKey] = {}
    for item in keys_doc["profile_keys"]:
        key = item["key"]
        if key in profile_keys:
            errors.append(f"Ključ '{key}' se ponavlja.")
            continue
        if key.startswith("custom."):
            errors.append(f"Ključ '{key}' koristi rezervisan prefiks 'custom.'.")
        group = key.split(".", 1)[0]
        if group not in groups:
            errors.append(f"Ključ '{key}' pripada nepoznatoj grupi '{group}'.")
        ftype = field_types.get(item["type"])
        if ftype is None:
            errors.append(f"Ključ '{key}' ima nepoznat tip '{item['type']}'.")
        elif ftype.has_options and not item.get("options"):
            errors.append(f"Ključ '{key}' je tipa '{ftype.type}' i mora da navede opcije.")
        labels = item.get("labels") or {}
        if not all(labels.get(lang) for lang in ("lat", "cyr", "en")):
            errors.append(f"Ključ '{key}' nema sve oznake (lat, cyr, en).")
        pattern = (item.get("validation") or {}).get("pattern")
        if pattern:
            try:
                re.compile(pattern)
            except re.error:
                errors.append(f"Ključ '{key}' ima neispravan regularan izraz u 'validation.pattern'.")
        profile_keys[key] = ProfileKey(
            key=key,
            group=group,
            type=item["type"],
            labels=dict(labels),
            synonyms=tuple(item.get("synonyms") or ()),
            options=tuple(item["options"]) if item.get("options") else None,
        )

    if errors:
        raise CatalogError(errors)
    return Catalog(version=keys_doc.get("version"), field_types=field_types, profile_keys=profile_keys)
