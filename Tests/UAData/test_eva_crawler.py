import importlib.util
import json
import tempfile
import unittest
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parents[2]
EVA_CRAWLER_PATH = (
    REPO_ROOT
    / "Assets"
    / "Resources"
    / "UA-Cards"
    / "eva_crawler.py"
)


def load_eva_crawler():
    spec = importlib.util.spec_from_file_location(
        "eva_crawler",
        EVA_CRAWLER_PATH,
    )
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class FakeBaseCrawler:
    REQUEST_DELAY = 1.0

    def __init__(self, fail_url=None, return_none_url=None):
        self.fail_url = fail_url
        self.return_none_url = return_none_url
        self.saved_output_paths = []

    def get_title_options(self, session):
        return [
            {"value": "other", "name": "コードギアス"},
            {
                "value": "eva",
                "name": "ヱヴァンゲリヲン新劇場版",
            },
        ]

    def get_card_links(self, session, title):
        if title["value"] != "eva":
            raise AssertionError("Non-EVA title was selected.")

        return ["detail-1", "detail-2"]

    def request_soup(self, session, url):
        if url == self.fail_url:
            raise RuntimeError("request failed")

        return {"url": url}

    def parse_card(self, detail_soup, series_name):
        url = detail_soup["url"]

        if url == self.return_none_url:
            return None

        return {
            "CardId": url,
            "Series": series_name,
            "EnergyReq": "0赤1",
        }

    def save_cards(self, cards, output_path):
        self.saved_output_paths.append(Path(output_path))
        cards.sort(key=lambda card: card["CardId"])

        with open(
            output_path,
            "w",
            encoding="utf-8",
        ) as output_file:
            json.dump(
                cards,
                output_file,
                ensure_ascii=False,
                indent=4,
            )


class EvaCrawlerTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.crawler = load_eva_crawler()

    def test_exact_eva_title_is_selected(self):
        options = [
            {"value": "near", "name": "エヴァンゲリオン"},
            {
                "value": "eva",
                "name": "ヱヴァンゲリヲン新劇場版",
            },
        ]

        selected = self.crawler.find_eva_title(options)

        self.assertEqual(selected["value"], "eva")

    def test_missing_exact_eva_title_raises(self):
        with self.assertRaisesRegex(
            RuntimeError,
            "EVA title was not found",
        ):
            self.crawler.find_eva_title([
                {
                    "value": "near",
                    "name": "エヴァンゲリオン",
                },
            ])

    def test_success_replaces_output_with_eva_only_cards(self):
        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "ua_cards_cloud.json"
            output_path.write_text(
                '[{"CardId": "OLD"}]',
                encoding="utf-8",
            )

            base_crawler = FakeBaseCrawler()
            cards = self.crawler.crawl_eva_cards(
                base_crawler=base_crawler,
                session=object(),
                output_path=output_path,
                sleep_func=lambda seconds: None,
            )

            saved_cards = json.loads(
                output_path.read_text(encoding="utf-8")
            )

            self.assertEqual(len(cards), 2)
            self.assertEqual(saved_cards, cards)
            self.assertTrue(all(
                card["Series"]
                == "ヱヴァンゲリヲン新劇場版"
                for card in saved_cards
            ))
            self.assertEqual(
                base_crawler.saved_output_paths,
                [Path(str(output_path) + ".tmp")],
            )
            self.assertFalse(
                Path(str(output_path) + ".tmp").exists()
            )

    def test_request_failure_preserves_existing_output(self):
        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "ua_cards_cloud.json"
            original = '[{"CardId": "OLD"}]'
            output_path.write_text(original, encoding="utf-8")

            with self.assertRaisesRegex(
                RuntimeError,
                "request failed",
            ):
                self.crawler.crawl_eva_cards(
                    base_crawler=FakeBaseCrawler(
                        fail_url="detail-2"
                    ),
                    session=object(),
                    output_path=output_path,
                    sleep_func=lambda seconds: None,
                )

            self.assertEqual(
                output_path.read_text(encoding="utf-8"),
                original,
            )
            self.assertFalse(
                Path(str(output_path) + ".tmp").exists()
            )

    def test_parse_failure_preserves_existing_output(self):
        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "ua_cards_cloud.json"
            original = '[{"CardId": "OLD"}]'
            output_path.write_text(original, encoding="utf-8")

            with self.assertRaisesRegex(
                RuntimeError,
                "could not be parsed",
            ):
                self.crawler.crawl_eva_cards(
                    base_crawler=FakeBaseCrawler(
                        return_none_url="detail-2"
                    ),
                    session=object(),
                    output_path=output_path,
                    sleep_func=lambda seconds: None,
                )

            self.assertEqual(
                output_path.read_text(encoding="utf-8"),
                original,
            )
            self.assertFalse(
                Path(str(output_path) + ".tmp").exists()
            )


if __name__ == "__main__":
    unittest.main()
