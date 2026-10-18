import argparse
import hashlib
import json
import re
import sys
from pathlib import Path


INT32_MIN = -(2**31)
INT32_MAX = 2**31 - 1
INT64_MIN = -(2**63)
INT64_MAX = 2**63 - 1
MANIFEST_V1_KEYS = {
    "SchemaVersion",
    "ContentVersion",
    "Platform",
    "CatalogUrl",
    "CatalogHash",
    "TotalBytes",
    "Bundles",
}
MANIFEST_V2_KEYS = MANIFEST_V1_KEYS | {"PreviousContentVersion"}
BUNDLE_KEYS = {"Name", "Url", "SizeBytes", "Hash128", "Sha256"}


class ValidationError(ValueError):
    pass


def fail(message):
    raise ValidationError(message)


def strict_object(pairs):
    value = {}
    for name, item in pairs:
        if name in value:
            fail(f"contains duplicate JSON key {name}.")
        value[name] = item
    return value


def read_manifest(path, context):
    try:
        with path.open("r", encoding="utf-8-sig") as stream:
            value = json.load(
                stream,
                object_pairs_hook=strict_object,
                parse_constant=lambda token: fail(
                    f"contains invalid JSON number {token}."
                ),
            )
    except (OSError, UnicodeError, json.JSONDecodeError, ValidationError) as error:
        message = str(error)
        if isinstance(error, ValidationError) and message.startswith("contains "):
            fail(f"{context} {message}")
        fail(f"{context} is not valid strict JSON: {message}")
    if type(value) is not dict:
        fail(f"{context} must be an object.")
    return value


def assert_exact_keys(value, expected, context):
    if type(value) is not dict:
        fail(f"{context} must be an object.")
    for name in value:
        if name not in expected:
            fail(f"{context}.{name} is unknown.")
    for name in expected:
        if name not in value:
            fail(f"{context}.{name} is required.")


def required(value, name, context):
    if name not in value or value[name] is None:
        fail(f"{context}.{name} is required.")
    return value[name]


def require_string(value, name, context):
    item = required(value, name, context)
    if type(item) is not str or not item.strip():
        fail(f"{context}.{name} must be a non-empty string.")
    return item


def require_integer(value, name, context, minimum, maximum, kind):
    item = required(value, name, context)
    if type(item) is not int:
        fail(f"{context}.{name} must be an integer.")
    if not minimum <= item <= maximum:
        fail(f"{context}.{name} must be an {kind} integer.")
    return item


def assert_safe_file_name(name, context):
    invalid = '<>:"/\\|?*'
    if (
        not name.strip()
        or "/" in name
        or "\\" in name
        or ".." in name
        or name.endswith((".", " "))
        or any(ord(character) < 32 or character in invalid for character in name)
    ):
        fail(f"{context} must be a safe single file name.")
    base_name = name.split(".", 1)[0].upper()
    if base_name in {"CON", "PRN", "AUX", "NUL"} or re.fullmatch(
        r"(?:COM|LPT)[1-9¹²³]", base_name
    ):
        fail(f"{context} must be a safe single file name.")


def assert_release_url(url, asset_name, tag, repository, context):
    expected = (
        f"https://github.com/{repository}/releases/download/{tag}/{asset_name}"
    )
    if url != expected:
        fail(f"{context} must equal immutable release URL {expected}.")


def release_url_tag(url, asset_name, repository, context):
    prefix = f"https://github.com/{repository}/releases/download/"
    if not url.startswith(prefix):
        fail(f"{context} must use the configured immutable release repository.")
    remainder = url[len(prefix) :]
    pieces = remainder.split("/")
    if len(pieces) != 2 or pieces[1] != asset_name:
        fail(f"{context} must end with the exact bundle file name.")
    tag = pieces[0]
    if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9._-]*", tag) or tag.lower() == "latest":
        fail(f"{context} must contain a safe immutable release tag.")
    return tag


def sha256(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def catalog_hash(path):
    return bytes.fromhex(sha256(path))[:16].hex()


def validate_manifest(
    manifest,
    platform,
    root,
    tag,
    repository,
    verify_local_assets,
    previous_manifest=None,
):
    context = f"{platform} manifest"
    for name in manifest:
        if name not in MANIFEST_V2_KEYS:
            fail(f"{context}.{name} is unknown.")
    schema_version = require_integer(
        manifest, "SchemaVersion", context, INT32_MIN, INT32_MAX, "Int32"
    )
    if schema_version not in {1, 2}:
        fail(f"{context} SchemaVersion must be 1 or 2.")
    assert_exact_keys(
        manifest,
        MANIFEST_V1_KEYS if schema_version == 1 else MANIFEST_V2_KEYS,
        context,
    )
    if require_string(manifest, "ContentVersion", context) != tag:
        fail(f"{context} ContentVersion does not match -Tag.")
    if schema_version == 2:
        previous_version = require_string(
            manifest, "PreviousContentVersion", context
        )
        if previous_version == tag or not re.fullmatch(
            r"[A-Za-z0-9][A-Za-z0-9._-]*", previous_version
        ):
            fail(f"{context} PreviousContentVersion is invalid.")
        if previous_manifest is not None and previous_manifest.get(
            "ContentVersion"
        ) != previous_version:
            fail(f"{context} PreviousContentVersion does not match predecessor.")
    if require_string(manifest, "Platform", context) != platform:
        fail(f"{context} Platform is incorrect.")
    if platform == "WindowsPlayer":
        suffix = "windows"
    elif platform == "Android":
        suffix = "android"
    else:
        fail(f"Unsupported platform {platform}.")

    catalog_name = f"catalog-{suffix}.json"
    catalog_url = require_string(manifest, "CatalogUrl", context)
    assert_release_url(
        catalog_url, catalog_name, tag, repository, f"{platform} CatalogUrl"
    )
    expected_catalog_hash = require_string(manifest, "CatalogHash", context)
    if not re.fullmatch(r"[0-9a-f]{32}", expected_catalog_hash):
        fail(
            f"{context} CatalogHash is not 32 lowercase hexadecimal characters."
        )

    bundles = required(manifest, "Bundles", context)
    if type(bundles) is not list:
        fail(f"{context} Bundles must be an array.")
    names = set()
    previous_by_name = {
        bundle.get("Name"): bundle
        for bundle in (previous_manifest or {}).get("Bundles", [])
        if type(bundle) is dict
    }
    total = 0
    for index, bundle in enumerate(bundles):
        bundle_context = f"{context} Bundles[{index}]"
        assert_exact_keys(bundle, BUNDLE_KEYS, bundle_context)
        name = require_string(bundle, "Name", bundle_context)
        assert_safe_file_name(name, f"{platform} bundle Name")
        folded_name = name.casefold()
        if folded_name in names:
            fail(f"{context} contains duplicate bundle asset {name}.")
        names.add(folded_name)
        url = require_string(bundle, "Url", bundle_context)
        owner_tag = release_url_tag(
            url, name, repository, f"{platform} bundle Url"
        )
        hash128 = require_string(bundle, "Hash128", bundle_context)
        if not re.fullmatch(r"[0-9a-f]{32}", hash128):
            fail(f"{platform} bundle {name} Hash128 is invalid.")
        expected_sha256 = require_string(bundle, "Sha256", bundle_context)
        if not re.fullmatch(r"[0-9a-f]{64}", expected_sha256):
            fail(f"{platform} bundle {name} Sha256 is invalid.")
        size = require_integer(
            bundle,
            "SizeBytes",
            bundle_context,
            INT64_MIN,
            INT64_MAX,
            "Int64",
        )
        if size < 0:
            fail(f"{platform} bundle {name} SizeBytes is negative.")
        total += size
        if total > INT64_MAX:
            fail(f"{context} TotalBytes overflows Int64.")
        is_current = owner_tag == tag
        if schema_version == 1 and not is_current:
            fail(f"{platform} bundle Url must belong to ContentVersion.")
        if schema_version == 2 and not is_current and previous_manifest is not None:
            previous = previous_by_name.get(name)
            if previous is None or any(
                previous.get(field) != bundle.get(field)
                for field in BUNDLE_KEYS
            ):
                fail(f"Inherited bundle metadata changed: {name}")
        if verify_local_assets and is_current:
            path = root / name
            if not path.is_file():
                fail(f"{platform} bundle asset is missing: {name}")
            if path.stat().st_size != size:
                fail(f"{platform} bundle size does not match: {name}")
            if sha256(path) != expected_sha256:
                fail(f"{platform} bundle SHA-256 does not match: {name}")
        elif verify_local_assets and (root / name).exists():
            fail(f"Inherited bundle must not be copied locally: {name}")

    declared_total = require_integer(
        manifest,
        "TotalBytes",
        context,
        INT64_MIN,
        INT64_MAX,
        "Int64",
    )
    if total != declared_total:
        fail(f"{context} TotalBytes is not the sum of bundle sizes.")
    if verify_local_assets:
        catalog_path = root / catalog_name
        if not catalog_path.is_file():
            fail(f"{platform} catalog asset is missing: {catalog_name}")
        if catalog_hash(catalog_path) != expected_catalog_hash:
            fail(f"{platform} catalog bytes do not match CatalogHash.")


def parse_arguments():
    parser = argparse.ArgumentParser()
    parser.add_argument("--manifest", required=True, type=Path)
    parser.add_argument("--platform", required=True)
    parser.add_argument("--root", required=True, type=Path)
    parser.add_argument("--tag", required=True)
    parser.add_argument("--repository", required=True)
    parser.add_argument("--verify-local-assets", action="store_true")
    parser.add_argument("--previous-root", type=Path)
    return parser.parse_args()


def main():
    arguments = parse_arguments()
    context = (
        "Windows manifest"
        if arguments.platform == "WindowsPlayer"
        else "Android manifest"
    )
    manifest = read_manifest(arguments.manifest, context)
    previous_manifest = None
    if manifest.get("SchemaVersion") == 2:
        if arguments.previous_root is None:
            fail(f"{context} requires --previous-root for SchemaVersion 2.")
        suffix = "windows" if arguments.platform == "WindowsPlayer" else "android"
        previous_path = (
            arguments.previous_root / f"content-manifest-{suffix}.json"
        )
        previous_manifest = read_manifest(
            previous_path,
            f"previous {context}",
        )
        validate_manifest(
            previous_manifest,
            arguments.platform,
            arguments.previous_root,
            previous_manifest.get("ContentVersion"),
            arguments.repository,
            False,
        )
    validate_manifest(
        manifest,
        arguments.platform,
        arguments.root,
        arguments.tag,
        arguments.repository,
        arguments.verify_local_assets,
        previous_manifest,
    )


if __name__ == "__main__":
    try:
        main()
    except ValidationError as error:
        print(error, file=sys.stderr)
        raise SystemExit(1)
