"""Normalizacija teksta za poređenje i pravljenje čitljivih oznaka.

Poređenje ne pravi razliku u veličini slova, pismu (latinica/ćirilica), dijakriticima i interpunkciji:
„ЈМБГ“, „Jmbg:“ i „jmbg“ daju isti normalizovan oblik `jmbg`, a „Datum rođenja“ i „Datum rodjenja:“ isti
oblik `datum rodjenja`. Oznaka koju vidi radnik ostaje na pismu iz obrasca.
"""

from __future__ import annotations

import re
import unicodedata

_CYR_TO_LAT = {
    "а": "a", "б": "b", "в": "v", "г": "g", "д": "d", "ђ": "dj", "е": "e", "ж": "z", "з": "z", "и": "i",
    "ј": "j", "к": "k", "л": "l", "љ": "lj", "м": "m", "н": "n", "њ": "nj", "о": "o", "п": "p", "р": "r",
    "с": "s", "т": "t", "ћ": "c", "у": "u", "ф": "f", "х": "h", "ц": "c", "ч": "c", "џ": "dz", "ш": "s",
    # ruska/ukrajinska slova koja se ponekad nađu u obrascima
    "й": "j", "ы": "i", "э": "e", "ю": "ju", "я": "ja", "ё": "e", "і": "i", "ї": "i", "є": "e",
}
_LAT_SPECIAL = {"đ": "dj", "ð": "dj", "ß": "ss", "æ": "ae", "ø": "o", "ł": "l"}

_NON_WORD = re.compile(r"[^a-z0-9]+")
_SPACED_LETTERS = re.compile(r"\b(?:\w ){2,}\w\b")
_LEADING_NUMBERING = re.compile(
    r"^\s*(?:\d{1,2}(?:\.\d{1,2})*[.)]|[a-zа-шђјљњћџ][)]|[ivx]{1,4}[.)])\s+", re.IGNORECASE
)
_PARENS = re.compile(r"\([^)]*\)")


def transliterate(text: str) -> str:
    """Ćirilica u latinicu, pa latinica bez dijakritika (đ -> dj). Rezultat je malim slovima."""
    out = []
    for ch in text.lower():
        if ch in _CYR_TO_LAT:
            out.append(_CYR_TO_LAT[ch])
        elif ch in _LAT_SPECIAL:
            out.append(_LAT_SPECIAL[ch])
        else:
            out.append(ch)
    decomposed = unicodedata.normalize("NFKD", "".join(out))
    return "".join(ch for ch in decomposed if not unicodedata.combining(ch))


def normalize(text: str) -> str:
    """Oblik za poređenje: mala slova, latinica bez dijakritika, reči odvojene jednim razmakom."""
    return _NON_WORD.sub(" ", transliterate(text)).strip()


def tokens(text: str) -> list[str]:
    return normalize(text).split()


_SUFFIXES = ("ama", "ima", "oga", "omu", "ega", "emu", "og", "om", "eg", "em", "ih", "im", "a", "e", "i", "o", "u")


def stem(word: str) -> str:
    """Grubo skidanje padežnog nastavka za poređenje po rečima: „telefona“ i „telefon“, „mobilnog“ i
    „mobilni“ daju isti oblik. Kratke reči (do 4 slova) ostaju iste."""
    if len(word) < 5 or not word.isalpha():
        return word
    for suffix in _SUFFIXES:
        if word.endswith(suffix) and len(word) - len(suffix) >= 4:
            return word[: -len(suffix)]
    return word


def strip_parenthetical(text: str) -> str:
    return re.sub(r"\s{2,}", " ", _PARENS.sub(" ", text)).strip()


def strip_numbering(text: str) -> str:
    """„12. Место рођења“ -> „Место рођења“, „4.3. Primedbe“ -> „Primedbe“, „а) тачан назив“ -> „тачан назив“."""
    return _LEADING_NUMBERING.sub("", text, count=1).strip()


def collapse_spaced_letters(text: str) -> str:
    """„З А Х Т Е В“ -> „ЗАХТЕВ“ (razmaknuta slova u naslovima)."""
    return _SPACED_LETTERS.sub(lambda m: m.group(0).replace(" ", ""), text)


def is_cyrillic(text: str) -> bool:
    cyr = sum(1 for ch in text if "Ѐ" <= ch <= "ӿ")
    lat = sum(1 for ch in text if ch.isascii() and ch.isalpha())
    return cyr > lat


def letter_count(text: str) -> int:
    return sum(1 for ch in text if ch.isalpha())


def tidy_label(text: str) -> str:
    """Čitljiva oznaka: bez viška razmaka, numeracije, zagrada oko natpisa i završne interpunkcije.

    Natpis pisan velikim slovima („ИМЕ И ПРЕЗИМЕ СТУДЕНТА“) prelazi u rečenični oblik („Име и презиме студента“).
    """
    text = collapse_spaced_letters(re.sub(r"\s+", " ", text)).strip()
    text = strip_numbering(text)
    if text.startswith("(") and (text.endswith(")") or ")" not in text):
        text = text[1:].removesuffix(")").strip()
    text = text.strip(" :;,.-–—*_")
    letters = [ch for ch in _PARENS.sub("", text) if ch.isalpha()]
    if len(letters) >= 3 and all(ch.isupper() for ch in letters):
        text = text[:1] + text[1:].lower()
        # skraćenice od dva-tri slova vraćaju se u velika (ЈМБГ, ЕСПБ, JMBG)
        text = re.sub(
            r"\b(јмбг|еспб|jmbg|espb|пиб|pib|рзс|рс|бр)\b",
            lambda m: m.group(0).upper() if m.group(0) not in ("бр",) else m.group(0),
            text,
            flags=re.IGNORECASE,
        )
    return text[:200].strip()


def humanize_name(name: str) -> str:
    """Naziv AcroForm polja u čitljiv oblik: `datum_rodjenja` -> „Datum rodjenja“."""
    text = re.sub(r"[_\-.]+", " ", name)
    text = re.sub(r"(?<=[a-z])(?=[A-Z])", " ", text)  # camelCase
    text = re.sub(r"\s+", " ", text).strip()
    return (text[:1].upper() + text[1:].lower()) if text else name


def slugify(text: str, max_len: int = 40) -> str:
    """Predlog `field_slug`: latinica, mala slova, `_` između reči, počinje slovom."""
    slug = "_".join(tokens(text))[:max_len].strip("_")
    if not slug or not slug[0].isalpha():
        slug = f"polje_{slug}" if slug else "polje"
    return slug
