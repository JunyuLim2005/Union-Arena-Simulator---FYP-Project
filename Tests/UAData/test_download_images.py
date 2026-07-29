import copy
import json
import importlib.util
import sys
import tempfile
import types
import unittest
from pathlib import Path
from unittest import mock


REPO_ROOT = Path(__file__).resolve().parents[2]
DOWNLOADER_PATH = (
    REPO_ROOT
    / "Assets"
    / "Resources"
    / "UA-Cards"
    / "download_images.py"
)


class FakeRequestException(Exception):
    pass


def load_downloader():
    fake_requests = types.ModuleType("requests")
    fake_requests.RequestException = FakeRequestException
    fake_requests.Session = None

    spec = importlib.util.spec_from_file_location(
        "download_images_under_test",
        DOWNLOADER_PATH,
    )
    module = importlib.util.module_from_spec(spec)

    with mock.patch.dict(
        sys.modules,
        {"requests": fake_requests},
    ):
        spec.loader.exec_module(module)

    return module


class PreferredCardSelectionTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.downloader = load_downloader()

    def test_normal_art_wins_regardless_of_input_order(self):
        normal = {
            "CardId": "UA44BT/EVA-1-AP01",
            "ImageUrl": (
                "https://example.test/"
                "UA44BT_EVA-1-AP01.png?v8"
            ),
        }
        parallel = {
            "CardId": "UA44BT/EVA-1-AP01",
            "ImageUrl": (
                "https://example.test/"
                "UA44BT_EVA-1-AP01_p1.png?v8"
            ),
        }

        for cards in ([parallel, normal], [normal, parallel]):
            with self.subTest(cards=cards):
                selected = (
                    self.downloader.select_preferred_cards(cards)
                )
                self.assertEqual(selected, [normal])

    def test_parallel_art_is_kept_when_it_is_the_only_version(self):
        parallel = {
            "CardId": "ONLY-P1",
            "ImageUrl": "https://example.test/ONLY-P1_p1.png",
        }

        selected = self.downloader.select_preferred_cards(
            [parallel]
        )

        self.assertEqual(selected, [parallel])

    def test_unique_and_missing_ids_keep_order(self):
        cards = [
            {
                "CardId": "A",
                "ImageUrl": "https://example.test/A.png",
            },
            {
                "CardId": "",
                "ImageUrl": "https://example.test/missing-1.png",
            },
            {
                "ImageUrl": "https://example.test/missing-2.png",
            },
            {
                "CardId": "B",
                "ImageUrl": "https://example.test/B.png",
            },
        ]

        selected = self.downloader.select_preferred_cards(cards)

        self.assertEqual(selected, cards)

    def test_invalid_ids_are_kept_as_separate_records(self):
        cards = [
            {
                "CardId": None,
                "ImageUrl": "https://example.test/none-1.png",
            },
            {
                "ImageUrl": "https://example.test/missing.png",
            },
            {
                "CardId": "",
                "ImageUrl": "https://example.test/empty.png",
            },
            {
                "CardId": "   ",
                "ImageUrl": "https://example.test/blank.png",
            },
            {
                "CardId": None,
                "ImageUrl": "https://example.test/none-2.png",
            },
        ]

        selected = self.downloader.select_preferred_cards(cards)

        self.assertEqual(selected, cards)

    def test_duplicate_replacement_keeps_first_card_position(self):
        parallel = {
            "CardId": "A",
            "ImageUrl": "https://example.test/A_p1.png",
        }
        other = {
            "CardId": "B",
            "ImageUrl": "https://example.test/B.png",
        }
        normal = {
            "CardId": "A",
            "ImageUrl": "https://example.test/A_normal.png",
        }

        selected = self.downloader.select_preferred_cards(
            [parallel, other, normal]
        )

        self.assertEqual(selected, [normal, other])

    def test_selection_does_not_mutate_source_data(self):
        cards = [
            {
                "CardId": "A",
                "ImageUrl": "https://example.test/A_p1.png",
            },
            {
                "CardId": "A",
                "ImageUrl": "https://example.test/A.png",
            },
        ]
        original = copy.deepcopy(cards)

        self.downloader.select_preferred_cards(cards)

        self.assertEqual(cards, original)


class FakeSession:
    def __init__(self):
        self.headers = {}
        self.closed = False

    def close(self):
        self.closed = True


class DownloaderFlowTests(unittest.TestCase):
    def setUp(self):
        self.downloader = load_downloader()
        self.cards = [
            {
                "CardId": "CARD-1",
                "ImageUrl": "https://example.test/CARD-1_p1.png",
            },
            {
                "CardId": "CARD-1",
                "ImageUrl": "https://example.test/CARD-1.png",
            },
            {
                "CardId": "CARD-2",
                "ImageUrl": "https://example.test/CARD-2.png",
            },
        ]

    def test_download_processes_only_preferred_records(self):
        session = FakeSession()
        downloaded = []
        self.downloader.requests.Session = lambda: session
        self.downloader.load_cloud_cards = (
            lambda: copy.deepcopy(self.cards)
        )
        self.downloader.is_valid_image_file = lambda path: False
        self.downloader.download_single_image = (
            lambda active_session, url, path: downloaded.append((url, path))
        )
        self.downloader.time.sleep = lambda seconds: None

        with tempfile.TemporaryDirectory() as directory:
            self.downloader.IMAGE_DIRECTORY = directory
            succeeded = self.downloader.download_images()

        self.assertTrue(succeeded)
        self.assertEqual(
            [item[0] for item in downloaded],
            [
                "https://example.test/CARD-1.png",
                "https://example.test/CARD-2.png",
            ],
        )
        self.assertTrue(session.closed)

    def test_unity_json_contains_only_preferred_records(self):
        source_cards = copy.deepcopy(self.cards)
        self.downloader.load_cloud_cards = (
            lambda: copy.deepcopy(source_cards)
        )

        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "ua_cards_unity.json"
            self.downloader.OUTPUT_FILE = str(output_path)
            self.downloader.generate_unity_json()
            generated = json.loads(
                output_path.read_text(encoding="utf-8")
            )

        self.assertEqual(
            [card["CardId"] for card in generated],
            ["CARD-1", "CARD-2"],
        )
        self.assertEqual(generated[0]["ImageUrl"], "images/CARD-1")
        self.assertEqual(self.cards, source_cards)

    def test_current_eva_data_selects_169_records(self):
        cards = json.loads(
            (
                REPO_ROOT
                / "Assets"
                / "Resources"
                / "UA-Cards"
                / "ua_cards_cloud.json"
            ).read_text(encoding="utf-8")
        )
        original = copy.deepcopy(cards)

        selected = self.downloader.select_preferred_cards(cards)

        self.assertEqual(len(cards), 173)
        self.assertEqual(len(selected), 169)
        self.assertEqual(cards, original)
        self.assertFalse(any(
            self.downloader.is_parallel_art_url(
                card.get("ImageUrl", "")
            )
            for card in selected
            if card.get("CardId") in {
                "UA44BT/EVA-1-AP01",
                "UA44BT/EVA-1-AP02",
                "UAPR/EVA-1-079UR",
                "UAPR/EVA-1-080OBC",
            }
        ))


if __name__ == "__main__":
    unittest.main()
