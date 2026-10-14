import importlib.util
import json
import sys
import tempfile
import types
import unittest
from pathlib import Path
from unittest import mock


REPO_ROOT = Path(__file__).resolve().parents[2]
CRAWLER_PATH = (
    REPO_ROOT / "Assets" / "Resources" / "UA-Cards" / "ua-crawler.py"
)


class FakeRequestException(Exception):
    pass


class FakeSession:
    def __init__(self):
        self.headers = {}
        self.closed = False

    def close(self):
        self.closed = True


def load_crawler():
    fake_requests = types.ModuleType("requests")
    fake_requests.RequestException = FakeRequestException
    fake_requests.Session = FakeSession
    fake_bs4 = types.ModuleType("bs4")
    fake_bs4.BeautifulSoup = lambda text, parser: (text, parser)
    spec = importlib.util.spec_from_file_location(
        "ua_crawler_under_test",
        CRAWLER_PATH,
    )
    module = importlib.util.module_from_spec(spec)
    with mock.patch.dict(
        sys.modules,
        {"requests": fake_requests, "bs4": fake_bs4},
    ):
        spec.loader.exec_module(module)
    return module


class UaCrawlerTransactionTests(unittest.TestCase):
    def setUp(self):
        self.crawler = load_crawler()
        self.session = FakeSession()
        self.titles = [
            {"value": "before", "name": "Early title"},
            {"value": "first", "name": "コードギアス 反逆のルルーシュ"},
            {"value": "second", "name": "ヱヴァンゲリヲン新劇場版"},
        ]

    def test_success_writes_once_after_all_titles_and_returns_sorted_cards(self):
        links = {
            "before": ["before-detail"],
            "first": ["first-detail"],
            "second": ["second-detail"],
        }
        cards = {
            "before-detail": {"CardId": "MM/TEST-0", "ImageUrl": "https://x/0"},
            "first-detail": {"CardId": "ZZ/TEST-2", "ImageUrl": "https://x/2"},
            "second-detail": {"CardId": "AA/TEST-1", "ImageUrl": "https://x/1"},
        }
        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "crawl.json"
            with (
                mock.patch.object(
                    self.crawler,
                    "get_title_options",
                    return_value=self.titles,
                ),
                mock.patch.object(
                    self.crawler,
                    "get_card_links",
                    side_effect=lambda session, title: links[title["value"]],
                ) as get_links,
                mock.patch.object(
                    self.crawler,
                    "request_soup",
                    side_effect=lambda session, url: {"url": url},
                ),
                mock.patch.object(
                    self.crawler,
                    "parse_card",
                    side_effect=lambda soup, series: cards[soup["url"]].copy(),
                ),
                mock.patch.object(
                    self.crawler,
                    "save_cards",
                    wraps=self.crawler.save_cards,
                ) as save_cards,
            ):
                result = self.crawler.crawl_ua_cards(
                    output_path,
                    session=self.session,
                    sleep_func=lambda seconds: None,
                )

            saved = json.loads(output_path.read_text(encoding="utf-8"))
            self.assertEqual(
                [card["CardId"] for card in result],
                ["AA/TEST-1", "MM/TEST-0", "ZZ/TEST-2"],
            )
            self.assertEqual(
                [call.args[1]["value"] for call in get_links.call_args_list],
                ["before", "first", "second"],
            )
            self.assertEqual(saved, result)
            self.assertEqual(save_cards.call_count, 1)
            self.assertEqual(
                Path(save_cards.call_args.args[1]),
                Path(str(output_path) + ".tmp"),
            )
            self.assertFalse(Path(str(output_path) + ".tmp").exists())

    def test_each_failure_stage_preserves_target_and_never_saves(self):
        stages = ("title-list", "card-list", "detail", "parse", "interrupt")
        for stage in stages:
            with self.subTest(stage=stage), tempfile.TemporaryDirectory() as directory:
                output_path = Path(directory) / "crawl.json"
                original = b"original catalog bytes"
                output_path.write_bytes(original)

                title_effect = (
                    RuntimeError("title-list failed")
                    if stage == "title-list"
                    else self.titles
                )
                link_effect = (
                    RuntimeError("card-list failed")
                    if stage == "card-list"
                    else ["detail-url"]
                )
                if stage == "detail":
                    detail_effect = RuntimeError("detail failed")
                elif stage == "interrupt":
                    detail_effect = KeyboardInterrupt()
                else:
                    detail_effect = {"url": "detail-url"}
                parse_effect = (
                    None
                    if stage == "parse"
                    else {"CardId": "AA/TEST-1", "ImageUrl": "https://x/1"}
                )

                with (
                    mock.patch.object(
                        self.crawler,
                        "get_title_options",
                        side_effect=title_effect
                        if isinstance(title_effect, Exception)
                        else None,
                        return_value=None
                        if isinstance(title_effect, Exception)
                        else title_effect,
                    ) as get_titles,
                    mock.patch.object(
                        self.crawler,
                        "get_card_links",
                        side_effect=link_effect
                        if isinstance(link_effect, Exception)
                        else None,
                        return_value=None
                        if isinstance(link_effect, Exception)
                        else link_effect,
                    ) as get_links,
                    mock.patch.object(
                        self.crawler,
                        "request_soup",
                        side_effect=detail_effect
                        if isinstance(detail_effect, BaseException)
                        else None,
                        return_value=None
                        if isinstance(detail_effect, BaseException)
                        else detail_effect,
                    ) as request_soup,
                    mock.patch.object(
                        self.crawler,
                        "parse_card",
                        return_value=parse_effect,
                    ) as parse_card,
                    mock.patch.object(self.crawler, "save_cards") as save_cards,
                ):
                    if stage == "interrupt":
                        context = self.assertRaises(KeyboardInterrupt)
                    else:
                        first_title = self.titles[0]["value"]
                        expected = {
                            "title-list": "title-list failed",
                            "card-list": f"{first_title}.*card-list failed",
                            "detail": f"{first_title}.*detail-url.*detail failed",
                            "parse": f"{first_title}.*detail-url.*could not be parsed",
                        }[stage]
                        context = self.assertRaisesRegex(RuntimeError, expected)
                    with context:
                        self.crawler.crawl_ua_cards(
                            output_path,
                            session=self.session,
                            sleep_func=lambda seconds: None,
                        )

                self.assertEqual(output_path.read_bytes(), original)
                save_cards.assert_not_called()
                self.assertFalse(Path(str(output_path) + ".tmp").exists())
                get_titles.assert_called_once_with(self.session)
                if stage != "title-list":
                    get_links.assert_called_once_with(self.session, self.titles[0])
                if stage not in {"title-list", "card-list"}:
                    request_soup.assert_called_once_with(self.session, "detail-url")
                if stage == "parse":
                    parse_card.assert_called_once_with(
                        {"url": "detail-url"},
                        self.titles[0]["name"],
                    )

    def test_cli_requires_an_explicit_output_path(self):
        with self.assertRaises(SystemExit) as error:
            self.crawler.main([])

        self.assertEqual(error.exception.code, 2)

    def test_formal_catalog_output_is_rejected_before_crawling(self):
        with mock.patch.object(
            self.crawler,
            "get_title_options",
            side_effect=AssertionError("crawler must not start"),
        ):
            for filename in ("ua_cards_cloud.json", "ua_cards_unity.json"):
                with self.subTest(filename=filename):
                    with self.assertRaisesRegex(ValueError, "formal catalog"):
                        self.crawler.crawl_ua_cards(
                            CRAWLER_PATH.parent / filename,
                            session=self.session,
                            sleep_func=lambda seconds: None,
                        )


if __name__ == "__main__":
    unittest.main()
