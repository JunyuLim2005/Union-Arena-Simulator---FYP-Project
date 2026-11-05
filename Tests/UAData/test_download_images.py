import copy
import contextlib
import hashlib
import io
import json
import importlib.util
import os
import subprocess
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
sys.path.insert(0, str(DOWNLOADER_PATH.parent))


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

    def test_normal_art_wins_over_all_numbered_parallel_variants(self):
        normal = {
            "CardId": "PC01BT/IMS-3-AP05",
            "ImageUrl": "https://example.test/PC01BT_IMS-3-AP05.png?v9",
        }
        cards = [normal] + [
            {
                "CardId": normal["CardId"],
                "ImageUrl": (
                    "https://example.test/PC01BT_IMS-3-AP05_"
                    f"p{index}.png?v9"
                ),
            }
            for index in range(1, 4)
        ]

        try:
            selected = self.downloader.select_preferred_cards(cards)
        except self.downloader.CardIdentityValidationError as error:
            self.fail(str(error))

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

    def test_ap_duplicate_prefers_real_art_over_comingsoon(self):
        real = sample_card(
            "UA57BT/STG-1-AP01",
            CardType="アクションポイント",
            ImageUrl=(
                "https://example.test/"
                "UA57BT_STG-1-AP01.png?v9"
            ),
        )
        placeholder = sample_card(
            real["CardId"],
            CardType="アクションポイント",
            ImageUrl="https://example.test/comingsoon.png?v",
        )

        for cards in ([placeholder, real], [real, placeholder]):
            with self.subTest(cards=cards):
                selected = self.downloader.select_preferred_cards(cards)
                self.assertEqual(selected, [real])

    def test_unique_ap_card_keeps_comingsoon_image(self):
        placeholder = sample_card(
            "UA57BT/STG-1-AP02",
            CardType="アクションポイント",
            ImageUrl="https://example.test/comingsoon.png?v",
        )

        selected = self.downloader.select_preferred_cards([placeholder])

        self.assertEqual(selected, [placeholder])

    def test_equal_rank_ap_duplicates_keep_first_official_record(self):
        first = sample_card(
            "UA57BT/STG-1-AP03",
            CardType="アクションポイント",
            ImageUrl="https://example.test/first.png",
        )
        second = sample_card(
            first["CardId"],
            CardType="アクションポイント",
            ImageUrl="https://example.test/second.png",
        )

        selected = self.downloader.select_preferred_cards([first, second])

        self.assertEqual(selected, [first])

    def test_non_ap_and_mixed_duplicates_remain_ambiguous(self):
        card_id = "UA57BT/STG-1-001C"
        action_point = sample_card(
            card_id,
            CardType="アクションポイント",
            ImageUrl="https://example.test/comingsoon.png",
        )
        character = sample_card(
            card_id,
            CardType="キャラクター",
            ImageUrl="https://example.test/character.png",
        )
        character_variant = sample_card(
            card_id,
            CardType="キャラクター",
            ImageUrl="https://example.test/character-2.png",
        )

        for cards in (
            [action_point, character],
            [character, action_point],
            [character, character_variant],
        ):
            with self.subTest(cards=cards):
                with self.assertRaisesRegex(
                    self.downloader.CardIdentityValidationError,
                    "Ambiguous duplicate CardId",
                ):
                    self.downloader.select_preferred_cards(cards)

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


class RecordingRunner:
    def __init__(self, outcomes=None):
        self.calls = []
        self.outcomes = list(outcomes or [])

    def __call__(self, arguments, **kwargs):
        self.calls.append((list(arguments), kwargs))
        if self.outcomes:
            result = self.outcomes.pop(0)
        else:
            result = subprocess.CompletedProcess(arguments, 0, "", "")
        if result.returncode == 0 and "--output" in arguments:
            output_index = arguments.index("--output") + 1
            output_path = Path(arguments[output_index])
            output_path.parent.mkdir(parents=True, exist_ok=True)
            output_path.write_text(
                json.dumps([sample_card("TST-1-001")]),
                encoding="utf-8",
            )
        return result


class ReleaseBaselineTests(unittest.TestCase):
    def setUp(self):
        self.downloader = load_downloader()
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.receipts = self.root / "CardContentPublish" / ".runs"
        self.project_patch = mock.patch.object(
            self.downloader,
            "PROJECT_ROOT",
            self.root,
        )
        self.receipt_patch = mock.patch.object(
            self.downloader,
            "RUN_RECEIPT_ROOT",
            self.receipts,
        )
        self.project_patch.start()
        self.receipt_patch.start()

    def tearDown(self):
        self.receipt_patch.stop()
        self.project_patch.stop()
        self.temporary.cleanup()

    @staticmethod
    def _manifest(platform, schema=1, version="STEIN_GATE"):
        document = {
            "SchemaVersion": schema,
            "ContentVersion": version,
            "Platform": platform,
            "CatalogUrl": (
                "https://github.com/JunyuLim2005/FYP-CardContent/"
                f"releases/download/{version}/catalog.json"
            ),
            "CatalogHash": "0" * 32,
            "TotalBytes": 0,
            "Bundles": [],
        }
        if schema == 2:
            document["PreviousContentVersion"] = "OLDER"
        return json.dumps(document)

    def test_prepare_release_baseline_downloads_and_validates_latest_v1(self):
        calls = []

        def runner(arguments, **_):
            calls.append(list(arguments))
            if arguments[:3] == ["gh", "api", f"repos/{self.downloader.REPOSITORY}/releases/latest"]:
                return subprocess.CompletedProcess(arguments, 0, "STEIN_GATE\n", "")
            if arguments[:3] == ["gh", "release", "download"]:
                pattern = arguments[arguments.index("--pattern") + 1]
                destination = Path(arguments[arguments.index("--dir") + 1])
                destination.mkdir(parents=True, exist_ok=True)
                platform = "WindowsPlayer" if "windows" in pattern else "Android"
                (destination / pattern).write_text(
                    self._manifest(platform),
                    encoding="utf-8",
                )
                return subprocess.CompletedProcess(arguments, 0, "", "")
            return subprocess.CompletedProcess(arguments, 1, "", "unexpected")

        baseline = self.downloader._prepare_release_baseline(
            "cards-v2",
            runner,
        )

        self.assertEqual(baseline.tag, "STEIN_GATE")
        self.assertEqual(baseline.schema_version, 1)
        self.assertTrue(
            (baseline.root / "content-manifest-windows.json").is_file()
        )
        self.assertEqual(len(baseline.hashes), 2)
        self.assertEqual(
            [call[:3] for call in calls],
            [
                ["gh", "api", f"repos/{self.downloader.REPOSITORY}/releases/latest"],
                ["gh", "release", "download"],
                ["gh", "release", "download"],
            ],
        )

    def test_prepare_release_baseline_downloads_both_v2_state_files(self):
        calls = []

        def runner(arguments, **_):
            calls.append(list(arguments))
            if arguments[:2] == ["gh", "api"]:
                return subprocess.CompletedProcess(arguments, 0, "cards-v2\n", "")
            if arguments[:3] == ["gh", "release", "download"]:
                pattern = arguments[arguments.index("--pattern") + 1]
                destination = Path(arguments[arguments.index("--dir") + 1])
                destination.mkdir(parents=True, exist_ok=True)
                target = destination / pattern
                if pattern.startswith("content-manifest-"):
                    platform = "WindowsPlayer" if "windows" in pattern else "Android"
                    target.write_text(
                        self._manifest(platform, schema=2, version="cards-v2"),
                        encoding="utf-8",
                    )
                else:
                    target.write_bytes(pattern.encode("utf-8"))
                return subprocess.CompletedProcess(arguments, 0, "", "")
            return subprocess.CompletedProcess(arguments, 1, "", "unexpected")

        baseline = self.downloader._prepare_release_baseline(
            "cards-v3",
            runner,
        )

        self.assertEqual(baseline.schema_version, 2)
        self.assertEqual(len(baseline.hashes), 4)
        downloaded = [
            call[call.index("--pattern") + 1]
            for call in calls
            if "--pattern" in call
        ]
        self.assertEqual(
            downloaded,
            [
                "content-manifest-windows.json",
                "content-manifest-android.json",
                "addressables-content-state-windows.bin",
                "addressables-content-state-android.bin",
            ],
        )

    def test_prepare_release_baseline_rejects_candidate_equal_to_latest(self):
        def runner(arguments, **_):
            return subprocess.CompletedProcess(arguments, 0, "cards-v2\n", "")

        with self.assertRaisesRegex(ValueError, "differ"):
            self.downloader._prepare_release_baseline("cards-v2", runner)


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
            progress = []

            staged = self.downloader.stage_image_updates(
                [update],
                root / "staging",
                session,
                progress=lambda index, total, item: progress.append(
                    (index, total, item.card_id, item.reason)
                ),
            )

            self.assertFalse(target.exists())
            self.assertEqual(len(staged), 1)
            self.assertTrue(staged[0].staged_path.is_file())
            self.assertEqual(
                staged[0].sha256,
                hashlib.sha256(session.content).hexdigest(),
            )
            self.assertEqual(
                progress,
                [(1, 1, "UA01BT/TST-1-001C", "new-card")],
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
        reviewed_cards = [
            sample_card("UA01BT/TST-1-001C", Traits="A"),
            sample_card("UAPR/TST-1-001C", Traits="B"),
        ]
        stale_cards = copy.deepcopy(reviewed_cards)
        stale_cards[0]["Traits"] = "B"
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
            (
                "stale",
                stale_cards,
                [resolution_for(reviewed_cards, ["Traits"])],
            ),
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


class EnglishPublishingTests(unittest.TestCase):
    def setUp(self):
        self.downloader = load_downloader()
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.formal = self.root / 'english.json'
        self.mirror = self.root / 'mirror.json'
        self.candidate = self.root / 'candidate.json'
        self.cards = [sample_card('UA44BT/EVA-1-003U')]
        self.data = json.dumps({'SchemaVersion': 1, 'Source': 'https://exburst.dev/ua/series/EVA',
                               'Translations': [{'CanonicalKey': 'EVA-1-003', 'Name': 'Rei',
                                                 'EffectText': [], 'TriggerEffect': '-'}]}).encode()

    def select(self, error=None):
        return self.downloader.select_english_catalog(self.candidate, self.cards,
            error, english_path=self.formal, english_mirror_path=self.mirror)

    def test_success_uses_candidate_but_failure_preserves_valid_previous_bytes(self):
        self.candidate.write_bytes(self.data)
        self.assertEqual(self.select().status, 'updated')
        self.formal.write_bytes(self.data)
        self.mirror.write_bytes(self.data)
        self.candidate.write_bytes(b'{broken')
        selected = self.select('ExBurst offline')
        self.assertEqual(selected.status, 'retained')
        self.assertEqual(selected.raw_bytes, self.data)
        self.assertEqual(self.formal.read_bytes(), self.data)
        self.assertIn('offline', selected.detail)

    def test_first_failure_is_optional_but_corrupt_previous_pair_is_fatal(self):
        self.assertEqual(self.select().status, 'unavailable')
        self.formal.write_bytes(self.data)
        with self.assertRaises(ValueError):
            self.select()
        self.mirror.write_bytes(b'{}')
        with self.assertRaises(ValueError):
            self.select()

    def test_english_replacement_participates_in_transaction_rollback(self):
        cloud = self.cards
        unity = self.downloader._unity_catalog(cloud)
        cloud_path, unity_path = self.root / 'cloud.json', self.root / 'unity.json'
        main_mirror = self.root / 'main-mirror.json'
        targets = [cloud_path, unity_path, main_mirror, self.formal, self.mirror]
        for target in targets:
            target.write_bytes(b'previous')
        real_replace = self.downloader.os.replace
        failed = False
        def fail_last(source, destination):
            nonlocal failed
            if Path(destination) == self.mirror and not failed:
                failed = True
                raise OSError('last English mirror failed')
            return real_replace(source, destination)
        with mock.patch.object(self.downloader.os, 'replace', side_effect=fail_last):
            with self.assertRaises(OSError):
                self.downloader.commit_source_transaction(cloud, unity, [],
                    cloud_path=cloud_path, unity_path=unity_path, mirror_path=main_mirror,
                    english_bytes=self.data, english_path=self.formal, english_mirror_path=self.mirror)
        self.assertEqual([x.read_bytes() for x in targets], [b'previous'] * 5)

    def run_source_sync(self, previous_english):
        cloud = self.root / 'cloud.json'
        unity = self.root / 'unity.json'
        main_mirror = self.root / 'main-mirror.json'
        crawl_cache = self.root / 'crawl.json'
        resolutions = self.root / 'resolutions.json'
        cloud.write_text(json.dumps(self.cards), encoding='utf-8')
        crawl_cache.write_text(json.dumps(self.cards), encoding='utf-8')
        resolutions.write_text('[]', encoding='utf-8')
        self.formal.write_bytes(previous_english)
        self.mirror.write_bytes(previous_english)
        images = self.root / 'images'
        images.mkdir(exist_ok=True)
        (images / 'UA44BT_EVA-1-003U.png').write_bytes(b'\x89PNG\r\n\x1a\n' + bytes(16))
        original_build = self.downloader.build_catalog_pair
        original_commit = self.downloader.commit_source_transaction
        session = types.SimpleNamespace(headers={}, close=lambda: None)
        with (
            mock.patch.object(self.downloader, 'INPUT_FILE', str(cloud)),
            mock.patch.object(self.downloader, 'ENGLISH_TEXT_FILE', self.formal),
            mock.patch.object(self.downloader, 'REMOTE_ENGLISH_TEXT_FILE', self.mirror),
            mock.patch.object(self.downloader, 'REMOTE_IMAGE_DIRECTORY', images),
            mock.patch.object(self.downloader, 'RUN_RECEIPT_ROOT', self.root),
            mock.patch.object(self.downloader.requests, 'Session', return_value=session),
            mock.patch.object(self.downloader, 'build_catalog_pair',
                side_effect=lambda cards, **kwargs: original_build(cards, resolutions_path=resolutions, **kwargs)),
            mock.patch.object(self.downloader, 'commit_source_transaction',
                side_effect=lambda *args, **kwargs: original_commit(*args, cloud_path=cloud,
                    unity_path=unity, mirror_path=main_mirror, **kwargs)),
        ):
            output = io.StringIO()
            with contextlib.redirect_stdout(output):
                report = self.downloader._perform_source_sync(crawl_cache, False, None, 'ExBurst offline')
            self.assertEqual(unity.read_bytes(), main_mirror.read_bytes())
            return report, output.getvalue()

    def test_real_source_sync_retains_english_and_completes_japanese_transaction(self):
        report, summary = self.run_source_sync(self.data)
        self.assertEqual(report.english_status, 'retained')
        self.assertEqual(report.total_cards, 1)
        self.assertEqual(self.formal.read_bytes(), self.data)
        self.assertEqual(self.mirror.read_bytes(), self.data)
        self.assertIn('English translations: retained (ExBurst offline)', summary)

    def test_real_source_sync_rejects_identically_corrupt_old_english_before_transaction(self):
        for corrupt in [b'{}', self.data.replace(b'"Name": "Rei"', b'"Name": ""')]:
            with self.subTest(corrupt=corrupt), self.assertRaises(ValueError):
                self.run_source_sync(corrupt)
            self.assertFalse((self.root / 'unity.json').exists())


class PublishPipelineTests(unittest.TestCase):
    def setUp(self):
        self.downloader = load_downloader()
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.script_root = self.root / "cards"
        self.script_root.mkdir()
        self.unity = self.root / "Unity.exe"
        self.unity.write_bytes(b"")
        self.publisher = self.root / "Tools" / "publish-card-content.ps1"
        self.publisher.parent.mkdir()
        self.publisher.write_text("# fake", encoding="utf-8")
        self.crawler = self.script_root / "ua-crawler.py"
        self.crawler.write_text("# fake", encoding="utf-8")
        self.cloud = self.script_root / "ua_cards_cloud.json"
        self.unity_json = self.script_root / "ua_cards_unity.json"
        self.mirror = self.root / "Assets" / "RemoteContent" / "UA-Cards" / "data" / "ua_cards_unity.json"
        self.images = self.root / "Assets" / "RemoteContent" / "UA-Cards" / "images"
        settings = self.root / "Assets" / "AddressableAssetsData" / "settings.asset"
        settings.parent.mkdir(parents=True)
        settings.write_text("settings", encoding="utf-8")
        self.patchers = [
            mock.patch.object(self.downloader, "PROJECT_ROOT", self.root),
            mock.patch.object(self.downloader, "SCRIPT_DIRECTORY_PATH", self.script_root),
            mock.patch.object(self.downloader, "INPUT_FILE", str(self.cloud)),
            mock.patch.object(self.downloader, "OUTPUT_FILE", str(self.unity_json)),
            mock.patch.object(self.downloader, "REMOTE_DATA_FILE", self.mirror),
            mock.patch.object(self.downloader, "ENGLISH_TEXT_FILE", self.cloud.with_name("ua_card_text_en.json")),
            mock.patch.object(self.downloader, "REMOTE_ENGLISH_TEXT_FILE", self.mirror.with_name("ua_card_text_en.json")),
            mock.patch.object(self.downloader, "_prepare_english_cache", return_value="ExBurst unavailable"),
            mock.patch.object(self.downloader, "REMOTE_IMAGE_DIRECTORY", self.images),
            mock.patch.object(self.downloader, "RUN_RECEIPT_ROOT", self.root / "CardContentPublish" / ".runs"),
            mock.patch.object(self.downloader, "PUBLISH_SCRIPT", self.publisher),
            mock.patch.dict(os.environ, {"FYP_UNITY_EDITOR": str(self.unity)}),
            mock.patch.object(
                self.downloader,
                "_perform_source_sync",
                side_effect=self._fake_source_sync,
            ),
            mock.patch.object(
                self.downloader,
                "_prepare_release_baseline",
                side_effect=self._fake_prepare_baseline,
            ),
        ]
        for patcher in self.patchers:
            patcher.start()

    def tearDown(self):
        for patcher in reversed(self.patchers):
            patcher.stop()
        self.temporary.cleanup()

    def _fake_source_sync(self, crawl_output, full_image_verification, english_output=None, english_error=None):
        for path in (self.cloud, self.unity_json, self.mirror):
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text("[]\n", encoding="utf-8")
        return self.downloader.SourceUpdateReport(
            total_cards=3,
            new_cards=1,
            updated_cards=1,
            retained_cards=1,
            new_images=1,
            changed_images=1,
            unchanged_images=1,
            synchronized_image_paths=(),
        )

    def _fake_prepare_baseline(
        self,
        tag,
        command_runner,
        expected_previous_tag=None,
    ):
        previous_tag = expected_previous_tag or "STEIN_GATE"
        root = self.downloader.baseline_path(tag)
        root.mkdir(parents=True, exist_ok=True)
        for name in (
            "content-manifest-windows.json",
            "content-manifest-android.json",
        ):
            (root / name).write_text(name, encoding="utf-8")
        return self.downloader.ReleaseBaseline(
            tag=previous_tag,
            root=root,
            schema_version=1,
            hashes=self.downloader._tree_hashes(root),
        )

    @staticmethod
    def _result(returncode=0, stdout="", stderr=""):
        return subprocess.CompletedProcess([], returncode, stdout, stderr)

    def _preflight(self, *outcomes):
        return RecordingRunner([
            self._result(),
            self._result(1, stderr="HTTP 404: Not Found"),
            self._result(),
            *outcomes,
        ])

    def _run(self, runner, confirmation=""):
        return self.downloader.run_publish_pipeline(
            "cards-v2026.10.14.1",
            command_runner=runner,
            input_func=lambda prompt: confirmation,
        )

    def _cache_path(self, tag):
        return self.root / "CardContentPublish" / ".runs" / f"{tag}.crawl.json"

    def _write_cache(self, tag, cards=None):
        path = self._cache_path(tag)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(
            json.dumps(cards or [sample_card("TST-1-001")]),
            encoding="utf-8",
        )
        return path

    def _command_kinds(self, runner):
        kinds = []
        for arguments, _ in runner.calls:
            if arguments[:3] == ["gh", "auth", "status"]:
                kinds.append("gh-auth")
            elif arguments[:2] == ["gh", "api"]:
                kinds.append("gh-release")
            elif arguments[:3] == ["git", "status", "--porcelain"]:
                kinds.append("git-status")
            elif arguments and str(arguments[0]).endswith("python.exe"):
                kinds.append("crawler")
            elif arguments and arguments[0] == str(self.unity):
                kinds.append("unity")
            elif "-ValidateOnly" in arguments:
                kinds.append("validate")
            elif "publish-card-content.ps1" in " ".join(arguments):
                kinds.append("publish")
        return kinds

    def test_external_commands_decode_utf8_without_locale_dependent_failures(self):
        runner = RecordingRunner([self._result(stdout="✓ authenticated")])

        result = self.downloader._run_command(
            runner,
            ["gh", "auth", "status"],
            "gh auth status",
        )

        self.assertEqual(result.stdout, "✓ authenticated")
        self.assertEqual(runner.calls[0][1]["encoding"], "utf-8")
        self.assertEqual(runner.calls[0][1]["errors"], "replace")

    def test_python_child_environment_forces_utf8_and_unbuffered_output(self):
        environment = self.downloader._python_child_environment()

        self.assertEqual(environment["PYTHONIOENCODING"], "utf-8")
        self.assertEqual(environment["PYTHONUTF8"], "1")
        self.assertEqual(environment["PYTHONUNBUFFERED"], "1")
        self.assertEqual(environment["FYP_PYTHON"], sys.executable)

    def test_stream_command_forwards_unicode_and_retains_it_for_failures(self):
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            result = self.downloader._stream_command(
                [
                    sys.executable,
                    "-c",
                    "import sys; print('作品・進度'); sys.exit(7)",
                ],
                cwd=self.root,
                env=self.downloader._python_child_environment(),
                heartbeat_seconds=1,
            )

        self.assertEqual(result.returncode, 7)
        self.assertIn("作品・進度", output.getvalue())
        self.assertIn("作品・進度", result.stdout)

    def test_stream_command_emits_a_heartbeat_during_silence(self):
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            result = self.downloader._stream_command(
                [sys.executable, "-c", "import time; time.sleep(0.05)"],
                cwd=self.root,
                heartbeat_label="test phase",
                heartbeat_seconds=0.01,
            )

        self.assertEqual(result.returncode, 0)
        self.assertIn("test phase still running", output.getvalue())

    def test_stream_command_keeps_only_the_last_40_lines(self):
        result = self.downloader._stream_command(
            [
                sys.executable,
                "-c",
                "[print(f'line-{i}') for i in range(60)]",
            ],
            cwd=self.root,
            heartbeat_seconds=1,
            display_line=lambda line: False,
        )

        self.assertNotIn("line-0\n", result.stdout)
        self.assertIn("line-20\n", result.stdout)
        self.assertIn("line-59\n", result.stdout)

    def test_stream_command_terminates_child_on_keyboard_interrupt(self):
        process = mock.Mock()
        process.stdout = []
        process.wait.return_value = 0
        messages = mock.Mock()
        messages.get.side_effect = KeyboardInterrupt
        with (
            mock.patch.object(
                self.downloader.subprocess,
                "Popen",
                return_value=process,
            ),
            mock.patch.object(
                self.downloader.queue,
                "Queue",
                return_value=messages,
            ),
        ):
            with self.assertRaises(KeyboardInterrupt):
                self.downloader._stream_command(
                    ["fake-child"],
                    cwd=self.root,
                    heartbeat_seconds=1,
                )

        process.terminate.assert_called_once_with()
        process.wait.assert_called_once_with(timeout=5)

    def test_pipeline_prints_all_phases_in_order(self):
        runner = self._preflight(
            self._result(),
            self._result(),
            self._result(),
        )
        output = io.StringIO()

        with contextlib.redirect_stdout(output):
            report = self.downloader.run_publish_pipeline(
                "cards-phases",
                command_runner=runner,
                input_func=lambda prompt: "",
            )

        self.assertFalse(report.published)
        text = output.getvalue()
        expected = [
            "[1/7] Publishing preflight",
            "[2/7] Crawling all official titles",
            "[3/7] Aligning catalogs and synchronizing images",
            "[4/7] Starting Windows and Android Addressables build",
            "[6/7] Validating the local release payload",
            "[7/7] Awaiting publication confirmation",
        ]
        positions = [text.index(message) for message in expected]
        self.assertEqual(positions, sorted(positions))

        crawler_options = next(
            options
            for arguments, options in runner.calls
            if arguments and str(arguments[0]).endswith("python.exe")
        )
        self.assertEqual(crawler_options["env"]["PYTHONIOENCODING"], "utf-8")
        self.assertEqual(crawler_options["env"]["PYTHONUTF8"], "1")
        self.assertEqual(crawler_options["env"]["PYTHONUNBUFFERED"], "1")
        self.assertFalse(crawler_options.get("capture_output", False))
        unity_arguments = next(
            arguments
            for arguments, _ in runner.calls
            if arguments and arguments[0] == str(self.unity)
        )
        baseline_root = self.downloader.baseline_path("cards-phases")
        self.assertEqual(
            Path(unity_arguments[unity_arguments.index(
                "-cardContentBaselineRoot"
            ) + 1]),
            baseline_root,
        )
        validate_arguments = next(
            arguments
            for arguments, _ in runner.calls
            if "-ValidateOnly" in arguments
        )
        self.assertEqual(
            Path(validate_arguments[validate_arguments.index(
                "-PreviousRoot"
            ) + 1]),
            baseline_root,
        )

    def test_fresh_crawl_writes_directly_to_tag_scoped_cache(self):
        tag = "cards-fresh-cache"
        runner = self._preflight(
            self._result(),
            self._result(),
            self._result(),
        )

        self.downloader.run_publish_pipeline(
            tag,
            command_runner=runner,
            input_func=lambda prompt: "",
        )

        crawler_arguments = next(
            arguments
            for arguments, _ in runner.calls
            if arguments and str(arguments[0]).endswith("python.exe")
        )
        output_index = crawler_arguments.index("--output") + 1
        self.assertEqual(
            Path(crawler_arguments[output_index]),
            self._cache_path(tag),
        )

    def test_completed_cache_skips_crawler_and_is_used_for_source_sync(self):
        tag = "cards-reuse-cache"
        cache = self._write_cache(tag)
        runner = self._preflight(self._result(), self._result())

        self.downloader.run_publish_pipeline(
            tag,
            command_runner=runner,
            input_func=lambda prompt: "",
        )

        self.assertNotIn("crawler", self._command_kinds(runner))
        self.downloader._perform_source_sync.assert_called_once_with(
            cache,
            False,
            None,
            "ExBurst unavailable",
        )

    def test_source_sync_failure_keeps_completed_cache(self):
        tag = "cards-sync-failure"
        cache = self._write_cache(tag)
        self.downloader._perform_source_sync.side_effect = RuntimeError(
            "source sync failed"
        )
        runner = self._preflight()

        with self.assertRaisesRegex(RuntimeError, "source sync failed"):
            self.downloader.run_publish_pipeline(
                tag,
                command_runner=runner,
                input_func=lambda prompt: "",
            )

        self.assertTrue(cache.is_file())
        self.assertNotIn("crawler", self._command_kinds(runner))

    def test_corrupt_cache_fails_before_source_sync(self):
        cases = {
            "invalid-json": "{not-json",
            "object-root": "{}",
            "empty-list": "[]",
            "missing-card-id": json.dumps([{"ImageUrl": "https://x/1.png"}]),
            "missing-image-url": json.dumps([{"CardId": "TST-1"}]),
        }
        for suffix, content in cases.items():
            with self.subTest(suffix=suffix):
                tag = f"cards-corrupt-{suffix}"
                cache = self._cache_path(tag)
                cache.parent.mkdir(parents=True, exist_ok=True)
                cache.write_text(content, encoding="utf-8")
                runner = self._preflight()
                self.downloader._perform_source_sync.reset_mock()

                with self.assertRaises((ValueError, json.JSONDecodeError)):
                    self.downloader.run_publish_pipeline(
                        tag,
                        command_runner=runner,
                        input_func=lambda prompt: "",
                    )

                self.assertTrue(cache.is_file())
                self.assertNotIn("crawler", self._command_kinds(runner))
                self.downloader._perform_source_sync.assert_not_called()

    def test_receipt_failure_keeps_cache(self):
        tag = "cards-receipt-failure"
        cache = self._write_cache(tag)
        runner = self._preflight()
        with mock.patch.object(
            self.downloader,
            "_write_receipt",
            side_effect=OSError("receipt write failed"),
        ):
            with self.assertRaisesRegex(OSError, "receipt write failed"):
                self.downloader.run_publish_pipeline(
                    tag,
                    command_runner=runner,
                    input_func=lambda prompt: "",
                )

        self.assertTrue(cache.is_file())
        self.assertNotIn("crawler", self._command_kinds(runner))

    def test_successful_source_receipt_removes_cache(self):
        tag = "cards-cache-cleanup"
        cache = self._write_cache(tag)
        runner = self._preflight(self._result(), self._result())

        self.downloader.run_publish_pipeline(
            tag,
            command_runner=runner,
            input_func=lambda prompt: "",
        )

        self.assertFalse(cache.exists())
        self.assertTrue(self.downloader.receipt_path(tag).is_file())

    def test_crawler_failure_stops_before_source_build_validation_and_confirmation(self):
        runner = self._preflight(self._result(9, stderr="crawl failed"))
        confirmation = mock.Mock(return_value="PUBLISH")

        with self.assertRaisesRegex(RuntimeError, "crawl"):
            self.downloader.run_publish_pipeline(
                "cards-v2026.10.14.1",
                command_runner=runner,
                input_func=confirmation,
            )

        self.assertEqual(
            self._command_kinds(runner),
            ["gh-auth", "gh-release", "git-status", "crawler"],
        )
        self.downloader._perform_source_sync.assert_not_called()
        confirmation.assert_not_called()

    def test_unity_and_validation_failures_short_circuit_publication(self):
        cases = (
            ("Unity", [self._result(), self._result(7, stderr="unity failed")], ["crawler", "unity"]),
            ("validation", [self._result(), self._result(), self._result(8, stderr="invalid")], ["crawler", "unity", "validate"]),
        )
        for message, outcomes, tail in cases:
            with self.subTest(message=message):
                runner = self._preflight(*outcomes)
                confirmation = mock.Mock(return_value="PUBLISH")
                with self.assertRaisesRegex(RuntimeError, message):
                    self.downloader.run_publish_pipeline(
                        f"cards-{message.lower()}",
                        command_runner=runner,
                        input_func=confirmation,
                    )
                self.assertEqual(self._command_kinds(runner)[-len(tail):], tail)
                confirmation.assert_not_called()

    def test_only_exact_publish_confirmation_runs_real_publish_once(self):
        for index, confirmation in enumerate(("publish", "", " PUBLISH ")):
            with self.subTest(confirmation=confirmation):
                runner = self._preflight(self._result(), self._result(), self._result())
                report = self.downloader.run_publish_pipeline(
                    f"cards-cancel-{index}",
                    command_runner=runner,
                    input_func=lambda prompt, value=confirmation: value,
                )
                self.assertFalse(report.published)
                self.assertEqual(self._command_kinds(runner).count("publish"), 0)

        runner = self._preflight(
            self._result(),
            self._result(),
            self._result(),
            self._result(),
        )
        report = self.downloader.run_publish_pipeline(
            "cards-publish",
            command_runner=runner,
            input_func=lambda prompt: "PUBLISH",
        )
        self.assertTrue(report.published)
        kinds = self._command_kinds(runner)
        self.assertEqual(kinds.count("validate"), 1)
        self.assertEqual(kinds.count("publish"), 1)
        self.assertLess(kinds.index("validate"), kinds.index("publish"))

    def test_existing_remote_tag_stops_before_crawl(self):
        runner = RecordingRunner([self._result(), self._result()])

        with self.assertRaisesRegex(ValueError, "already exists"):
            self._run(runner)

        self.assertEqual(self._command_kinds(runner), ["gh-auth", "gh-release"])

    def test_unrecognized_local_publish_output_stops_before_crawl(self):
        publish_root = self.root / "CardContentPublish" / "cards-local"
        publish_root.mkdir(parents=True)
        (publish_root / "unknown.bin").write_bytes(b"unknown")
        runner = self._preflight()

        with self.assertRaisesRegex(RuntimeError, "local publish"):
            self.downloader.run_publish_pipeline(
                "cards-local",
                command_runner=runner,
                input_func=lambda prompt: "PUBLISH",
            )

        self.assertNotIn("crawler", self._command_kinds(runner))

    def test_git_status_is_scoped_and_controlled_dirt_without_receipt_is_rejected(self):
        runner = RecordingRunner([
            self._result(),
            self._result(1, stderr="HTTP 404"),
            self._result(stdout=" M Assets/Resources/UA-Cards/ua_cards_cloud.json\n"),
        ])

        with self.assertRaisesRegex(RuntimeError, "controlled") as caught:
            self._run(runner)

        self.assertIn(
            "Assets/Resources/UA-Cards/ua_cards_cloud.json",
            str(caught.exception),
        )
        status_arguments = runner.calls[-1][0]
        self.assertIn("Assets/AddressableAssetsData", status_arguments)
        self.assertNotIn(".", status_arguments)

    def test_matching_receipts_resume_at_the_next_phase(self):
        controlled = self.downloader._collect_controlled_hashes(())
        for phase, expected_tail in (
            ("source-synced", ["unity", "validate"]),
            ("built", ["validate"]),
        ):
            with self.subTest(phase=phase):
                publish_hashes = (
                    self.downloader._tree_hashes(self.root / "CardContentPublish" / "cards-resume")
                    if phase == "built"
                    else {}
                )
                self.downloader._write_receipt(
                    "cards-resume",
                    "STEIN_GATE",
                    phase,
                    controlled,
                    self._fake_prepare_baseline(
                        "cards-resume",
                        None,
                    ).hashes,
                    publish_hashes,
                )
                runner = self._preflight(self._result(), self._result())
                report = self.downloader.run_publish_pipeline(
                    "cards-resume",
                    command_runner=runner,
                    input_func=lambda prompt: "",
                )
                self.assertFalse(report.published)
                kinds = self._command_kinds(runner)
                self.assertNotIn("crawler", kinds)
                self.assertEqual(kinds[-len(expected_tail):], expected_tail)

    def test_receipt_hash_mismatch_is_rejected_before_resume(self):
        self.cloud.write_text("[]\n", encoding="utf-8")
        controlled = self.downloader._collect_controlled_hashes(())
        self.downloader._write_receipt(
            "cards-resume",
            "STEIN_GATE",
            "source-synced",
            controlled,
            self._fake_prepare_baseline(
                "cards-resume",
                None,
            ).hashes,
            {},
        )
        self.cloud.write_text("[{}]\n", encoding="utf-8")
        runner = self._preflight()

        with self.assertRaisesRegex(RuntimeError, "hash"):
            self.downloader.run_publish_pipeline(
                "cards-resume",
                command_runner=runner,
                input_func=lambda prompt: "PUBLISH",
            )

        self.assertNotIn("crawler", self._command_kinds(runner))

    def test_english_change_during_build_is_rejected_before_built_receipt(self):
        tag = 'cards-english-build-race'
        english = self.cloud.with_name('ua_card_text_en.json')
        english.write_text('{"SchemaVersion":1,"Source":"https://exburst.dev/ua/series/EVA","Translations":[]}', encoding='utf-8')
        runner = self._preflight()
        def changing_runner(arguments, **kwargs):
            result = runner(arguments, **kwargs)
            if Path(arguments[0]) == self.unity:
                english.write_text('{"changed":true}', encoding='utf-8')
            return result
        with self.assertRaisesRegex(RuntimeError, 'English.*hash'):
            self.downloader.run_publish_pipeline(tag, command_runner=changing_runner,
                input_func=lambda _: self.fail('Changed sources must never reach publication'))
        self.assertEqual(self.downloader._load_receipt(tag)['Phase'], 'source-synced')

    def test_resume_reports_retained_or_unavailable_english_status(self):
        for has_english in (False, True):
            tag = 'cards-resume-english-' + str(has_english).lower()
            if has_english:
                self.cloud.with_name('ua_card_text_en.json').write_text('{}', encoding='utf-8')
            controlled = self.downloader._collect_controlled_hashes(())
            self.downloader._write_receipt(tag, 'STEIN_GATE', 'source-synced', controlled,
                self._fake_prepare_baseline(tag, None).hashes, {})
            output = io.StringIO()
            with contextlib.redirect_stdout(output):
                self.downloader.run_publish_pipeline(tag, command_runner=self._preflight(), input_func=lambda _: '')
            self.assertIn('English translations: ' + ('retained' if has_english else 'unavailable') + ' (', output.getvalue())

    def test_resume_rejects_old_receipt_without_english_hashes(self):
        tag = 'cards-old-receipt'
        controlled = self.downloader._collect_controlled_hashes(())
        for key in list(controlled):
            if key.endswith('/ua_card_text_en.json'):
                del controlled[key]
        self.downloader._write_receipt(tag, 'STEIN_GATE', 'source-synced', controlled,
            self._fake_prepare_baseline(tag, None).hashes, {})
        with self.assertRaisesRegex(RuntimeError, 'English'):
            self.downloader.run_publish_pipeline(tag, command_runner=self._preflight(),
                input_func=lambda _: self.fail('Publication confirmation must not be reached'))

    def test_resume_rejects_english_file_added_after_missing_marker(self):
        tag = 'cards-english-tampered'
        controlled = self.downloader._collect_controlled_hashes(())
        self.downloader._write_receipt(tag, 'STEIN_GATE', 'source-synced', controlled,
            self._fake_prepare_baseline(tag, None).hashes, {})
        self.cloud.with_name('ua_card_text_en.json').write_bytes(b'{}')
        with self.assertRaisesRegex(RuntimeError, 'hash mismatch'):
            self.downloader.run_publish_pipeline(tag, command_runner=self._preflight(), input_func=lambda _: '')

    def test_receipt_schema_two_pins_and_verifies_baseline_hashes(self):
        tag = "cards-baseline-receipt"
        baseline = self._fake_prepare_baseline(tag, None)
        controlled = self.downloader._collect_controlled_hashes(())
        receipt = self.downloader._write_receipt(
            tag,
            baseline.tag,
            "source-synced",
            controlled,
            baseline.hashes,
            {},
        )

        self.assertEqual(
            set(receipt),
            {
                "SchemaVersion",
                "Tag",
                "PreviousTag",
                "Phase",
                "ControlledHashes",
                "BaselineHashes",
                "PublishRootHashes",
            },
        )
        self.assertEqual(receipt["SchemaVersion"], 2)
        self.assertEqual(receipt["PreviousTag"], "STEIN_GATE")

        first_baseline_file = next(baseline.root.iterdir())
        first_baseline_file.write_text("changed", encoding="utf-8")
        runner = self._preflight()
        with self.assertRaisesRegex(RuntimeError, "baseline hash"):
            self.downloader.run_publish_pipeline(
                tag,
                command_runner=runner,
                input_func=lambda prompt: "PUBLISH",
            )
        self.assertNotIn("unity", self._command_kinds(runner))

    def test_menu_options_four_and_five_select_incremental_and_full_modes(self):
        with mock.patch.object(self.downloader, "run_publish_pipeline") as pipeline:
            with mock.patch("builtins.input", side_effect=["4", "cards-four"]):
                self.downloader.main()
            with mock.patch("builtins.input", side_effect=["5", "cards-five"]):
                self.downloader.main()

        self.assertEqual(
            pipeline.call_args_list,
            [mock.call("cards-four", False), mock.call("cards-five", True)],
        )


if __name__ == "__main__":
    unittest.main()
