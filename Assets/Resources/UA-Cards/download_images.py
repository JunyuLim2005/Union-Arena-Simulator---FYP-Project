import copy
import json
import os
import time
from urllib.parse import urlparse

import requests
from card_identity import (
    CardIdentityValidationError,
    load_resolutions,
    make_safe_filename,
    replace_catalog_pair_atomically,
    synchronize_cards,
    validate_catalog_pair,
)


SCRIPT_DIRECTORY = os.path.dirname(
    os.path.abspath(__file__)
)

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


def is_parallel_art_url(image_url):
    path = urlparse(str(image_url or "")).path
    filename = os.path.basename(path)
    stem, _ = os.path.splitext(filename)
    return stem.lower().endswith("_p1")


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
            raise CardIdentityValidationError([{
                "Reason": f"Ambiguous duplicate CardId: {card_id}."
            }])

        if current_is_parallel and not candidate_is_parallel:
            selected[selected_index] = card

    return selected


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


def _unity_catalog(cloud_cards):
    unity_cards = copy.deepcopy(cloud_cards)
    for card in unity_cards:
        card["ImageUrl"] = (
            f"{IMAGE_DIRECTORY_NAME}/{make_safe_filename(card['CardId'])}"
        )
    return unity_cards


def build_catalog_pair(crawled_cards, resolutions_path=RESOLUTIONS_FILE):
    preferred = select_preferred_cards(crawled_cards)
    resolutions = load_resolutions(resolutions_path)
    cloud_cards = synchronize_cards(preferred, resolutions)
    unity_cards = _unity_catalog(cloud_cards)
    validate_catalog_pair(cloud_cards, unity_cards, resolutions)
    return cloud_cards, unity_cards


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
        cloud_cards, unity_cards = build_catalog_pair(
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
    download_images()

    print()
    print("Step 2: Generating Unity JSON...")
    generate_unity_json()


def print_menu():
    print("=" * 54)
    print("Union Arena - Card Image and Unity JSON Tool")
    print("=" * 54)
    print()
    print("[1] Generate ua_cards_unity.json only")
    print("[2] Download card images only")
    print("[3] Download images and generate Unity JSON")
    print()
    print(f"Input:  {INPUT_FILE}")
    print(f"Output: {OUTPUT_FILE}")
    print(f"Images: {IMAGE_DIRECTORY}")
    print()
    print("=" * 54)


def main():
    print_menu()

    choice = input(
        "Select an option (1 / 2 / 3): "
    ).strip()

    if choice == "1":
        generate_unity_json()

    elif choice == "2":
        download_images()

    elif choice == "3":
        run_all()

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
