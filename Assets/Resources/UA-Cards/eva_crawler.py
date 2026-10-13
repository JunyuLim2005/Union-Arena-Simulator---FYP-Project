import argparse
import importlib.util
import os
import time
from pathlib import Path

from card_identity import (
    CardIdentityValidationError,
    load_json_strict,
    synchronize_cards,
)


TARGET_TITLE = "ヱヴァンゲリヲン新劇場版"
BASE_CRAWLER_FILENAME = "ua-crawler.py"
OUTPUT_FILENAME = "ua_cards_cloud.json"


def _validate_output_path(output_path):
    if output_path is None:
        raise ValueError("An explicit diagnostic output path is required.")
    target = Path(output_path).resolve()
    script_directory = Path(__file__).resolve().parent
    formal_catalogs = {
        (script_directory / "ua_cards_cloud.json").resolve(),
        (script_directory / "ua_cards_unity.json").resolve(),
    }
    if target in formal_catalogs:
        raise ValueError(
            "EVA crawler cannot write a formal catalog; use a diagnostic path."
        )
    return target


def load_base_crawler(script_directory=None):
    directory = Path(
        script_directory
        if script_directory is not None
        else Path(__file__).resolve().parent
    )
    crawler_path = directory / BASE_CRAWLER_FILENAME
    spec = importlib.util.spec_from_file_location(
        "ua_crawler_shared",
        crawler_path,
    )

    if spec is None or spec.loader is None:
        raise RuntimeError(f"Cannot load base crawler: {crawler_path}")

    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def find_eva_title(title_options):
    for title in title_options:
        if title.get("name") == TARGET_TITLE:
            return title

    raise RuntimeError(f"EVA title was not found: {TARGET_TITLE}")


def create_session():
    import requests

    session = requests.Session()
    session.headers.update({
        "User-Agent": (
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
            "AppleWebKit/537.36 (KHTML, like Gecko) "
            "Chrome/120.0.0.0 Safari/537.36"
        ),
        "Referer": "https://www.unionarena-tcg.com/jp/cardlist/",
    })
    return session


def crawl_eva_cards(
    base_crawler=None,
    session=None,
    output_path=None,
    sleep_func=time.sleep,
):
    final_output = _validate_output_path(output_path)
    base = base_crawler if base_crawler is not None else load_base_crawler()
    owns_session = session is None
    active_session = session if session is not None else create_session()
    temporary_output = Path(str(final_output) + ".tmp")

    try:
        title_options = base.get_title_options(active_session)
        eva_title = find_eva_title(title_options)
        card_links = base.get_card_links(active_session, eva_title)

        if not card_links:
            raise RuntimeError("No EVA card links were found.")

        cards = []
        for index, detail_url in enumerate(card_links, start=1):
            print(f"[{index}/{len(card_links)}] Fetching: {detail_url}")
            detail_soup = base.request_soup(active_session, detail_url)
            card = base.parse_card(detail_soup, eva_title["name"])
            if card is None:
                raise RuntimeError(
                    f"EVA card could not be parsed: {detail_url}"
                )
            cards.append(card)
            sleep_func(base.REQUEST_DELAY)

        if len(cards) != len(card_links):
            raise RuntimeError(
                f"EVA card count mismatch: links={len(card_links)}, "
                f"cards={len(cards)}"
            )

        cards = synchronize_cards(cards, [])
        base.save_cards(cards, str(temporary_output))
        if load_json_strict(temporary_output) != cards:
            raise RuntimeError("EVA output failed JSON round-trip validation.")
        os.replace(temporary_output, final_output)
        print(f"EVA crawl completed: {len(cards)} cards.")
        print(f"Output: {final_output}")
        return cards
    finally:
        if temporary_output.exists():
            temporary_output.unlink()
        if owns_session:
            active_session.close()


def main(argv=None):
    parser = argparse.ArgumentParser(
        description="抓取 EVA 卡牌到诊断 JSON。"
    )
    parser.add_argument("--output", required=True)
    arguments = parser.parse_args(argv)
    try:
        crawl_eva_cards(output_path=arguments.output)
    except KeyboardInterrupt:
        print("EVA crawl was cancelled.")
        raise SystemExit(130)
    except Exception as error:
        print(f"EVA crawl failed: {error}")
        raise SystemExit(1)


if __name__ == "__main__":
    raise SystemExit(main())
