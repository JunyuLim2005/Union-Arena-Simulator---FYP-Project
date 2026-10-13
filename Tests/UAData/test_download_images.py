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
IDENTITY_PATH = DOWNLOADER_PATH.with_name("card_identity.py")


class FakeRequestException(Exception):
    pass


def load_downloader():
    fake_requests = types.ModuleType("requests")
    fake_requests.RequestException = FakeRequestException
    fake_requests.Session = None
    identity_spec = importlib.util.spec_from_file_location(
        "card_identity",
        IDENTITY_PATH,
    )
    identity = importlib.util.module_from_spec(identity_spec)
    identity_spec.loader.exec_module(identity)

    spec = importlib.util.spec_from_file_location(
        "download_images_under_test",
        DOWNLOADER_PATH,
    )
    module = importlib.util.module_from_spec(spec)

    with mock.patch.dict(
        sys.modules,
        {"requests": fake_requests, "card_identity": identity},
    ):
        spec.loader.exec_module(module)

    return module


def sample_card(card_id, **changes):
    card = {
        "CardId": card_id,
        "Name": "Test",
        "Traits": "A",
        "ImageUrl": f"https://example.test/{card_id.replace('/', '_')}.png",
    }
    card.update(changes)
    return card


def resolution_for(cards, fields):
    members = sorted(card["CardId"] for card in cards)
    authority = members[0]
    by_id = {card["CardId"]: card for card in cards}
    return {
        "CanonicalKey": "TST-1-001",
        "Members": members,
        "AuthoritativeCardId": authority,
        "ExpectedConflicts": {
            field: {
                member: by_id[member].get(field)
                for member in members
            }
            for field in fields
        },
        "FieldOverrides": {},
        "Reason": "Test decision.",
    }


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

    def test_catalog_generation_uses_shared_atomic_pair_replacement(self):
        source_cards = [
            sample_card("UA01BT/TST-1-001C", Traits="A"),
            sample_card("UAPR/TST-1-001C", Traits="B"),
        ]
        resolution = resolution_for(source_cards, ["Traits"])
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            resolutions_path = root / "resolutions.json"
            resolutions_path.write_text(
                json.dumps([resolution], ensure_ascii=False),
                encoding="utf-8",
            )
            cloud_path = root / "cloud.json"
            unity_path = root / "unity.json"
            with mock.patch.object(
                self.downloader,
                "replace_catalog_pair_atomically",
            ) as replace_pair:
                cloud, unity = self.downloader.generate_unity_json(
                    copy.deepcopy(source_cards),
                    resolutions_path=resolutions_path,
                    cloud_path=cloud_path,
                    unity_path=unity_path,
                )

        replace_pair.assert_called_once_with(
            cloud,
            unity,
            cloud_path,
            unity_path,
        )
        self.assertTrue(all(card["Traits"] == "A" for card in cloud))
        self.assertTrue(all(
            card["ImageUrl"].startswith("images/")
            for card in unity
        ))

    def test_catalog_build_failures_preserve_both_target_files(self):
        unknown_conflict = [
            sample_card("UA01BT/TST-1-001C", Traits="A"),
            sample_card("UAPR/TST-1-001C", Traits="B"),
        ]
        stale_cards = [
            sample_card("UA01BT/TST-1-001C", Traits="A"),
            sample_card("UAPR/TST-1-001C", Traits="A"),
        ]
        duplicate = [
            sample_card("UA01BT/TST-1-001C"),
            sample_card("UA01BT/TST-1-001C"),
        ]
        collision = [
            sample_card("SRC/A_B"),
            sample_card("SRC_A/B"),
        ]
        cases = (
            ("unknown", unknown_conflict, []),
            ("stale", stale_cards, [resolution_for(stale_cards, ["Traits"])]),
            ("duplicate", duplicate, []),
            ("collision", collision, []),
        )
        for name, cards, resolutions in cases:
            with self.subTest(name=name), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                resolutions_path = root / "resolutions.json"
                resolutions_path.write_text(
                    json.dumps(resolutions, ensure_ascii=False),
                    encoding="utf-8",
                )
                cloud_path = root / "cloud.json"
                unity_path = root / "unity.json"
                cloud_path.write_bytes(b"old cloud")
                unity_path.write_bytes(b"old unity")
                before = (cloud_path.read_bytes(), unity_path.read_bytes())

                with (
                    mock.patch.object(
                        self.downloader,
                        "select_preferred_cards",
                        wraps=self.downloader.select_preferred_cards,
                    ) as select_preferred,
                    mock.patch.object(
                        self.downloader,
                        "synchronize_cards",
                        wraps=self.downloader.synchronize_cards,
                    ) as synchronize,
                    mock.patch.object(
                        self.downloader,
                        "validate_catalog_pair",
                        wraps=self.downloader.validate_catalog_pair,
                    ) as validate_pair,
                    mock.patch.object(
                        self.downloader,
                        "replace_catalog_pair_atomically",
                    ) as replace_pair,
                ):
                    with self.assertRaises(
                        self.downloader.CardIdentityValidationError
                    ):
                        self.downloader.generate_unity_json(
                            copy.deepcopy(cards),
                            resolutions_path=resolutions_path,
                            cloud_path=cloud_path,
                            unity_path=unity_path,
                        )

                self.assertEqual(
                    (cloud_path.read_bytes(), unity_path.read_bytes()),
                    before,
                )
                select_preferred.assert_called_once()
                self.assertEqual(synchronize.call_count, name != "duplicate")
                self.assertEqual(validate_pair.call_count, name == "collision")
                replace_pair.assert_not_called()

    def test_current_full_catalog_is_unique_aligned_and_not_eva_only(self):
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
        unity = json.loads(
            (
                REPO_ROOT
                / "Assets"
                / "Resources"
                / "UA-Cards"
                / "ua_cards_unity.json"
            ).read_text(encoding="utf-8")
        )

        self.assertEqual(selected, cards)
        self.assertEqual(cards, original)
        ids = [card["CardId"] for card in cards]
        self.assertEqual(len(ids), len(set(ids)))
        self.assertEqual(ids, [card["CardId"] for card in unity])
        self.assertTrue(any(card["Series"] == "ヱヴァンゲリヲン新劇場版" for card in cards))
        self.assertTrue(any(card["Series"] != "ヱヴァンゲリヲン新劇場版" for card in cards))


if __name__ == "__main__":
    unittest.main()
