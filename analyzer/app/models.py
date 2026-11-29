"""Modeli rezultata analize; prate contracts/schemas/analysis-result.schema.json.

Test `tests/test_contract.py` proverava da model i šema prihvataju i odbijaju iste primere.
"""

from __future__ import annotations

from typing import Annotated, Literal

from pydantic import BaseModel, ConfigDict, Field, model_validator

from .catalog import Catalog

KeyStr = Annotated[str, Field(pattern=r"^[a-z][a-z0-9_]*\.[a-z][a-z0-9_]*$")]
SlugStr = Annotated[str, Field(pattern=r"^[a-z][a-z0-9_]*$")]


class _Strict(BaseModel):
    model_config = ConfigDict(extra="forbid")


class Option(_Strict):
    value: Annotated[str, Field(min_length=1)]
    label: Annotated[str, Field(min_length=1)]
    # Običan PDF: gde je opcija na stranici polja, da je server označi pri popunjavanju.
    rect: Annotated[list[float], Field(min_length=4, max_length=4)] | None = None


class PdfFieldPlacement(_Strict):
    """Interaktivni PDF: vrednost se upisuje u AcroForm polje tog imena."""

    pdf_field_name: Annotated[str, Field(min_length=1)]


class RectPlacement(_Strict):
    """Običan PDF: vrednost se iscrtava u pravougaonik [x0, y0, x1, y1] (PDF tačke, početak gore levo)."""

    page: Annotated[int, Field(ge=0)]
    rect: Annotated[list[float], Field(min_length=4, max_length=4)]
    # delovi mesta: dan/mesec/godina za datum „__.__.____“, po jedan znak za kvadratiće
    segments: Annotated[list[Annotated[list[float], Field(min_length=4, max_length=4)]], Field(min_length=2, max_length=64)] | None = None


class PlaceholderPlacement(_Strict):
    placeholder: Annotated[str, Field(min_length=1)]


Placement = PdfFieldPlacement | RectPlacement | PlaceholderPlacement


class AnalyzedField(_Strict):
    id: Annotated[str, Field(min_length=1, max_length=50)]
    label: Annotated[str, Field(min_length=1, max_length=200)]
    type: Annotated[str, Field(pattern=r"^[a-z][a-z_]*$")]
    source: Literal["profile", "manual", "ignored", "auto"]
    profile_key: KeyStr | None
    field_slug: SlugStr | None = None
    required: bool | None
    # samo uz source auto: šta server upisuje pri izradi dokumenta
    auto_value: Literal["current_date"] | None = None
    options: list[Option] | None = None
    placement: Placement

    @model_validator(mode="after")
    def _key_matches_source(self) -> "AnalyzedField":
        if self.source == "profile" and self.profile_key is None:
            raise ValueError("polje sa izvorom 'profile' mora imati profile_key")
        if self.source != "profile" and self.profile_key is not None:
            raise ValueError(f"polje sa izvorom '{self.source}' ne sme imati profile_key")
        if self.source == "auto" and (self.auto_value is None or self.type != "date"):
            raise ValueError("polje sa izvorom 'auto' mora imati auto_value i tip 'date'")
        if self.source != "auto" and self.auto_value is not None:
            raise ValueError("auto_value ide samo uz izvor 'auto'")
        return self


class AnalysisResult(_Strict):
    document_type: Annotated[str, Field(pattern=r"^[a-z][a-z0-9_]*$")]
    document_name: Annotated[str, Field(min_length=1, max_length=200)]
    analyzer_version: Annotated[str, Field(min_length=1, max_length=50)]
    fields: Annotated[list[AnalyzedField], Field(max_length=500)]

    @model_validator(mode="after")
    def _unique_ids(self) -> "AnalysisResult":
        seen: set[str] = set()
        for f in self.fields:
            if f.id in seen:
                raise ValueError(f"identifikator polja '{f.id}' se ponavlja")
            seen.add(f.id)
        return self

    def to_json(self) -> dict:
        # Neobavezna polja (field_slug, options) se izostavljaju kad su prazna, kao u primerima ugovora.
        return self.model_dump(mode="json", exclude_none=False, exclude_unset=True)


def catalog_errors(result: AnalysisResult, catalog: Catalog) -> list[str]:
    """Greške koje šema ne može da otkrije: ključ i tip moraju postojati u katalogu."""
    errors = []
    for f in result.fields:
        if f.profile_key is not None and not catalog.is_valid_key(f.profile_key):
            errors.append(f"Polje '{f.id}' ({f.label}) ima ključ '{f.profile_key}' koji nije u katalogu.")
        if f.type not in catalog.field_types:
            errors.append(f"Polje '{f.id}' ({f.label}) ima tip '{f.type}' koji nije u katalogu.")
    return errors


class HealthResponse(_Strict):
    status: Literal["healthy"]
    version: str
    catalog_keys: int
