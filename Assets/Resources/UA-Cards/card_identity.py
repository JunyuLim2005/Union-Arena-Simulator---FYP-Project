import re


_RARITY_SUFFIX = re.compile(
    r"^(?P<number>\d+)(?P<rarity>[A-Za-z]+)$"
)


def canonical_card_key(card_id: str) -> str:
    if not isinstance(card_id, str):
        raise ValueError("CardId must be a string.")
    if not card_id or card_id != card_id.strip():
        raise ValueError("CardId must be non-empty without outer whitespace.")
    if card_id.count("/") != 1:
        raise ValueError("CardId must contain exactly one '/'.")

    source, printed_id = card_id.split("/", 1)
    if not source or not printed_id:
        raise ValueError("CardId source and printed id must be non-empty.")
    if any(character.isspace() for character in card_id):
        raise ValueError("CardId cannot contain whitespace.")

    printed_id = printed_id.rstrip("★")
    if not printed_id:
        raise ValueError("CardId printed id cannot contain only stars.")

    stem, separator, suffix = printed_id.rpartition("-")
    if not separator or not stem or not suffix:
        raise ValueError("CardId printed id must contain a final segment.")

    match = _RARITY_SUFFIX.fullmatch(suffix)
    if match:
        return f"{stem}-{match.group('number')}"
    return printed_id
