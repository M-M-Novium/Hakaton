"""Pravila (app/rules.json) i poklapanje oznaka polja sa ključevima iz kataloga.

Poklapanje (TAPNI_SPEC.md 7.2, mvp-flow-a design odluka 7):
1. tačno: normalizovana oznaka (ili naziv polja) jednaka je normalizovanom sinonimu ili oznaci ključa;
2. po rečima: sve reči sinonima javljaju se redom, kao cele reči, u oznaci (bez padežnog nastavka:
   „broj mobilnog telefona“ sadrži „mobilni telefon“); pobeđuje najduži sinonim.
Bez nejasnog (fuzzy) poređenja: lažan predlog je gori od praznog.
"""

from __future__ import annotations

import json
import re
from dataclasses import dataclass
from functools import cached_property
from pathlib import Path

from .catalog import Catalog
from .text import normalize, stem, strip_numbering, strip_parenthetical

RULES_PATH = Path(__file__).with_name("rules.json")

EXACT = 2
WORDS = 1


@dataclass(frozen=True)
class Match:
    key: str
    quality: int  # EXACT, WORDS ili 0 za semantičko poređenje
    length: int  # broj reči sinonima; 0 za semantičko poređenje


def _phrase_regex(phrase: str, prefix: bool) -> re.Pattern[str]:
    end = "" if prefix else r"(?= |$)"
    return re.compile(r"(?:^| )" + re.escape(phrase) + end)


class Rules:
    def __init__(self, data: dict):
        self.data = data
        self.stopwords = frozenset(data["stopwords"])
        self.allowed_for_other_person = frozenset(data["keys_allowed_for_other_person"])
        self.auto_today_labels = frozenset(normalize(w) for w in data.get("auto_today_labels", []))

    @classmethod
    def load(cls, path: Path = RULES_PATH) -> "Rules":
        return cls(json.loads(path.read_text(encoding="utf-8")))

    @cached_property
    def _other_person(self) -> list[re.Pattern[str]]:
        return [_phrase_regex(w, prefix=True) for w in self.data["other_person_prefixes"]]

    @cached_property
    def _ignored(self) -> list[re.Pattern[str]]:
        return [_phrase_regex(w, prefix=True) for w in self.data["ignored_phrases"]]

    @cached_property
    def _service(self) -> list[re.Pattern[str]]:
        return [_phrase_regex(w, prefix=True) for w in self.data["service_section_phrases"]]

    def _any(self, patterns: list[re.Pattern[str]], text: str) -> bool:
        norm = normalize(text)
        return any(p.search(norm) for p in patterns)

    def mentions_other_person(self, label: str) -> bool:
        return self._any(self._other_person, label)

    def is_ignored_label(self, label: str) -> bool:
        return self._any(self._ignored, label)

    def is_service_heading(self, text: str) -> bool:
        return self._any(self._service, text)

    def is_signature_role(self, label: str) -> bool:
        """Oznaka je samo uloga osobe („Студент“, „Ментор“, „Шеф катедре“): linija ispod je za potpis."""
        words = [w for w in normalize(strip_parenthetical(label)).split() if w not in self.stopwords]
        if not words or len(words) > 3:
            return False
        phrase = " ".join(words)
        for role in self.data["signature_roles"]:
            if phrase == role or (phrase.startswith(role) and len(phrase) - len(role) <= 2):
                return True
        return False

    def contains_any(self, text: str, words: list[str]) -> bool:
        norm = normalize(text)
        return any(_phrase_regex(w, prefix=True).search(norm) for w in words)

    def type_hint(self, label: str) -> str | None:
        for hint in self.data["type_hints"]:
            if self.contains_any(label, hint["words"]):
                return hint["type"]
        return None

    def document_type(self, name: str) -> str:
        for item in self.data["document_types"]:
            if self.contains_any(name, item["words"]):
                return item["type"]
        return "form"

    def is_institution_text(self, text: str) -> bool:
        return self.contains_any(text, self.data["institution_words"])


class KeyMatcher:
    """Predlaže standardni ključ za oznaku polja, samo iz sinonima i oznaka iz kataloga."""

    def __init__(self, catalog: Catalog, rules: Rules):
        self.catalog = catalog
        self.rules = rules
        self._exact: dict[str, str] = {}
        self._phrases: list[tuple[tuple[str, ...], str]] = []
        for key in catalog.profile_keys.values():
            variants = set(key.synonyms) | set(key.labels.values())
            for variant in variants:
                norm = normalize(variant)
                if not norm:
                    continue
                self._exact.setdefault(norm, key.key)
                words = tuple(stem(w) for w in norm.split() if w not in rules.stopwords)
                if words:
                    self._phrases.append((words, key.key))
        # najduži sinonimi prvi, da „ime i prezime“ pobedi „ime“
        self._phrases.sort(key=lambda p: (-len(p[0]), -sum(map(len, p[0]))))

    def _candidates(self, text: str) -> Match | None:
        cleaned = strip_numbering(strip_parenthetical(text)) or text
        for variant in (cleaned, text):
            norm = normalize(variant)
            if norm in self._exact:
                return Match(self._exact[norm], EXACT, len(norm.split()))
        words = [stem(w) for w in normalize(cleaned).split() if w not in self.rules.stopwords]
        for phrase, key in self._phrases:
            n = len(phrase)
            for i in range(len(words) - n + 1):
                if tuple(words[i : i + n]) == phrase:
                    return Match(key, WORDS, n)
        return None

    def match(self, label: str, name: str | None = None) -> Match | None:
        """Ključ za oznaku (i, za AcroForm, naziv polja). Oznaka koja pominje drugu osobu ne dobija ključ podnosioca."""
        best: Match | None = None
        for text in (label, name):
            if not text:
                continue
            m = self._candidates(text)
            if m and (best is None or (m.quality, m.length) > (best.quality, best.length)):
                best = m
        if best is None:
            return None
        other = self.rules.mentions_other_person(strip_parenthetical(label)) or (
            name is not None and self.rules.mentions_other_person(name)
        )
        if other and best.key not in self.rules.allowed_for_other_person:
            return None
        return best
