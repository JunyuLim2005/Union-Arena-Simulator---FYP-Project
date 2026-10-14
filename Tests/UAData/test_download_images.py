import copy
import hashlib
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


class FakeImageResponse:
    def __init__(self, content=b"\x89PNG\r\n\x1a\nimage"):
        self.content = content
        self.headers = {"Content-Type": "image/png"}

    def raise_for_status(self):
        return None


class FakeImageSession(FakeSession):
    def __init__(self, content=b"\x89PNG\r\n\x1a\nimage"):
        super().__init__()
        self.content = content
        self.requested = []

    def get(self, url, timeout):
        self.requested.append((url, timeout))
        return FakeImageResponse(self.content)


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

    def test_merge_updates_crawled_records_and_retains_omitted_old_cards(self):
        old = [
            sample_card("UA01BT/TST-1-001C", Name="Old"),
            sample_card("UA01BT/TST-1-002C", Name="Retained"),
        ]
        crawled = [
            sample_card("UA01BT/TST-1-001C", Name="New"),
            sample_card("UA01BT/TST-1-003C", Name="Added"),
        ]

        merged, retained = self.downloader.merge_retained_cards(crawled, old)

        self.assertEqual(
            [card["CardId"] for card in merged],
            [
                "UA01BT/TST-1-001C",
                "UA01BT/TST-1-002C",
                "UA01BT/TST-1-003C",
            ],
        )
        self.assertEqual(merged[0]["Name"], "New")
        self.assertEqual(retained, ["UA01BT/TST-1-002C"])
        self.assertEqual(old[0]["Name"], "Old")

    def test_merge_rejects_ambiguous_duplicate_full_card_ids(self):
        duplicate = sample_card("UA01BT/TST-1-001C")

        with self.assertRaises(self.downloader.CardIdentityValidationError):
            self.downloader.merge_retained_cards(
                [duplicate, copy.deepcopy(duplicate)],
                [],
            )

    def test_build_catalog_pair_synchronizes_the_retained_merged_catalog(self):
        old = [sample_card("UA01BT/TST-1-002C", Name="Retained")]
        crawled = [sample_card("UA01BT/TST-1-001C", Name="New")]
        with tempfile.TemporaryDirectory() as directory:
            resolutions_path = Path(directory) / "resolutions.json"
            resolutions_path.write_text("[]", encoding="utf-8")
            with mock.patch.object(
                self.downloader,
                "synchronize_cards",
                wraps=self.downloader.synchronize_cards,
            ) as synchronize:
                cloud, unity, retained = self.downloader.build_catalog_pair(
                    crawled,
                    resolutions_path=resolutions_path,
                    previous_cards=old,
                )

        self.assertEqual(
            [card["CardId"] for card in synchronize.call_args.args[0]],
            ["UA01BT/TST-1-001C", "UA01BT/TST-1-002C"],
        )
        self.assertEqual([card["CardId"] for card in cloud], [card["CardId"] for card in unity])
        self.assertEqual(retained, ["UA01BT/TST-1-002C"])

    def test_incremental_and_full_image_plans_have_exact_reasons(self):
        old = [
            sample_card("UA01BT/TST-1-001C"),
            sample_card("UA01BT/TST-1-003C", ImageUrl="https://example.test/old.png"),
            sample_card("UA01BT/TST-1-004C"),
            sample_card("UA01BT/TST-1-005C", Name="Retained"),
        ]
        crawled = [
            sample_card("UA01BT/TST-1-001C"),
            sample_card("UA01BT/TST-1-002C"),
            sample_card("UA01BT/TST-1-003C", ImageUrl="https://example.test/new.png"),
            sample_card("UA01BT/TST-1-004C"),
        ]
        merged, retained = self.downloader.merge_retained_cards(crawled, old)

        with tempfile.TemporaryDirectory() as directory:
            image_root = Path(directory)
            valid = b"\x89PNG\r\n\x1a\nimage"
            for card_id in (
                "UA01BT/TST-1-001C",
                "UA01BT/TST-1-003C",
                "UA01BT/TST-1-005C",
            ):
                (image_root / f"{self.downloader.make_safe_filename(card_id)}.png").write_bytes(valid)
            (image_root / "UA01BT_TST-1-004C.png").write_bytes(b"invalid")

            updates = self.downloader.plan_image_updates(old, merged, image_root)
            full = self.downloader.plan_image_updates(
                old,
                crawled,
                image_root,
                full_verify=True,
            )

        self.assertEqual(
            [(item.card_id, item.reason) for item in updates],
            [
                ("UA01BT/TST-1-002C", "new-card"),
                ("UA01BT/TST-1-003C", "url-changed"),
                ("UA01BT/TST-1-004C", "missing-or-invalid"),
            ],
        )
        self.assertEqual(retained, ["UA01BT/TST-1-005C"])
        self.assertEqual(
            [item.card_id for item in full],
            [card["CardId"] for card in crawled],
        )

    def test_stage_image_updates_downloads_only_to_staging(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            target = root / "canonical" / "card.png"
            update = self.downloader.ImageUpdate(
                "UA01BT/TST-1-001C",
                "https://example.test/card.png",
                target,
                "new-card",
            )
            session = FakeImageSession()

            staged = self.downloader.stage_image_updates(
                [update],
                root / "staging",
                session,
            )

            self.assertFalse(target.exists())
            self.assertEqual(len(staged), 1)
            self.assertTrue(staged[0].staged_path.is_file())
            self.assertEqual(
                staged[0].sha256,
                hashlib.sha256(session.content).hexdigest(),
            )

    def test_source_transaction_rolls_back_catalogs_mirror_and_images(self):
        cloud = [sample_card("UA01BT/TST-1-001C")]
        unity = copy.deepcopy(cloud)
        unity[0]["ImageUrl"] = "images/UA01BT_TST-1-001C"
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            cloud_path = root / "cloud.json"
            unity_path = root / "unity.json"
            mirror_path = root / "remote" / "ua_cards_unity.json"
            existing_image = root / "images" / "existing.png"
            new_image = root / "images" / "new.png"
            for path, content in (
                (cloud_path, b"old cloud"),
                (unity_path, b"old unity"),
                (mirror_path, b"old mirror"),
                (existing_image, b"old image"),
            ):
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(content)
            old_bytes = {
                path: path.read_bytes()
                for path in (cloud_path, unity_path, mirror_path, existing_image)
            }

            staged_existing = root / "stage-existing.png"
            staged_new = root / "stage-new.png"
            staged_existing.write_bytes(b"\x89PNG\r\n\x1a\nchanged")
            staged_new.write_bytes(b"\x89PNG\r\n\x1a\nnew")
            staged_images = [
                self.downloader.StagedImage(
                    self.downloader.ImageUpdate(
                        "UA01BT/TST-1-001C",
                        "https://example.test/existing.png",
                        existing_image,
                        "url-changed",
                    ),
                    staged_existing,
                    hashlib.sha256(staged_existing.read_bytes()).hexdigest(),
                ),
                self.downloader.StagedImage(
                    self.downloader.ImageUpdate(
                        "UA01BT/TST-1-002C",
                        "https://example.test/new.png",
                        new_image,
                        "new-card",
                    ),
                    staged_new,
                    hashlib.sha256(staged_new.read_bytes()).hexdigest(),
                ),
            ]
            real_replace = self.downloader.os.replace

            def replace_then_fail_on_last_target(source, target):
                if Path(source) == staged_new and Path(target) == new_image:
                    raise OSError("simulated final replacement failure")
                return real_replace(source, target)

            with mock.patch.object(
                self.downloader.os,
                "replace",
                side_effect=replace_then_fail_on_last_target,
            ):
                with self.assertRaises(OSError):
                    self.downloader.commit_source_transaction(
                        cloud,
                        unity,
                        staged_images,
                        cloud_path=cloud_path,
                        unity_path=unity_path,
                        mirror_path=mirror_path,
                    )

            for path, content in old_bytes.items():
                self.assertEqual(path.read_bytes(), content)
            self.assertFalse(new_image.exists())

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
