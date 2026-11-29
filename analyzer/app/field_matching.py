"""Mapiranje nepoznatih oznaka na ključeve kataloga."""

from __future__ import annotations

import json
import logging
from functools import cached_property
from urllib.request import Request, urlopen

import numpy as np

from .catalog import Catalog
from .config import Settings
from .fields import RawField
from .rules import Match, Rules
from .text import humanize_name, normalize, strip_parenthetical

log = logging.getLogger(__name__)


class SemanticFieldMatcher:
    def __init__(self, catalog: Catalog, settings: Settings):
        self.settings = settings
        self.keys = tuple(catalog.profile_keys.values())

    def _embed(self, texts: list[str]) -> np.ndarray:
        headers = {"Content-Type": "application/json"}
        if self.settings.embedding_api_key:
            headers["Authorization"] = f"Bearer {self.settings.embedding_api_key}"
        request = Request(
            self.settings.embedding_url,
            data=json.dumps({"model": self.settings.embedding_model, "input": texts}).encode("utf-8"),
            headers=headers,
        )
        with urlopen(request, timeout=3) as response:
            rows = sorted(json.load(response)["data"], key=lambda row: row["index"])
        if [row["index"] for row in rows] != list(range(len(texts))):
            raise ValueError("Neispravni indeksi embedding odgovora")
        vectors = np.array([row["embedding"] for row in rows], dtype=float)
        if vectors.ndim != 2 or not np.isfinite(vectors).all():
            raise ValueError("Neispravni vektori")
        lengths = np.linalg.norm(vectors, axis=1, keepdims=True)
        if not np.isfinite(lengths).all() or (lengths == 0).any():
            raise ValueError("Neispravne dužine vektora")
        return vectors / lengths

    @cached_property
    def catalog_vectors(self) -> np.ndarray:
        return self._embed([
            " / ".join(dict.fromkeys([key.labels["lat"], key.labels["en"], *key.synonyms]))
            for key in self.keys
        ])

    def match(self, fields: list[RawField], rules: Rules) -> dict[int, Match]:
        queries = {}
        for index, field in enumerate(fields):
            parts = list(dict.fromkeys(filter(None, (
                normalize(strip_parenthetical(field.label)),
                normalize(humanize_name(field.name or "")),
            ))))
            if parts and not any(rules.mentions_other_person(part) for part in parts):
                queries[index] = " / ".join(parts)
        if not queries or not self.keys:
            return {}
        texts = list(dict.fromkeys(queries.values()))
        try:
            catalog_vectors = self.catalog_vectors
            scores = self._embed(texts) @ catalog_vectors.T
        except (OSError, ValueError, KeyError, TypeError) as error:
            log.warning("Semantičko mapiranje nije dostupno (%s)", type(error).__name__)
            return {}
        by_text = dict(zip(texts, scores, strict=True))
        matches = {}
        for index, text in queries.items():
            ranked = sorted(enumerate(by_text[text]), key=lambda item: item[1], reverse=True)
            best, score = ranked[0]
            if score > 0.80 and (len(ranked) == 1 or score - ranked[1][1] >= 0.05):
                matches[index] = Match(self.keys[best].key, 0, 0)
        return matches
