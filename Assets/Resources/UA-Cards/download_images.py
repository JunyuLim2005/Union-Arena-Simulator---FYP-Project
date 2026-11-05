import copy
import hashlib
import json
import os
import queue
import re
import shutil
import subprocess
import sys
import tempfile
import threading
import time
from collections import deque
from dataclasses import dataclass, replace as dataclass_replace
from pathlib import Path
from urllib.parse import urlparse

import requests
from card_identity import (
    CardIdentityValidationError,
    load_json_strict,
    load_resolutions,
    make_safe_filename,
    replace_catalog_pair_atomically,
    replace_files_atomically,
    synchronize_cards,
    validate_catalog_pair,
)
## Copy $env:FYP_UNITY_EDITOR = "D:\Unity\6000.3.9f1\Editor\Unity.exe"

SCRIPT_DIRECTORY = os.path.dirname(
    os.path.abspath(__file__)
)
SCRIPT_DIRECTORY_PATH = Path(SCRIPT_DIRECTORY)

INPUT_FILE = os.path.join(
    SCRIPT_DIRECTORY,
    "ua_cards_cloud.json"
)

OUTPUT_FILE = os.path.join(
    SCRIPT_DIRECTORY,
    "ua_cards_unity.json"
)

RESOLUTIONS_FILE = os.path.abspath(os.path.join(
    SCRIPT_DIRECTORY,
    "..",
    "..",
    "CardContent",
    "Editor",
    "card-identity-resolutions.json",
))

IMAGE_DIRECTORY_NAME = "images"

IMAGE_DIRECTORY = os.path.join(
    SCRIPT_DIRECTORY,
    IMAGE_DIRECTORY_NAME
)

REQUEST_TIMEOUT = 20
REQUEST_DELAY = 0.5

PROJECT_ROOT = Path(__file__).resolve().parents[3]
REMOTE_IMAGE_DIRECTORY = (
    PROJECT_ROOT / "Assets" / "RemoteContent" / "UA-Cards" / "images"
)
REMOTE_DATA_FILE = (
    PROJECT_ROOT
    / "Assets"
    / "RemoteContent"
    / "UA-Cards"
    / "data"
    / "ua_cards_unity.json"
)
PUBLISH_SCRIPT = PROJECT_ROOT / "Tools" / "publish-card-content.ps1"
RUN_RECEIPT_ROOT = PROJECT_ROOT / "CardContentPublish" / ".runs"
REPOSITORY = "JunyuLim2005/FYP-CardContent"
SAFE_TAG = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]*$")
RECEIPT_PHASES = frozenset({"source-synced", "built", "validated"})
RECEIPT_KEYS = frozenset({
    "SchemaVersion",
    "Tag",
    "PreviousTag",
    "Phase",
    "ControlledHashes",
    "BaselineHashes",
    "PublishRootHashes",
})
CONTROLLED_GIT_PATHS = (
    "Assets/Resources/UA-Cards/ua_cards_cloud.json",
    "Assets/Resources/UA-Cards/ua_cards_unity.json",
    "Assets/AddressableAssetsData",
    "Assets/Resources/UA-Cards/ua_card_text_en.json",
    "Assets/RemoteContent/UA-Cards/data/ua_card_text_en.json",
)
ENGLISH_TEXT_FILE = SCRIPT_DIRECTORY_PATH / "ua_card_text_en.json"
REMOTE_ENGLISH_TEXT_FILE = REMOTE_DATA_FILE.with_name("ua_card_text_en.json")


@dataclass(frozen=True)
class ImageUpdate:
    card_id: str
    image_url: str
    target_path: Path
    reason: str


@dataclass(frozen=True)
class StagedImage:
    update: ImageUpdate
    staged_path: Path
    sha256: str


@dataclass(frozen=True)
class SourceUpdateReport:
    total_cards: int
    new_cards: int
    updated_cards: int
    retained_cards: int
    new_images: int
    changed_images: int
    unchanged_images: int
    synchronized_image_paths: tuple
    english_status: str = "unavailable"
    english_detail: str = "No English catalog"
    english_translations: int = 0


@dataclass(frozen=True)
class EnglishCatalogSelection:
    raw_bytes: object
    status: str
    detail: str
    translation_count: int


@dataclass(frozen=True)
class PublishReport:
    tag: str
    source_update: object
    built: bool
    validated: bool
    published: bool
    resumed_from: object = None

    def with_publication(self, published):
        return dataclass_replace(self, published=published)


@dataclass(frozen=True)
class ReleaseBaseline:
    tag: str
    root: Path
    schema_version: int
    hashes: dict


def is_parallel_art_url(image_url):
    path = urlparse(str(image_url or "")).path
    filename = os.path.basename(path)
    stem, _ = os.path.splitext(filename)
    return re.search(r"_p\d+$", stem, re.IGNORECASE) is not None


def is_placeholder_art_url(image_url):
    path = urlparse(str(image_url or "")).path
    return os.path.basename(path).casefold() == "comingsoon.png"


def is_action_point_card(card):
    return card.get("CardType") == "アクションポイント"


def select_preferred_cards(cards):
    selected = []
    selected_index_by_id = {}

    for card in cards:
        raw_card_id = card.get("CardId")
        card_id = (
            ""
            if raw_card_id is None
            else str(raw_card_id).strip()
        )

        if not card_id:
            selected.append(card)
            continue

        if card_id not in selected_index_by_id:
            selected_index_by_id[card_id] = len(selected)
            selected.append(card)
            continue

        selected_index = selected_index_by_id[card_id]
        current = selected[selected_index]
        current_is_parallel = is_parallel_art_url(
            current.get("ImageUrl", "")
        )
        candidate_is_parallel = is_parallel_art_url(
            card.get("ImageUrl", "")
        )

        if current_is_parallel == candidate_is_parallel:
            if is_action_point_card(current) and is_action_point_card(card):
                if (
                    is_placeholder_art_url(current.get("ImageUrl", ""))
                    and not is_placeholder_art_url(card.get("ImageUrl", ""))
                ):
                    selected[selected_index] = card
                continue
            raise CardIdentityValidationError([{
                "Reason": f"Ambiguous duplicate CardId: {card_id}."
            }])

        if current_is_parallel and not candidate_is_parallel:
            selected[selected_index] = card

    return selected


def merge_retained_cards(crawled_cards, previous_cards):
    previous_selected = (
        select_preferred_cards(previous_cards)
        if previous_cards
        else []
    )
    current = {
        card["CardId"]: copy.deepcopy(card)
        for card in select_preferred_cards(crawled_cards)
    }
    previous = {
        card["CardId"]: copy.deepcopy(card)
        for card in previous_selected
    }
    retained = sorted(set(previous) - set(current))
    merged = {**previous, **current}
    return [merged[card_id] for card_id in sorted(merged)], retained


def _require_http_image_url(card_id, image_url):
    parsed = urlparse(str(image_url or "").strip())
    if parsed.scheme not in {"http", "https"} or not parsed.netloc:
        raise ValueError(f"Invalid image URL for {card_id}: {image_url!r}")
    return parsed.geturl()


def plan_image_updates(
    previous_cards,
    current_cards,
    image_root,
    full_verify=False,
):
    previous_by_id = {
        card["CardId"]: card
        for card in select_preferred_cards(previous_cards)
    }
    updates = []
    root = Path(image_root)
    for card in select_preferred_cards(current_cards):
        card_id = str(card.get("CardId", "")).strip()
        image_url = _require_http_image_url(card_id, card.get("ImageUrl"))
        target = root / f"{make_safe_filename(card_id)}.png"
        previous = previous_by_id.get(card_id)
        if full_verify:
            reason = "full-verification"
        elif previous is None:
            reason = "new-card"
        elif str(previous.get("ImageUrl", "")).strip() != image_url:
            reason = "url-changed"
        elif not is_valid_image_file(target):
            reason = "missing-or-invalid"
        else:
            continue
        updates.append(ImageUpdate(card_id, image_url, target, reason))
    return updates


def _sha256_file(path):
    digest = hashlib.sha256()
    with Path(path).open("rb") as source:
        for chunk in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def stage_image_updates(updates, staging_root, session, progress=None):
    updates = list(updates)
    root = Path(staging_root)
    root.mkdir(parents=True, exist_ok=True)
    staged = []
    for index, update in enumerate(updates, start=1):
        staged_path = root / f"{make_safe_filename(update.card_id)}.png"
        download_single_image(session, update.image_url, str(staged_path))
        staged.append(StagedImage(
            update,
            staged_path,
            _sha256_file(staged_path),
        ))
        if progress is not None:
            progress(index, len(updates), update)
    return staged


def load_cloud_cards():
    if not os.path.exists(INPUT_FILE):
        raise FileNotFoundError(
            f"Cannot find input JSON:\n{INPUT_FILE}"
        )

    with open(
        INPUT_FILE,
        "r",
        encoding="utf-8-sig"
    ) as input_file:
        cards = json.load(input_file)

    if not isinstance(cards, list):
        raise ValueError(
            "ua_cards_cloud.json must contain a JSON array."
        )

    return cards


def is_valid_image_file(file_path):
    if not os.path.exists(file_path):
        return False

    if os.path.getsize(file_path) <= 0:
        return False

    try:
        with open(file_path, "rb") as image_file:
            header = image_file.read(16)

        is_png = header.startswith(b"\x89PNG\r\n\x1a\n")
        is_jpeg = header.startswith(b"\xff\xd8\xff")
        is_gif = (
            header.startswith(b"GIF87a")
            or header.startswith(b"GIF89a")
        )
        is_webp = (
            header.startswith(b"RIFF")
            and b"WEBP" in header
        )

        return is_png or is_jpeg or is_gif or is_webp

    except OSError:
        return False


def download_single_image(
    session,
    image_url,
    output_path
):
    response = session.get(
        image_url,
        timeout=REQUEST_TIMEOUT
    )
    response.raise_for_status()

    content_type = response.headers.get(
        "Content-Type",
        ""
    ).lower()

    if not content_type.startswith("image/"):
        raise ValueError(
            f"Response is not an image: {content_type}"
        )

    if not response.content:
        raise ValueError(
            "Downloaded image is empty."
        )

    temporary_path = output_path + ".download"

    try:
        with open(
            temporary_path,
            "wb"
        ) as image_file:
            image_file.write(response.content)

        if not is_valid_image_file(temporary_path):
            raise ValueError(
                "Downloaded file is not a valid image."
            )

        os.replace(
            temporary_path,
            output_path
        )

    finally:
        if os.path.exists(temporary_path):
            os.remove(temporary_path)


def download_images():
    cards = select_preferred_cards(load_cloud_cards())

    os.makedirs(
        IMAGE_DIRECTORY,
        exist_ok=True
    )

    session = requests.Session()
    session.headers.update({
        "User-Agent": (
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
            "AppleWebKit/537.36 (KHTML, like Gecko) "
            "Chrome/120.0.0.0 Safari/537.36"
        ),
        "Referer": (
            "https://www.unionarena-tcg.com/"
            "jp/cardlist/"
        )
    })

    total = len(cards)
    downloaded = 0
    skipped = 0
    failed = 0

    print()
    print(f"Preparing to download {total} images.")
    print(f"Image directory: {IMAGE_DIRECTORY}")
    print()

    for index, card in enumerate(
        cards,
        start=1
    ):
        card_id = str(
            card.get("CardId", "")
        ).strip()

        image_url = str(
            card.get("ImageUrl", "")
        ).strip()

        if (
            not image_url
            or image_url == "-"
            or not image_url.startswith(
                ("http://", "https://")
            )
        ):
            print(
                f"[{index}/{total}] "
                f"Skipped invalid URL: {card_id}"
            )
            skipped += 1
            continue

        safe_name = make_safe_filename(card_id)

        local_filename = (
            safe_name + ".png"
        )

        local_path = os.path.join(
            IMAGE_DIRECTORY,
            local_filename
        )

        if is_valid_image_file(local_path):
            skipped += 1
            continue

        print(
            f"[{index}/{total}] "
            f"Downloading: {card_id}"
        )

        try:
            download_single_image(
                session,
                image_url,
                local_path
            )

            downloaded += 1

        except (
            requests.RequestException,
            OSError,
            ValueError
        ) as error:
            print(f"  Failed: {error}")
            failed += 1

        time.sleep(REQUEST_DELAY)

    session.close()

    print()
    print("Image download finished.")
    print(f"Downloaded: {downloaded}")
    print(f"Skipped:    {skipped}")
    print(f"Failed:     {failed}")

    return failed == 0


def _catalog_bytes(cards):
    return (
        json.dumps(cards, ensure_ascii=False, indent=4) + "\n"
    ).encode("utf-8")


def _prepare_bytes(target, content):
    target = Path(target)
    target.parent.mkdir(parents=True, exist_ok=True)
    descriptor, name = tempfile.mkstemp(
        prefix=f".{target.name}.",
        suffix=".tmp",
        dir=target.parent,
    )
    os.close(descriptor)
    prepared = Path(name)
    prepared.write_bytes(content)
    return prepared


def commit_source_transaction(
    cloud_cards,
    unity_cards,
    staged_images,
    *,
    cloud_path=INPUT_FILE,
    unity_path=OUTPUT_FILE,
    mirror_path=REMOTE_DATA_FILE,
    previous_cards=None,
    retained_card_ids=(),
    english_bytes=None,
    english_path=None,
    english_mirror_path=None,
):
    validate_catalog_pair(cloud_cards, unity_cards, [])
    cloud_target = Path(cloud_path)
    unity_target = Path(unity_path)
    mirror_target = Path(mirror_path)
    targets = {path.resolve() for path in (cloud_target, unity_target, mirror_target)}
    if len(targets) != 3:
        raise ValueError("Cloud, Unity, and mirror paths must be different.")

    cloud_bytes = _catalog_bytes(cloud_cards)
    unity_bytes = _catalog_bytes(unity_cards)
    prepared = []
    try:
        cloud_temporary = _prepare_bytes(cloud_target, cloud_bytes)
        unity_temporary = _prepare_bytes(unity_target, unity_bytes)
        mirror_temporary = _prepare_bytes(mirror_target, unity_bytes)
        prepared.extend((cloud_temporary, unity_temporary, mirror_temporary))

        reloaded_cloud = load_json_strict(cloud_temporary)
        reloaded_unity = load_json_strict(unity_temporary)
        reloaded_mirror = load_json_strict(mirror_temporary)
        validate_catalog_pair(reloaded_cloud, reloaded_unity, [])
        validate_catalog_pair(reloaded_cloud, reloaded_mirror, [])
        if unity_temporary.read_bytes() != mirror_temporary.read_bytes():
            raise ValueError("RemoteContent mirror must equal the Unity catalog bytes.")

        replacements = {
            cloud_target: cloud_temporary,
            unity_target: unity_temporary,
            mirror_target: mirror_temporary,
        }
        if english_bytes is not None:
            from eva_en_crawler import validate_catalog
            for target in (Path(english_path or ENGLISH_TEXT_FILE),
                           Path(english_mirror_path or REMOTE_ENGLISH_TEXT_FILE)):
                if target.resolve() in targets:
                    raise ValueError("English targets must have distinct paths.")
                targets.add(target.resolve())
                temporary = _prepare_bytes(target, english_bytes)
                prepared.append(temporary)
                validate_catalog(load_json_strict(temporary), cloud_cards)
                replacements[target] = temporary
        new_images = 0
        changed_images = 0
        synchronized_paths = []
        for staged in staged_images:
            target = Path(staged.update.target_path)
            staged_path = Path(staged.staged_path)
            if target.suffix.lower() == ".meta":
                raise ValueError("Image transactions must not replace Unity .meta files.")
            if not is_valid_image_file(staged_path):
                raise ValueError(f"Invalid staged image: {staged_path}")
            actual_hash = _sha256_file(staged_path)
            if actual_hash != staged.sha256:
                raise ValueError(f"Staged image hash changed: {staged_path}")
            if target.exists() and _sha256_file(target) == actual_hash:
                continue
            if target.exists():
                changed_images += 1
            else:
                new_images += 1
            replacements[target] = staged_path
            synchronized_paths.append(target)

        replace_files_atomically(replacements)

        previous_by_id = {
            card["CardId"]: card
            for card in select_preferred_cards(previous_cards or [])
        }
        new_cards = sum(
            card["CardId"] not in previous_by_id
            for card in cloud_cards
        )
        updated_cards = sum(
            card["CardId"] in previous_by_id
            and card != previous_by_id[card["CardId"]]
            for card in cloud_cards
        )
        return SourceUpdateReport(
            total_cards=len(cloud_cards),
            new_cards=new_cards,
            updated_cards=updated_cards,
            retained_cards=len(tuple(retained_card_ids)),
            new_images=new_images,
            changed_images=changed_images,
            unchanged_images=max(
                0,
                len(cloud_cards) - new_images - changed_images,
            ),
            synchronized_image_paths=tuple(synchronized_paths),
        )
    finally:
        for temporary in prepared:
            temporary.unlink(missing_ok=True)


def validate_tag(tag):
    if not SAFE_TAG.fullmatch(tag or ""):
        raise ValueError("Tag must match the immutable release tag contract.")


def receipt_path(tag):
    validate_tag(tag)
    return RUN_RECEIPT_ROOT / f"{tag}.json"


def crawl_cache_path(tag):
    validate_tag(tag)
    return RUN_RECEIPT_ROOT / f"{tag}.crawl.json"


def english_crawl_cache_path(tag):
    validate_tag(tag)
    return RUN_RECEIPT_ROOT / f"{tag}.english-crawl.json"


def select_english_catalog(candidate, official_cards, error=None, *,
                           english_path=None, english_mirror_path=None):
    from eva_en_crawler import validate_catalog
    formal = Path(english_path or ENGLISH_TEXT_FILE)
    mirror = Path(english_mirror_path or REMOTE_ENGLISH_TEXT_FILE)
    # Validate controlled old content even when a fresh candidate is available.
    previous = None
    count = 0
    if formal.exists() or mirror.exists():
        if not formal.is_file() or not mirror.is_file() or formal.read_bytes() != mirror.read_bytes():
            raise ValueError("Existing English catalog mirror is missing or differs.")
        previous_catalog = validate_catalog(load_json_strict(formal), official_cards)
        previous = formal.read_bytes()
        count = len(previous_catalog['Translations'])
    detail = error or 'English candidate unavailable'
    if not error and candidate is not None and Path(candidate).is_file():
        try:
            catalog = validate_catalog(load_json_strict(candidate), official_cards)
            return EnglishCatalogSelection(Path(candidate).read_bytes(), 'updated',
                                           'EVA English crawl validated', len(catalog['Translations']))
        except (ValueError, OSError) as invalid:
            detail = str(invalid)
    return EnglishCatalogSelection(previous, 'retained' if previous is not None else 'unavailable',
                                   detail, count)


def _prepare_english_cache(tag, crawl_output, runner):
    output = english_crawl_cache_path(tag)
    if output.exists():
        return None
    try:
        _run_visible_command(runner, [sys.executable,
            str(SCRIPT_DIRECTORY_PATH / 'eva_en_crawler.py'),
            '--official-catalog', str(crawl_output), '--output', str(output)],
            'English EVA crawl', env=_python_child_environment(), heartbeat_label='English crawler')
    except RuntimeError as error:
        return str(error)
    return None


def baseline_path(tag):
    validate_tag(tag)
    return RUN_RECEIPT_ROOT / f"{tag}.baseline"


def _validate_crawl_cache(path):
    try:
        cards = load_json_strict(path)
    except ValueError as error:
        raise ValueError(f"Crawl cache is invalid: {error}") from error
    if not isinstance(cards, list) or not cards:
        raise ValueError("Crawl cache must be a non-empty JSON array.")
    for index, card in enumerate(cards):
        if not isinstance(card, dict):
            raise ValueError(f"Crawl cache card {index} must be an object.")
        for field in ("CardId", "ImageUrl"):
            value = card.get(field)
            if not isinstance(value, str) or not value.strip():
                raise ValueError(
                    f"Crawl cache card {index} has invalid {field}."
                )
    return Path(path)


def _project_relative(path):
    root = PROJECT_ROOT.resolve()
    resolved = Path(path).resolve()
    try:
        relative = resolved.relative_to(root)
    except ValueError as error:
        raise ValueError(f"Receipt path escapes the project: {path}") from error
    return relative.as_posix()


def _path_from_receipt_key(key):
    if not isinstance(key, str) or not key or "\\" in key:
        raise ValueError("Receipt paths must be non-empty project-relative POSIX paths.")
    candidate = Path(key)
    if candidate.is_absolute() or ".." in candidate.parts:
        raise ValueError(f"Unsafe receipt path: {key}")
    path = (PROJECT_ROOT / candidate).resolve()
    _project_relative(path)
    return path


def _hash_or_missing(path):
    path = Path(path)
    return _sha256_file(path) if path.is_file() else "<missing>"


def _tree_hashes(root):
    root = Path(root)
    if not root.exists():
        return {}
    return {
        _project_relative(path): _sha256_file(path)
        for path in sorted(item for item in root.rglob("*") if item.is_file())
    }


def _collect_controlled_hashes(image_paths):
    paths = {
        Path(INPUT_FILE),
        Path(OUTPUT_FILE),
        Path(REMOTE_DATA_FILE),
        Path(ENGLISH_TEXT_FILE),
        Path(REMOTE_ENGLISH_TEXT_FILE),
        *(Path(path) for path in image_paths),
    }
    addressables = PROJECT_ROOT / "Assets" / "AddressableAssetsData"
    if addressables.exists():
        paths.update(path for path in addressables.rglob("*") if path.is_file())
    return {
        _project_relative(path): _hash_or_missing(path)
        for path in sorted(paths, key=lambda item: str(item).casefold())
    }


def _validate_hash_map(value, context):
    if not isinstance(value, dict):
        raise ValueError(f"{context} must be an object.")
    validated = {}
    for key, digest in value.items():
        _path_from_receipt_key(key)
        if not isinstance(digest, str) or (
            digest != "<missing>"
            and not re.fullmatch(r"[0-9a-f]{64}", digest)
        ):
            raise ValueError(f"{context} has an invalid SHA-256 value for {key}.")
        validated[key] = digest
    return validated


def _receipt_document(
    tag,
    previous_tag,
    phase,
    controlled_hashes,
    baseline_hashes,
    publish_root_hashes,
):
    validate_tag(tag)
    validate_tag(previous_tag)
    if phase not in RECEIPT_PHASES:
        raise ValueError(f"Unknown receipt phase: {phase}")
    return {
        "SchemaVersion": 2,
        "Tag": tag,
        "PreviousTag": previous_tag,
        "Phase": phase,
        "ControlledHashes": _validate_hash_map(
            controlled_hashes,
            "ControlledHashes",
        ),
        "BaselineHashes": _validate_hash_map(
            baseline_hashes,
            "BaselineHashes",
        ),
        "PublishRootHashes": _validate_hash_map(
            publish_root_hashes,
            "PublishRootHashes",
        ),
    }


def _write_receipt(
    tag,
    previous_tag,
    phase,
    controlled_hashes,
    baseline_hashes,
    publish_root_hashes,
):
    document = _receipt_document(
        tag,
        previous_tag,
        phase,
        controlled_hashes,
        baseline_hashes,
        publish_root_hashes,
    )
    target = receipt_path(tag)
    prepared = _prepare_bytes(target, _catalog_bytes(document))
    try:
        os.replace(prepared, target)
    finally:
        prepared.unlink(missing_ok=True)
    return document


def _load_receipt(tag):
    path = receipt_path(tag)
    if not path.exists():
        return None
    document = load_json_strict(path)
    if not isinstance(document, dict) or set(document) != RECEIPT_KEYS:
        raise ValueError("Run receipt has unknown or missing fields.")
    if type(document["SchemaVersion"]) is not int or document["SchemaVersion"] != 2:
        raise ValueError("Run receipt schema is unsupported.")
    if document["Tag"] != tag:
        raise ValueError("Run receipt tag does not match.")
    return _receipt_document(
        tag,
        document["PreviousTag"],
        document["Phase"],
        document["ControlledHashes"],
        document["BaselineHashes"],
        document["PublishRootHashes"],
    )


def _verify_english_hashes(receipt):
    required_english = (_project_relative(ENGLISH_TEXT_FILE), _project_relative(REMOTE_ENGLISH_TEXT_FILE))
    if not set(required_english).issubset(receipt['ControlledHashes']):
        raise RuntimeError('Run receipt predates English hash tracking; start a new unpublished tag.')
    for key in required_english:
        if _hash_or_missing(_path_from_receipt_key(key)) != receipt['ControlledHashes'][key]:
            raise RuntimeError(f'English source hash mismatch: {key}')


def _verify_receipt(receipt):
    _verify_english_hashes(receipt)
    for key, expected in receipt["ControlledHashes"].items():
        if _hash_or_missing(_path_from_receipt_key(key)) != expected:
            raise RuntimeError(f"Run receipt hash mismatch: {key}")

    for key, expected in receipt["BaselineHashes"].items():
        if _hash_or_missing(_path_from_receipt_key(key)) != expected:
            raise RuntimeError(f"Run receipt baseline hash mismatch: {key}")
    if _tree_hashes(baseline_path(receipt["Tag"])) != receipt["BaselineHashes"]:
        raise RuntimeError("Run receipt baseline hash mismatch: baseline changed.")

    addressables_prefix = "Assets/AddressableAssetsData/"
    recorded_addressables = {
        key: value
        for key, value in receipt["ControlledHashes"].items()
        if key.startswith(addressables_prefix)
    }
    current_addressables = _tree_hashes(
        PROJECT_ROOT / "Assets" / "AddressableAssetsData"
    )
    if recorded_addressables != current_addressables:
        raise RuntimeError("Run receipt hash mismatch: AddressableAssetsData changed.")

    if receipt["Phase"] == "source-synced":
        if receipt["PublishRootHashes"]:
            raise ValueError("A source-synced receipt cannot contain publish files.")
        return

    publish_root = PROJECT_ROOT / "CardContentPublish" / receipt["Tag"]
    if _tree_hashes(publish_root) != receipt["PublishRootHashes"]:
        raise RuntimeError("Run receipt hash mismatch: publish output changed.")


def _run_command(command_runner, arguments, phase):
    result = command_runner(
        arguments,
        check=False,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        cwd=str(PROJECT_ROOT),
        shell=False,
    )
    if result.returncode != 0:
        detail = (result.stderr or result.stdout or "unknown error").strip()
        raise RuntimeError(f"{phase} failed ({result.returncode}): {detail}")
    return result


def _read_release_manifest(path, expected_platform, expected_tag=None):
    document = load_json_strict(path)
    if not isinstance(document, dict):
        raise ValueError(f"Release manifest must be an object: {path}")
    schema = document.get("SchemaVersion")
    if type(schema) is not int or schema not in {1, 2}:
        raise ValueError(f"Release manifest schema is unsupported: {path}")
    expected_fields = {
        "SchemaVersion",
        "ContentVersion",
        "Platform",
        "CatalogUrl",
        "CatalogHash",
        "TotalBytes",
        "Bundles",
    }
    if schema == 2:
        expected_fields.add("PreviousContentVersion")
    if set(document) != expected_fields:
        raise ValueError(f"Release manifest has unknown or missing fields: {path}")
    version = document.get("ContentVersion")
    validate_tag(version)
    if expected_tag is not None and version != expected_tag:
        raise ValueError(
            f"Release manifest content version mismatch: {path}"
        )
    if document.get("Platform") != expected_platform:
        raise ValueError(f"Release manifest platform mismatch: {path}")
    if not isinstance(document.get("Bundles"), list):
        raise ValueError(f"Release manifest Bundles must be an array: {path}")
    return document


def _validate_release_baseline(root, expected_tag):
    root = Path(root)
    windows_path = root / "content-manifest-windows.json"
    android_path = root / "content-manifest-android.json"
    if not windows_path.is_file() or not android_path.is_file():
        raise ValueError("Release baseline is missing a platform manifest.")
    windows = _read_release_manifest(
        windows_path,
        "WindowsPlayer",
        expected_tag,
    )
    android = _read_release_manifest(
        android_path,
        "Android",
        expected_tag,
    )
    if windows["SchemaVersion"] != android["SchemaVersion"]:
        raise ValueError("Release baseline platform schemas do not match.")
    schema = windows["SchemaVersion"]
    expected_names = {
        "content-manifest-windows.json",
        "content-manifest-android.json",
    }
    if schema == 2:
        expected_names.update({
            "addressables-content-state-windows.bin",
            "addressables-content-state-android.bin",
        })
    actual_names = {
        path.name
        for path in root.iterdir()
        if path.is_file()
    }
    if actual_names != expected_names:
        raise ValueError("Release baseline has missing or unexpected files.")
    return ReleaseBaseline(
        tag=expected_tag,
        root=root,
        schema_version=schema,
        hashes=_tree_hashes(root),
    )


def _prepare_release_baseline(tag, command_runner, expected_previous_tag=None):
    validate_tag(tag)
    RUN_RECEIPT_ROOT.mkdir(parents=True, exist_ok=True)
    target = baseline_path(tag)
    if expected_previous_tag is not None:
        return _validate_release_baseline(target, expected_previous_tag)

    latest = _run_command(
        command_runner,
        [
            "gh",
            "api",
            f"repos/{REPOSITORY}/releases/latest",
            "--jq",
            ".tag_name",
        ],
        "latest release lookup",
    )
    previous_tag = latest.stdout.strip()
    validate_tag(previous_tag)
    if previous_tag == tag:
        raise ValueError("Candidate tag must differ from the latest release tag.")
    if target.exists():
        return _validate_release_baseline(target, previous_tag)

    temporary = Path(tempfile.mkdtemp(
        prefix=f"{tag}.baseline-",
        dir=RUN_RECEIPT_ROOT,
    ))
    try:
        for name in (
            "content-manifest-windows.json",
            "content-manifest-android.json",
        ):
            _run_command(
                command_runner,
                [
                    "gh",
                    "release",
                    "download",
                    previous_tag,
                    "--repo",
                    REPOSITORY,
                    "--pattern",
                    name,
                    "--dir",
                    str(temporary),
                ],
                f"download predecessor {name}",
            )
        preliminary = _validate_release_baseline_manifests(
            temporary,
            previous_tag,
        )
        if preliminary == 2:
            for name in (
                "addressables-content-state-windows.bin",
                "addressables-content-state-android.bin",
            ):
                _run_command(
                    command_runner,
                    [
                        "gh",
                        "release",
                        "download",
                        previous_tag,
                        "--repo",
                        REPOSITORY,
                        "--pattern",
                        name,
                        "--dir",
                        str(temporary),
                    ],
                    f"download predecessor {name}",
                )
        baseline = _validate_release_baseline(temporary, previous_tag)
        os.replace(temporary, target)
        return dataclass_replace(baseline, root=target, hashes=_tree_hashes(target))
    finally:
        if temporary.exists():
            shutil.rmtree(temporary)


def _validate_release_baseline_manifests(root, expected_tag):
    windows = _read_release_manifest(
        Path(root) / "content-manifest-windows.json",
        "WindowsPlayer",
        expected_tag,
    )
    android = _read_release_manifest(
        Path(root) / "content-manifest-android.json",
        "Android",
        expected_tag,
    )
    if windows["SchemaVersion"] != android["SchemaVersion"]:
        raise ValueError("Release baseline platform schemas do not match.")
    return windows["SchemaVersion"]


def _python_child_environment():
    environment = os.environ.copy()
    environment.update({
        "PYTHONIOENCODING": "utf-8",
        "PYTHONUTF8": "1",
        "PYTHONUNBUFFERED": "1",
        "FYP_PYTHON": sys.executable,
    })
    return environment


def _stream_command(
    arguments,
    *,
    cwd,
    env=None,
    heartbeat_label=None,
    heartbeat_seconds=30,
    tee_path=None,
    display_line=None,
    **_,
):
    process = subprocess.Popen(
        arguments,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
        encoding="utf-8",
        errors="replace",
        bufsize=1,
        cwd=str(cwd),
        shell=False,
        env=env,
    )
    messages = queue.Queue()
    tail = deque(maxlen=40)

    def read_lines():
        try:
            for line in process.stdout:
                messages.put(line)
        finally:
            messages.put(None)

    reader = threading.Thread(target=read_lines, daemon=True)
    reader.start()
    log = None
    try:
        if tee_path is not None:
            log_path = Path(tee_path)
            log_path.parent.mkdir(parents=True, exist_ok=True)
            log = log_path.open("w", encoding="utf-8", newline="")
        while True:
            try:
                line = messages.get(timeout=heartbeat_seconds)
            except queue.Empty:
                if heartbeat_label:
                    print(f"  {heartbeat_label} still running...", flush=True)
                continue
            if line is None:
                break
            tail.append(line)
            if log is not None:
                log.write(line)
                log.flush()
            if display_line is None or display_line(line):
                print(line, end="", flush=True)
    except KeyboardInterrupt:
        process.terminate()
        try:
            process.wait(timeout=5)
        except subprocess.TimeoutExpired:
            process.kill()
        raise
    finally:
        if log is not None:
            log.close()
        close_stdout = getattr(process.stdout, "close", None)
        if close_stdout is not None:
            close_stdout()
    return subprocess.CompletedProcess(
        arguments,
        process.wait(),
        "".join(tail),
        "",
    )


def _run_visible_command(runner, arguments, phase, **runner_options):
    result = runner(
        arguments,
        cwd=PROJECT_ROOT,
        **runner_options,
    )
    if result.returncode != 0:
        detail = (result.stderr or result.stdout or "unknown error").strip()
        raise RuntimeError(f"{phase} failed ({result.returncode}): {detail}")
    return result


def _print_phase(number, message):
    print()
    print(f"[{number}/7] {message}", flush=True)


def _preflight_publish(tag, command_runner):
    validate_tag(tag)
    unity_executable = os.environ.get("FYP_UNITY_EDITOR", "").strip()
    if not unity_executable or not Path(unity_executable).is_file():
        raise RuntimeError("FYP_UNITY_EDITOR must point to an existing Unity executable.")
    if not Path(PUBLISH_SCRIPT).is_file():
        raise RuntimeError(f"Publishing script does not exist: {PUBLISH_SCRIPT}")
    if not (SCRIPT_DIRECTORY_PATH / "ua-crawler.py").is_file():
        raise RuntimeError("Crawler script does not exist.")

    _run_command(command_runner, ["gh", "auth", "status"], "gh auth status")
    release_lookup = command_runner(
        [
            "gh",
            "api",
            f"repos/{REPOSITORY}/releases/tags/{tag}",
        ],
        check=False,
        capture_output=True,
        text=True,
        cwd=str(PROJECT_ROOT),
        shell=False,
    )
    if release_lookup.returncode == 0:
        raise ValueError(f"GitHub Release tag already exists: {tag}")
    lookup_text = f"{release_lookup.stdout}\n{release_lookup.stderr}"
    if "404" not in lookup_text:
        raise RuntimeError(
            "Remote release lookup failed without a confirmed HTTP 404: "
            f"{lookup_text.strip()}"
        )

    receipt = _load_receipt(tag)
    publish_root = PROJECT_ROOT / "CardContentPublish" / tag
    if receipt is None and publish_root.exists() and any(publish_root.iterdir()):
        raise RuntimeError(
            "Unrecognized local publish output exists for this tag."
        )
    status = _run_command(
        command_runner,
        ["git", "status", "--porcelain", "--", *CONTROLLED_GIT_PATHS],
        "controlled git status",
    )
    if status.stdout.strip() and receipt is None:
        raise RuntimeError(
            "Unrecognized controlled card-content changes are present:\n"
            + status.stdout.strip()
        )
    if receipt is not None:
        _verify_receipt(receipt)
    return unity_executable, receipt


def _perform_source_sync(crawl_output, full_image_verification, english_output=None, english_error=None):
    crawled_cards = load_json_strict(crawl_output)
    previous_cards = load_cloud_cards()
    cloud_cards, unity_cards, retained = build_catalog_pair(
        crawled_cards,
        previous_cards=previous_cards,
    )
    english = select_english_catalog(english_output, cloud_cards, english_error)
    print(f"English translations: {english.status} ({english.detail})", flush=True)
    updates = plan_image_updates(
        previous_cards,
        cloud_cards,
        REMOTE_IMAGE_DIRECTORY,
        full_verify=full_image_verification,
    )
    session = requests.Session()
    session.headers.update({
        "User-Agent": (
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
            "AppleWebKit/537.36 (KHTML, like Gecko) "
            "Chrome/120.0.0.0 Safari/537.36"
        ),
        "Referer": "https://www.unionarena-tcg.com/jp/cardlist/",
    })
    try:
        with tempfile.TemporaryDirectory(
            prefix="images-",
            dir=RUN_RECEIPT_ROOT,
        ) as staging_root:
            staged = stage_image_updates(
                updates,
                staging_root,
                session,
                progress=lambda index, total, update: print(
                    f"Image {index}/{total}: "
                    f"{update.card_id} ({update.reason})",
                    flush=True,
                ),
            )
            report = commit_source_transaction(
                cloud_cards,
                unity_cards,
                staged,
                previous_cards=previous_cards,
                retained_card_ids=retained,
                english_bytes=english.raw_bytes,
            )
            return dataclass_replace(report, english_status=english.status,
                                     english_detail=english.detail,
                                     english_translations=english.translation_count)
    finally:
        session.close()


def _image_paths_from_receipt(receipt):
    prefix = "Assets/RemoteContent/UA-Cards/images/"
    return [
        _path_from_receipt_key(key)
        for key in receipt["ControlledHashes"]
        if key.startswith(prefix)
    ]


def _publisher_command(tag, baseline_root, validate_only):
    command = [
        "powershell.exe",
        "-NoProfile",
        "-ExecutionPolicy",
        "Bypass",
        "-File",
        str(PUBLISH_SCRIPT),
        "-Tag",
        tag,
        "-Repository",
        REPOSITORY,
        "-PublishRoot",
        str(PROJECT_ROOT / "CardContentPublish" / tag),
        "-PreviousRoot",
        str(baseline_root),
    ]
    if validate_only:
        command.append("-ValidateOnly")
    return command


def run_publish_pipeline(
    tag,
    full_image_verification=False,
    *,
    command_runner=subprocess.run,
    visible_command_runner=None,
    input_func=input,
):
    if visible_command_runner is None:
        visible_command_runner = (
            _stream_command
            if command_runner is subprocess.run
            else command_runner
        )

    _print_phase(1, "Publishing preflight")
    unity_executable, receipt = _preflight_publish(tag, command_runner)
    baseline = _prepare_release_baseline(
        tag,
        command_runner,
        receipt["PreviousTag"] if receipt else None,
    )
    resumed_from = receipt["Phase"] if receipt else None
    source_report = None

    if receipt is None:
        RUN_RECEIPT_ROOT.mkdir(parents=True, exist_ok=True)
        crawl_output = crawl_cache_path(tag)
        if crawl_output.exists():
            _print_phase(2, "Reusing completed crawl cache")
        else:
            _print_phase(2, "Crawling all official titles")
            _run_visible_command(
                visible_command_runner,
                [
                    sys.executable,
                    str(SCRIPT_DIRECTORY_PATH / "ua-crawler.py"),
                    "--output",
                    str(crawl_output),
                ],
                "crawl",
                env=_python_child_environment(),
                heartbeat_label="Crawler",
            )
        _validate_crawl_cache(crawl_output)
        english_error = _prepare_english_cache(tag, crawl_output, visible_command_runner)
        english_output = english_crawl_cache_path(tag)
        _print_phase(3, "Aligning catalogs and synchronizing images")
        source_report = _perform_source_sync(
            crawl_output,
            full_image_verification,
            english_output if english_output.exists() else None,
            english_error,
        )
        receipt = _write_receipt(
            tag,
            baseline.tag,
            "source-synced",
            _collect_controlled_hashes(
                source_report.synchronized_image_paths
            ),
            baseline.hashes,
            {},
        )
        crawl_output.unlink()
        english_output.unlink(missing_ok=True)

    if receipt["Phase"] == "source-synced":
        _print_phase(4, "Starting Windows and Android Addressables build")
        _run_visible_command(
            visible_command_runner,
            [
                unity_executable,
                "-batchmode",
                "-quit",
                "-projectPath",
                str(PROJECT_ROOT),
                "-executeMethod",
                "FYP.CardContent.Editor.CardContentPublisher.BuildAll",
                "-cardContentTag",
                tag,
                "-cardContentBaselineRoot",
                str(baseline.root),
                "-logFile",
                "-",
            ],
            "Unity BuildAll",
            heartbeat_label="Unity Addressables build",
            tee_path=PROJECT_ROOT / "Logs" / f"card-content-{tag}.log",
            display_line=lambda line: "[CardContentProgress]" in line,
        )
        publish_root = PROJECT_ROOT / "CardContentPublish" / tag
        _verify_english_hashes(receipt)
        receipt = _write_receipt(
            tag,
            baseline.tag,
            "built",
            _collect_controlled_hashes(_image_paths_from_receipt(receipt)),
            baseline.hashes,
            _tree_hashes(publish_root),
        )

    if receipt["Phase"] == "built":
        _print_phase(6, "Validating the local release payload")
        _run_visible_command(
            visible_command_runner,
            _publisher_command(tag, baseline.root, True),
            "payload validation",
            env=_python_child_environment(),
            heartbeat_label="Payload validation",
        )
        _verify_english_hashes(receipt)
        receipt = _write_receipt(
            tag,
            baseline.tag,
            "validated",
            receipt["ControlledHashes"],
            baseline.hashes,
            _tree_hashes(PROJECT_ROOT / "CardContentPublish" / tag),
        )

    report = PublishReport(
        tag=tag,
        source_update=source_report,
        built=True,
        validated=True,
        published=False,
        resumed_from=resumed_from,
    )
    print()
    print(f"Validated card-content release: {tag}")
    if source_report is not None:
        print(f"English translations: {source_report.english_status} ({source_report.english_detail})")
        print(
            "Cards "
            f"total={source_report.total_cards}, "
            f"new={source_report.new_cards}, "
            f"updated={source_report.updated_cards}, "
            f"retained={source_report.retained_cards}"
        )
        print(
            "Images "
            f"new={source_report.new_images}, "
            f"changed={source_report.changed_images}, "
            f"unchanged={source_report.unchanged_images}"
        )
    else:
        status = 'retained' if Path(ENGLISH_TEXT_FILE).is_file() else 'unavailable'
        print(f'English translations: {status} (resumed source with verified English hashes)')
    print("Windows and Android payload validation: passed")

    _print_phase(7, "Awaiting publication confirmation")
    confirmation = input_func(
        "Type uppercase PUBLISH to create the immutable GitHub Release: "
    )
    if confirmation != "PUBLISH":
        print("Publication cancelled; validated local payload retained.")
        return report.with_publication(False)

    _verify_english_hashes(receipt)
    _run_visible_command(
        visible_command_runner,
        _publisher_command(tag, baseline.root, False),
        "publication",
        env=_python_child_environment(),
        heartbeat_label="Publication",
    )
    shutil.rmtree(baseline.root)
    receipt_path(tag).unlink(missing_ok=True)
    return report.with_publication(True)


def _unity_catalog(cloud_cards):
    unity_cards = copy.deepcopy(cloud_cards)
    for card in unity_cards:
        card["ImageUrl"] = (
            f"{IMAGE_DIRECTORY_NAME}/{make_safe_filename(card['CardId'])}"
        )
    return unity_cards


def build_catalog_pair(
    crawled_cards,
    resolutions_path=RESOLUTIONS_FILE,
    previous_cards=None,
):
    merged, retained = merge_retained_cards(
        crawled_cards,
        previous_cards or [],
    )
    resolutions = load_resolutions(resolutions_path)
    cloud_cards = synchronize_cards(merged, resolutions)
    unity_cards = _unity_catalog(cloud_cards)
    validate_catalog_pair(cloud_cards, unity_cards, resolutions)
    return cloud_cards, unity_cards, retained


def generate_unity_json(
    crawled_cards=None,
    resolutions_path=RESOLUTIONS_FILE,
    cloud_path=INPUT_FILE,
    unity_path=OUTPUT_FILE,
):
    if crawled_cards is None:
        resolutions = load_resolutions(resolutions_path)
        cloud_cards = select_preferred_cards(load_cloud_cards())
        unity_cards = _unity_catalog(cloud_cards)
        validate_catalog_pair(cloud_cards, unity_cards, resolutions)
    else:
        cloud_cards, unity_cards, _ = build_catalog_pair(
            crawled_cards,
            resolutions_path,
        )

    replace_catalog_pair_atomically(
        cloud_cards,
        unity_cards,
        cloud_path,
        unity_path,
    )

    print()
    print("Cloud and Unity JSON generated.")
    print(f"Cards:  {len(cloud_cards)}")
    print(f"Cloud:  {cloud_path}")
    print(f"Unity:  {unity_path}")

    if unity_cards:
        print(
            "Example ImageUrl: "
            f"{unity_cards[0].get('ImageUrl', '-')}"
        )
    return cloud_cards, unity_cards


def run_all():
    print()
    print("Step 1: Downloading card images...")
    if not download_images():
        print("Image download failed; Unity JSON was not regenerated.")
        return False

    print()
    print("Step 2: Generating Unity JSON...")
    generate_unity_json()
    return True


def print_menu():
    print("=" * 54)
    print("Union Arena - Card Image and Unity JSON Tool")
    print("=" * 54)
    print()
    print("[1] Generate ua_cards_unity.json only")
    print("[2] Download card images only")
    print("[3] Download images and generate Unity JSON")
    print("[4] Complete crawl, sync, build, and publish")
    print("[5] Full image verification, then build and publish")
    print()
    print(f"Input:  {INPUT_FILE}")
    print(f"Output: {OUTPUT_FILE}")
    print(f"Images: {IMAGE_DIRECTORY}")
    print()
    print("=" * 54)


def main():
    print_menu()

    choice = input(
        "Select an option (1 / 2 / 3 / 4 / 5): "
    ).strip()

    if choice == "1":
        generate_unity_json()

    elif choice == "2":
        download_images()

    elif choice == "3":
        run_all()

    elif choice in {"4", "5"}:
        tag = input("Enter a new immutable release tag: ").strip()
        run_publish_pipeline(tag, choice == "5")

    else:
        print("Invalid option.")
        return

    print()
    print("Operation completed.")


if __name__ == "__main__":
    try:
        main()

    except FileNotFoundError as error:
        print()
        print("Input file error:")
        print(error)

    except json.JSONDecodeError as error:
        print()
        print("Invalid JSON:")
        print(error)

    except KeyboardInterrupt:
        print()
        print("Operation cancelled by user.")

    except Exception as error:
        print()
        print(f"Unexpected error: {error}")
