import argparse
import copy
import hashlib
import json
import os
import re
import shutil
import sys
import tempfile
import unicodedata
from pathlib import Path


_RARITY_SUFFIX = re.compile(
    r"^(?P<number>\d+)(?P<rarity>[A-Za-z]+)$"
)
PRINTING_FIELDS = frozenset({"CardId", "ImageUrl"})
RESOLUTION_FIELDS = frozenset({
    "CanonicalKey",
    "Members",
    "AuthoritativeCardId",
    "ExpectedConflicts",
    "FieldOverrides",
    "Reason",
})
_PUNCTUATION = str.maketrans({
    "。": ".",
    "．": ".",
    "、": ",",
    "，": ",",
    "：": ":",
    "；": ";",
    "！": "!",
    "？": "?",
    "（": "(",
    "）": ")",
    "［": "[",
    "］": "]",
    "＜": "<",
    "＞": ">",
    "＋": "+",
    "／": "/",
})
_INVALID_FILENAME = re.compile(r'[<>:"/\\|?*]')
_MISSING = object()


class CardIdentityValidationError(ValueError):
    def __init__(self, issues):
        self.issues = list(issues)
        summary = "; ".join(
            str(issue.get("Reason", "card identity validation failed"))
            for issue in self.issues
        )
        super().__init__(summary or "Card identity validation failed.")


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
    if not separator:
        return printed_id
    if not stem or not suffix:
        raise ValueError("CardId printed id must contain a final segment.")

    match = _RARITY_SUFFIX.fullmatch(suffix)
    if match:
        return f"{stem}-{match.group('number')}"
    return printed_id


def make_safe_filename(card_id: str) -> str:
    return _INVALID_FILENAME.sub("_", str(card_id or "")).strip()


def normalize_comparison_text(value: str) -> str:
    if not isinstance(value, str):
        raise ValueError("Comparison text must be a string.")
    normalized = unicodedata.normalize("NFC", value)
    normalized = normalized.replace("\r\n", "\n").replace("\r", "\n")
    normalized = normalized.translate(_PUNCTUATION)
    return re.sub(r"\s+", " ", normalized).strip()


def _is_text_field(field):
    return field == "TriggerEffect" or field.startswith("EffectText")


def _issue(reason, canonical_key=None, conflict=None):
    value = {"Reason": reason}
    if canonical_key is not None:
        value["CanonicalKey"] = canonical_key
    if conflict is not None:
        value["Conflict"] = conflict
    return value


def _raise(reason, canonical_key=None):
    raise CardIdentityValidationError([_issue(reason, canonical_key)])


def _reject_duplicate_keys(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError(f"Duplicate JSON key: {key}")
        result[key] = value
    return result


def load_json_strict(path):
    try:
        with Path(path).open("r", encoding="utf-8-sig") as source:
            return json.load(source, object_pairs_hook=_reject_duplicate_keys)
    except (OSError, UnicodeError, json.JSONDecodeError, ValueError) as error:
        raise CardIdentityValidationError([
            _issue(f"Cannot read strict JSON {path}: {error}")
        ]) from error


def _validate_cards(cards):
    if not isinstance(cards, list):
        _raise("Card catalog root must be a JSON array.")

    seen = set()
    validated = []
    for index, card in enumerate(cards):
        if not isinstance(card, dict):
            _raise(f"Card at index {index} must be an object.")
        card_id = card.get("CardId")
        try:
            canonical_card_key(card_id)
        except (TypeError, ValueError) as error:
            _raise(f"Card at index {index} has invalid CardId: {error}")
        if card_id in seen:
            _raise(f"Duplicate full CardId: {card_id}")
        if any(value is None for value in card.values()):
            _raise(
                f"Card {card_id} contains a null field; null is reserved "
                "for a missing ExpectedConflicts value."
            )
        seen.add(card_id)
        validated.append(card)
    return validated


def _groups(cards):
    grouped = {}
    for card in cards:
        key = canonical_card_key(card["CardId"])
        grouped.setdefault(key, []).append(card)
    for group in grouped.values():
        group.sort(key=lambda card: card["CardId"])
    return grouped


def _raw(card, field):
    return card[field] if field in card else _MISSING


def _public_raw(value):
    return None if value is _MISSING else copy.deepcopy(value)


def _comparison_value(field, value):
    if value is _MISSING:
        return ("missing",)
    if _is_text_field(field):
        if not isinstance(value, str):
            return ("invalid-text", type(value).__name__)
        return ("text", normalize_comparison_text(value))
    return (
        "raw",
        json.dumps(value, ensure_ascii=False, sort_keys=True),
    )


def find_conflicts(cards):
    validated = _validate_cards(cards)
    conflicts = []
    for canonical_key, group in sorted(_groups(validated).items()):
        if len(group) < 2:
            continue
        fields = sorted(
            set().union(*(card.keys() for card in group)) - PRINTING_FIELDS
        )
        conflict_fields = {}
        for field in fields:
            raw_values = [_raw(card, field) for card in group]
            compared = {
                _comparison_value(field, value)
                for value in raw_values
            }
            if len(compared) < 2:
                continue
            by_member = {}
            for card, value in zip(group, raw_values):
                detail = {"Raw": _public_raw(value)}
                if _is_text_field(field):
                    detail["Normalized"] = (
                        None
                        if value is _MISSING
                        else normalize_comparison_text(value)
                    )
                by_member[card["CardId"]] = detail
            conflict_fields[field] = by_member
        if conflict_fields:
            conflicts.append({
                "CanonicalKey": canonical_key,
                "Members": [card["CardId"] for card in group],
                "Fields": conflict_fields,
            })
    return conflicts


def _validate_resolutions(resolutions):
    if not isinstance(resolutions, list):
        _raise("Resolution root must be a JSON array.")

    validated = []
    seen_keys = set()
    for index, resolution in enumerate(resolutions):
        context = f"Resolution at index {index}"
        if not isinstance(resolution, dict):
            _raise(f"{context} must be an object.")
        if set(resolution) != RESOLUTION_FIELDS:
            _raise(
                f"{context} must contain exactly: "
                + ", ".join(sorted(RESOLUTION_FIELDS))
            )

        canonical_key = resolution["CanonicalKey"]
        members = resolution["Members"]
        authority = resolution["AuthoritativeCardId"]
        expected = resolution["ExpectedConflicts"]
        overrides = resolution["FieldOverrides"]
        reason = resolution["Reason"]
        if not isinstance(canonical_key, str) or not canonical_key:
            _raise(f"{context} CanonicalKey must be a non-empty string.")
        if canonical_key in seen_keys:
            _raise(f"Duplicate resolution CanonicalKey: {canonical_key}")
        seen_keys.add(canonical_key)
        if (
            not isinstance(members, list)
            or len(members) < 2
            or not all(isinstance(member, str) for member in members)
            or members != sorted(members)
            or len(set(members)) != len(members)
        ):
            _raise(
                f"{context} Members must be a sorted unique string array."
            )
        for member in members:
            try:
                member_key = canonical_card_key(member)
            except ValueError as error:
                _raise(f"{context} contains invalid member {member}: {error}")
            if member_key != canonical_key:
                _raise(
                    f"{context} member {member} resolves to {member_key}, "
                    f"not {canonical_key}."
                )
        if authority not in members:
            _raise(f"{context} AuthoritativeCardId must belong to Members.")
        if not isinstance(expected, dict) or not expected:
            _raise(f"{context} ExpectedConflicts must be a non-empty object.")
        for field, snapshots in expected.items():
            if not isinstance(field, str) or not field or field in PRINTING_FIELDS:
                _raise(f"{context} has an invalid conflict field: {field}")
            if not isinstance(snapshots, dict) or set(snapshots) != set(members):
                _raise(
                    f"{context} ExpectedConflicts.{field} must contain "
                    "exactly every member."
                )
        if not isinstance(overrides, dict):
            _raise(f"{context} FieldOverrides must be an object.")
        for field, value in overrides.items():
            if field in PRINTING_FIELDS or field not in expected or value is None:
                _raise(f"{context} has an invalid FieldOverrides field: {field}")
        if not isinstance(reason, str) or not reason.strip():
            _raise(f"{context} Reason must be a non-empty string.")
        validated.append(copy.deepcopy(resolution))
    return validated


def load_resolutions(path):
    return _validate_resolutions(load_json_strict(path))


def _expected_matches(field, expected, current):
    if current is _MISSING:
        return expected is None
    if expected is None:
        return False
    if _is_text_field(field):
        return (
            isinstance(expected, str)
            and isinstance(current, str)
            and normalize_comparison_text(expected)
            == normalize_comparison_text(current)
        )
    return expected == current


def synchronize_cards(cards, resolutions):
    validated_cards = _validate_cards(cards)
    validated_resolutions = _validate_resolutions(resolutions)
    conflicts = find_conflicts(validated_cards)
    conflict_by_key = {
        conflict["CanonicalKey"]: conflict
        for conflict in conflicts
    }
    resolution_by_key = {
        resolution["CanonicalKey"]: resolution
        for resolution in validated_resolutions
    }
    raw_groups = _groups(validated_cards)
    issues = []

    for key in sorted(set(resolution_by_key) - set(conflict_by_key)):
        resolution = resolution_by_key[key]
        group = raw_groups.get(key, [])
        members_match = (
            [card["CardId"] for card in group] == resolution["Members"]
        )
        values_match = members_match and all(
            _expected_matches(
                field,
                resolution["FieldOverrides"].get(
                    field,
                    snapshots[resolution["AuthoritativeCardId"]],
                ),
                _raw(card, field),
            )
            for field, snapshots in resolution["ExpectedConflicts"].items()
            for card in group
        )
        if not values_match:
            issues.append(_issue(
                "Resolution is stale because the raw group no longer has "
                "the reviewed conflicts and did not converge exactly to "
                "the approved values.",
                key,
            ))

    for key, conflict in sorted(conflict_by_key.items()):
        resolution = resolution_by_key.get(key)
        if resolution is None:
            issues.append(_issue(
                "Conflict has no persistent resolution.",
                key,
                conflict,
            ))
            continue
        if resolution["Members"] != conflict["Members"]:
            issues.append(_issue(
                "Resolution Members are stale or incomplete.",
                key,
                conflict,
            ))
            continue
        current_fields = set(conflict["Fields"])
        expected_fields = set(resolution["ExpectedConflicts"])
        if current_fields != expected_fields:
            issues.append(_issue(
                "Resolution does not cover exactly the current conflict fields.",
                key,
                conflict,
            ))
            continue

        stale = False
        group_by_id = {
            card["CardId"]: card
            for card in raw_groups[key]
        }
        for field, snapshots in resolution["ExpectedConflicts"].items():
            for member, expected in snapshots.items():
                if not _expected_matches(
                    field,
                    expected,
                    _raw(group_by_id[member], field),
                ):
                    stale = True
                    break
            if stale:
                break
        if stale:
            issues.append(_issue(
                "Resolution ExpectedConflicts values are stale.",
                key,
                conflict,
            ))

    if issues:
        raise CardIdentityValidationError(issues)

    synchronized = copy.deepcopy(validated_cards)
    groups = _groups(synchronized)
    for key, resolution in resolution_by_key.items():
        group = groups[key]
        by_id = {card["CardId"]: card for card in group}
        authority = by_id[resolution["AuthoritativeCardId"]]
        shared = {
            field: copy.deepcopy(value)
            for field, value in authority.items()
            if field not in PRINTING_FIELDS
        }
        for card in group:
            for field in list(card):
                if field not in PRINTING_FIELDS:
                    del card[field]
            card.update(copy.deepcopy(shared))
            card.update(copy.deepcopy(resolution["FieldOverrides"]))

    synchronized.sort(key=lambda card: card["CardId"])
    remaining = find_conflicts(synchronized)
    if remaining:
        raise CardIdentityValidationError([
            _issue(
                "Synchronized group still contains gameplay conflicts.",
                conflict["CanonicalKey"],
                conflict,
            )
            for conflict in remaining
        ])
    return synchronized


def validate_catalog_pair(cloud_cards, unity_cards, resolutions):
    cloud = _validate_cards(cloud_cards)
    unity = _validate_cards(unity_cards)
    validated_resolutions = _validate_resolutions(resolutions)
    issues = []
    unity_url_owners = {}
    cloud_ids = [card["CardId"] for card in cloud]
    unity_ids = [card["CardId"] for card in unity]
    if cloud_ids != unity_ids:
        issues.append(_issue(
            "Cloud and Unity catalogs must have identical ordered CardIds."
        ))
    else:
        for cloud_card, unity_card in zip(cloud, unity):
            card_id = cloud_card["CardId"]
            cloud_url = cloud_card.get("ImageUrl")
            unity_url = unity_card.get("ImageUrl")
            if not isinstance(cloud_url, str) or not cloud_url.startswith(
                ("http://", "https://")
            ):
                issues.append(_issue(
                    f"Cloud card {card_id} has an invalid official ImageUrl."
                ))
            expected_unity_url = "images/" + make_safe_filename(card_id)
            if unity_url != expected_unity_url:
                issues.append(_issue(
                    f"Unity card {card_id} must use {expected_unity_url}."
                ))
            previous_owner = unity_url_owners.get(unity_url)
            if previous_owner is not None and previous_owner != card_id:
                issues.append(_issue(
                    "Unity ImageUrl collision between "
                    f"{previous_owner} and {card_id}: {unity_url}."
                ))
            else:
                unity_url_owners[unity_url] = card_id
            cloud_gameplay = {
                field: value
                for field, value in cloud_card.items()
                if field != "ImageUrl"
            }
            unity_gameplay = {
                field: value
                for field, value in unity_card.items()
                if field != "ImageUrl"
            }
            if cloud_gameplay != unity_gameplay:
                issues.append(_issue(
                    f"Cloud and Unity gameplay fields differ for {card_id}."
                ))

    for conflict in find_conflicts(cloud):
        issues.append(_issue(
            "Production catalog still contains gameplay conflicts.",
            conflict["CanonicalKey"],
            conflict,
        ))

    cloud_groups = _groups(cloud)
    for resolution in validated_resolutions:
        key = resolution["CanonicalKey"]
        group = cloud_groups.get(key, [])
        members = [card["CardId"] for card in group]
        if members != resolution["Members"]:
            issues.append(_issue(
                "Production members do not match the persistent resolution.",
                key,
            ))
            continue
        by_id = {card["CardId"]: card for card in group}
        authority = resolution["AuthoritativeCardId"]
        for field, snapshots in resolution["ExpectedConflicts"].items():
            target = resolution["FieldOverrides"].get(
                field,
                snapshots[authority],
            )
            for member in members:
                if not _expected_matches(field, target, _raw(by_id[member], field)):
                    issues.append(_issue(
                        f"Production field {field} does not match its resolution.",
                        key,
                    ))
                    break

    if issues:
        raise CardIdentityValidationError(issues)


def _catalog_json_bytes(cards):
    return (
        json.dumps(cards, ensure_ascii=False, indent=4) + "\n"
    ).encode("utf-8")


def _temporary_path(target, suffix):
    target = Path(target)
    target.parent.mkdir(parents=True, exist_ok=True)
    descriptor, name = tempfile.mkstemp(
        prefix=f".{target.name}.",
        suffix=suffix,
        dir=target.parent,
    )
    os.close(descriptor)
    return Path(name)


def replace_files_atomically(replacements):
    """Replace prepared files and restore every target if one replacement fails."""
    backups = {}
    replaced = []
    try:
        for target, prepared in replacements.items():
            target = Path(target)
            prepared = Path(prepared)
            target.parent.mkdir(parents=True, exist_ok=True)
            if target.exists():
                backup = _temporary_path(target, ".backup")
                shutil.copyfile(target, backup)
                backups[target] = backup
            os.replace(prepared, target)
            replaced.append(target)
    except Exception:
        for target in reversed(replaced):
            backup = backups.get(target)
            if backup is None:
                target.unlink(missing_ok=True)
            else:
                os.replace(backup, target)
        raise
    finally:
        for backup in backups.values():
            backup.unlink(missing_ok=True)


def replace_catalog_pair_atomically(
    cloud_cards,
    unity_cards,
    cloud_path,
    unity_path,
):
    cloud_target = Path(cloud_path)
    unity_target = Path(unity_path)
    if cloud_target.resolve() == unity_target.resolve():
        _raise("Cloud and Unity catalog paths must be different.")

    validate_catalog_pair(cloud_cards, unity_cards, [])
    cloud_temporary = _temporary_path(cloud_target, ".tmp")
    unity_temporary = _temporary_path(unity_target, ".tmp")
    try:
        cloud_temporary.write_bytes(_catalog_json_bytes(cloud_cards))
        unity_temporary.write_bytes(_catalog_json_bytes(unity_cards))
        reloaded_cloud = load_json_strict(cloud_temporary)
        reloaded_unity = load_json_strict(unity_temporary)
        validate_catalog_pair(reloaded_cloud, reloaded_unity, [])
        replace_files_atomically({
            cloud_target: cloud_temporary,
            unity_target: unity_temporary,
        })
    finally:
        cloud_temporary.unlink(missing_ok=True)
        unity_temporary.unlink(missing_ok=True)


def _sha256(path):
    target = Path(path)
    if not target.exists():
        return "<missing>"
    digest = hashlib.sha256()
    with target.open("rb") as source:
        for block in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def _unity_catalog(cloud_cards):
    unity_cards = copy.deepcopy(cloud_cards)
    for card in unity_cards:
        card["ImageUrl"] = "images/" + make_safe_filename(card["CardId"])
    return unity_cards


def _resolution_skeleton(conflict):
    return {
        "CanonicalKey": conflict["CanonicalKey"],
        "Members": conflict["Members"],
        "AuthoritativeCardId": "",
        "ExpectedConflicts": {
            field: {
                member: detail["Raw"]
                for member, detail in members.items()
            }
            for field, members in conflict["Fields"].items()
        },
        "FieldOverrides": {},
        "Reason": "",
    }


def format_conflict_report(issues):
    lines = ["卡牌身份冲突验证失败"]
    for issue in issues:
        key = issue.get("CanonicalKey", "<catalog>")
        lines.append("")
        lines.append(f"标准卡牌键: {key}")
        lines.append(f"原因: {issue.get('Reason', 'unknown')}")
        conflict = issue.get("Conflict")
        if not conflict:
            continue
        bt_candidates = []
        for member in conflict["Members"]:
            source = member.split("/", 1)[0]
            lines.append(f"- {member} (发行来源: {source})")
            if "BT" in source:
                bt_candidates.append(member)
        lines.append(
            "BT 候选: " + (", ".join(bt_candidates) or "无")
        )
        for field, members in conflict["Fields"].items():
            lines.append(f"冲突字段: {field}")
            for member, detail in members.items():
                lines.append(
                    f"  {member} Raw="
                    + json.dumps(detail["Raw"], ensure_ascii=False)
                )
                if "Normalized" in detail:
                    lines.append(
                        f"  {member} Normalized="
                        + json.dumps(detail["Normalized"], ensure_ascii=False)
                    )
        lines.append("决议骨架:")
        lines.append(json.dumps(
            _resolution_skeleton(conflict),
            ensure_ascii=False,
            indent=2,
        ))
    return "\n".join(lines) + "\n"


def _write_report(path, text):
    report_path = Path(path)
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(text, encoding="utf-8")


def _print_console_safely(text, stream=None):
    target = stream if stream is not None else sys.stdout
    encoding = getattr(target, "encoding", None) or "utf-8"
    printable = text.encode(
        encoding,
        errors="backslashreplace",
    ).decode(encoding)
    print(printable, file=target, end="")


def _parser():
    parser = argparse.ArgumentParser(description="Validate card identities.")
    commands = parser.add_subparsers(dest="command", required=True)
    scan = commands.add_parser("scan")
    scan.add_argument("--input", required=True)
    scan.add_argument("--resolutions", required=True)
    scan.add_argument("--report", required=True)
    pair = commands.add_parser("validate-pair")
    pair.add_argument("--cloud", required=True)
    pair.add_argument("--unity", required=True)
    pair.add_argument("--resolutions", required=True)
    synchronize = commands.add_parser("synchronize")
    synchronize.add_argument("--input", required=True)
    synchronize.add_argument("--resolutions", required=True)
    synchronize.add_argument("--cloud-output", required=True)
    synchronize.add_argument("--unity-output", required=True)
    return parser


def main(argv=None):
    arguments = _parser().parse_args(argv)
    try:
        resolutions = load_resolutions(arguments.resolutions)
        if arguments.command == "scan":
            cards = load_json_strict(arguments.input)
            try:
                synchronize_cards(cards, resolutions)
            except CardIdentityValidationError as error:
                report = format_conflict_report(error.issues)
                _write_report(arguments.report, report)
                _print_console_safely(report)
                return 1
            _write_report(arguments.report, "卡牌身份冲突验证通过。\n")
            print("Card identity scan passed.")
            return 0

        if arguments.command == "synchronize":
            cards = load_json_strict(arguments.input)
            cloud = synchronize_cards(cards, resolutions)
            unity = _unity_catalog(cloud)
            validate_catalog_pair(cloud, unity, resolutions)
            before = {
                "cloud": _sha256(arguments.cloud_output),
                "unity": _sha256(arguments.unity_output),
            }
            replace_catalog_pair_atomically(
                cloud,
                unity,
                arguments.cloud_output,
                arguments.unity_output,
            )
            after = {
                "cloud": _sha256(arguments.cloud_output),
                "unity": _sha256(arguments.unity_output),
            }
            print(
                "SHA-256 before: "
                f"cloud={before['cloud']} unity={before['unity']}"
            )
            print(
                "SHA-256 after: "
                f"cloud={after['cloud']} unity={after['unity']}"
            )
            return 0

        cloud = load_json_strict(arguments.cloud)
        unity = load_json_strict(arguments.unity)
        validate_catalog_pair(cloud, unity, resolutions)
        print("Card identity catalog validation passed.")
        return 0
    except CardIdentityValidationError as error:
        _print_console_safely(
            format_conflict_report(error.issues),
            stream=sys.stderr,
        )
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
