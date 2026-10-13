import csv
import copy
import contextlib
import importlib.util
import io
import json
import re
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
MODULE_PATH = (
    ROOT / "Assets" / "Resources" / "UA-Cards" / "card_identity.py"
)
VECTORS_PATH = Path(__file__).with_name("card_identity_vectors.tsv")


def load_card_identity():
    spec = importlib.util.spec_from_file_location(
        "card_identity",
        MODULE_PATH,
    )
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Cannot load card identity module: {MODULE_PATH}")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def read_vectors():
    with VECTORS_PATH.open(newline="", encoding="utf-8") as source:
        return [
            row
            for row in csv.reader(source, delimiter="\t")
            if row and not row[0].startswith("#")
        ]


class CanonicalCardKeyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.identity = load_card_identity()

    def test_valid_shared_vectors_return_expected_key(self):
        for row in read_vectors():
            if row[0] != "valid":
                continue
            with self.subTest(card_id=row[1]):
                self.assertEqual(
                    self.identity.canonical_card_key(row[1]),
                    row[2],
                )

    def test_invalid_shared_vectors_raise_value_error(self):
        for row in read_vectors():
            if row[0] != "invalid":
                continue
            card_id = row[1]
            if card_id == "<EMPTY>":
                card_id = ""
            card_id = card_id.replace("<LEADING_SPACE>", " ")
            card_id = card_id.replace("<TRAILING_SPACE>", " ")
            with self.subTest(card_id=card_id):
                with self.assertRaises(ValueError):
                    self.identity.canonical_card_key(card_id)


def sample_card(card_id, image_url=None, **changes):
    card = {
        "CardId": card_id,
        "Name": "Sample",
        "CardType": "キャラクター",
        "Series": "Series",
        "Traits": "-",
        "Body": "-",
        "BP": "1000",
        "APConsumption": "1",
        "EnergyReq": "1赤1",
        "GeneratedEnergy": "赤1",
        "ImageUrl": image_url or (
            "https://example.test/" + card_id.replace("/", "_") + ".png"
        ),
        "EffectText1": "[登場時]カードを1枚引く。",
        "TriggerEffect": "-",
    }
    card.update(changes)
    return card


def resolution_for(cards, fields, authority=None, overrides=None):
    members = sorted(card["CardId"] for card in cards)
    by_id = {card["CardId"]: card for card in cards}
    printed_id = cards[0]["CardId"].split("/", 1)[1].rstrip("★")
    canonical_key = re.sub(r"([0-9])[A-Za-z]+$", r"\1", printed_id)
    return {
        "CanonicalKey": canonical_key,
        "Members": members,
        "AuthoritativeCardId": authority or members[0],
        "ExpectedConflicts": {
            field: {
                member: by_id[member].get(field)
                for member in members
            }
            for field in fields
        },
        "FieldOverrides": overrides or {},
        "Reason": "Reviewed against the official card image.",
    }


class ConflictScannerTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.identity = load_card_identity()

    def test_duplicate_full_card_id_is_rejected(self):
        card = sample_card("UA01BT/TST-1-001C")

        with self.assertRaises(self.identity.CardIdentityValidationError):
            self.identity.find_conflicts([card, copy.deepcopy(card)])

    def test_new_fields_participate_without_a_field_allowlist(self):
        first = sample_card("UA01BT/TST-1-001C", FutureField="A")
        second = sample_card("UAPR/TST-1-001C", FutureField="B")

        conflicts = self.identity.find_conflicts([first, second])

        self.assertEqual(len(conflicts), 1)
        self.assertEqual(
            list(conflicts[0]["Fields"]),
            ["FutureField"],
        )

    def test_missing_field_and_empty_field_are_distinct(self):
        first = sample_card("UA01BT/TST-1-001C")
        second = sample_card("UAPR/TST-1-001C", FutureField="")

        conflict = self.identity.find_conflicts([first, second])[0]

        values = conflict["Fields"]["FutureField"]
        self.assertIsNone(values[first["CardId"]]["Raw"])
        self.assertEqual(values[second["CardId"]]["Raw"], "")

    def test_printing_fields_do_not_create_gameplay_conflicts(self):
        first = sample_card("UA01BT/TST-1-001C")
        second = sample_card(
            "UAPR/TST-1-001C",
            "https://example.test/parallel.png",
        )

        self.assertEqual(self.identity.find_conflicts([first, second]), [])


class TextNormalizationTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.identity = load_card_identity()

    def test_explicit_format_differences_compare_equal_without_mutation(self):
        original = "［登場時］  カードを1枚引く。\r\n（任意）"
        equivalent = "[登場時] カードを1枚引く. (任意)"
        cards = [
            sample_card("UA01BT/TST-1-002C", EffectText1=original),
            sample_card("UAPR/TST-1-002C", EffectText1=equivalent),
        ]

        self.assertEqual(self.identity.find_conflicts(cards), [])
        self.assertEqual(cards[0]["EffectText1"], original)
        self.assertEqual(cards[1]["EffectText1"], equivalent)

    def test_semantic_text_change_remains_a_conflict(self):
        cards = [
            sample_card(
                "UA01BT/TST-1-003C",
                EffectText1="カードを1枚引く。",
            ),
            sample_card(
                "UAPR/TST-1-003C",
                EffectText1="カードを2枚引く。",
            ),
        ]

        conflict = self.identity.find_conflicts(cards)[0]

        self.assertIn("EffectText1", conflict["Fields"])
        values = conflict["Fields"]["EffectText1"]
        self.assertEqual(
            values[cards[0]["CardId"]]["Normalized"],
            "カードを1枚引く.",
        )
        self.assertEqual(
            values[cards[1]["CardId"]]["Normalized"],
            "カードを2枚引く.",
        )

    def test_non_effect_text_is_compared_exactly(self):
        cards = [
            sample_card("UA01BT/TST-1-004C", Name="Ａ"),
            sample_card("UAPR/TST-1-004C", Name="A"),
        ]

        conflict = self.identity.find_conflicts(cards)[0]

        self.assertIn("Name", conflict["Fields"])


class ResolutionSchemaTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.identity = load_card_identity()
        cls.cards = [
            sample_card("UA01BT/TST-1-005C", Traits="Original"),
            sample_card("UAPR/TST-1-005C", Traits="Reprint"),
        ]
        cls.valid = resolution_for(cls.cards, ["Traits"])

    def load_payload(self, payload):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "resolutions.json"
            path.write_text(
                json.dumps(payload, ensure_ascii=False),
                encoding="utf-8",
            )
            return self.identity.load_resolutions(path)

    def assert_invalid(self, payload):
        with self.assertRaises(self.identity.CardIdentityValidationError):
            self.load_payload(payload)

    def test_valid_resolution_loads(self):
        loaded = self.load_payload([self.valid])

        self.assertEqual(loaded, [self.valid])

    def test_duplicate_json_key_is_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "resolutions.json"
            path.write_text(
                '[{"CanonicalKey":"A","CanonicalKey":"B"}]',
                encoding="utf-8",
            )

            with self.assertRaises(self.identity.CardIdentityValidationError):
                self.identity.load_resolutions(path)

    def test_resolution_root_must_be_an_array(self):
        self.assert_invalid({"Resolutions": []})

    def test_resolution_rejects_unknown_or_missing_fields(self):
        unknown = copy.deepcopy(self.valid)
        unknown["Unexpected"] = True
        missing = copy.deepcopy(self.valid)
        del missing["Reason"]

        self.assert_invalid([unknown])
        self.assert_invalid([missing])

    def test_resolution_members_must_be_sorted_unique_and_complete(self):
        reversed_members = copy.deepcopy(self.valid)
        reversed_members["Members"].reverse()
        duplicate_member = copy.deepcopy(self.valid)
        duplicate_member["Members"][1] = duplicate_member["Members"][0]
        missing_snapshot_member = copy.deepcopy(self.valid)
        del missing_snapshot_member["ExpectedConflicts"]["Traits"][
            missing_snapshot_member["Members"][1]
        ]

        self.assert_invalid([reversed_members])
        self.assert_invalid([duplicate_member])
        self.assert_invalid([missing_snapshot_member])

    def test_resolution_authority_and_key_must_match_members(self):
        missing_authority = copy.deepcopy(self.valid)
        missing_authority["AuthoritativeCardId"] = "UA99BT/TST-1-005C"
        wrong_key = copy.deepcopy(self.valid)
        wrong_key["CanonicalKey"] = "TST-1-999"

        self.assert_invalid([missing_authority])
        self.assert_invalid([wrong_key])

    def test_resolution_rejects_empty_reason_and_printing_overrides(self):
        empty_reason = copy.deepcopy(self.valid)
        empty_reason["Reason"] = "  "
        printing_override = copy.deepcopy(self.valid)
        printing_override["FieldOverrides"] = {"CardId": "rewritten"}

        self.assert_invalid([empty_reason])
        self.assert_invalid([printing_override])

    def test_resolution_keys_must_be_unique(self):
        self.assert_invalid([self.valid, copy.deepcopy(self.valid)])


class ResolutionApplicationTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.identity = load_card_identity()

    def test_authoritative_fields_copy_without_changing_printing_identity(self):
        cards = [
            sample_card(
                "UA01BT/TST-1-006C",
                "https://example.test/original.png",
                Traits="Official",
                FutureField="Keep",
            ),
            sample_card(
                "UAPR/TST-1-006C",
                "https://example.test/reprint.png",
                Traits="Missing",
                FutureField="Wrong",
            ),
        ]
        resolution = resolution_for(
            cards,
            ["FutureField", "Traits"],
            authority=cards[0]["CardId"],
        )

        synchronized = self.identity.synchronize_cards(cards, [resolution])

        self.assertEqual(self.identity.find_conflicts(synchronized), [])
        by_id = {card["CardId"]: card for card in synchronized}
        self.assertEqual(by_id[cards[1]["CardId"]]["Traits"], "Official")
        self.assertEqual(by_id[cards[1]["CardId"]]["FutureField"], "Keep")
        self.assertEqual(
            by_id[cards[0]["CardId"]]["ImageUrl"],
            "https://example.test/original.png",
        )
        self.assertEqual(
            by_id[cards[1]["CardId"]]["ImageUrl"],
            "https://example.test/reprint.png",
        )
        self.assertEqual(cards[1]["Traits"], "Missing")

    def test_rez_override_wins_over_incorrect_bt_value(self):
        cards = [
            sample_card("UA40BT/REZ-1-086U", GeneratedEnergy="0"),
            sample_card("UAPR/REZ-1-086U", GeneratedEnergy="紫1"),
        ]
        resolution = resolution_for(
            cards,
            ["GeneratedEnergy"],
            authority=cards[0]["CardId"],
            overrides={"GeneratedEnergy": "紫1"},
        )

        synchronized = self.identity.synchronize_cards(cards, [resolution])

        self.assertEqual(
            {card["GeneratedEnergy"] for card in synchronized},
            {"紫1"},
        )

    def test_new_member_and_stale_non_text_value_invalidate_resolution(self):
        cards = [
            sample_card("UA01BT/TST-1-007C", Traits="A"),
            sample_card("UAPR/TST-1-007C", Traits="B"),
        ]
        resolution = resolution_for(cards, ["Traits"])
        new_member = sample_card("UA01ST/TST-1-007C", Traits="A")
        stale_cards = copy.deepcopy(cards)
        stale_cards[1]["Traits"] = "Changed"

        with self.assertRaises(self.identity.CardIdentityValidationError):
            self.identity.synchronize_cards(cards + [new_member], [resolution])
        with self.assertRaises(self.identity.CardIdentityValidationError):
            self.identity.synchronize_cards(stale_cards, [resolution])

    def test_text_snapshot_allows_format_only_change_but_not_semantic_change(self):
        cards = [
            sample_card(
                "UA01BT/TST-1-008C",
                EffectText1="カードを1枚引く。",
            ),
            sample_card(
                "UAPR/TST-1-008C",
                EffectText1="カードを2枚引く。",
            ),
        ]
        resolution = resolution_for(cards, ["EffectText1"])
        format_change = copy.deepcopy(cards)
        format_change[0]["EffectText1"] = "  カードを1枚引く.\r\n"
        semantic_change = copy.deepcopy(cards)
        semantic_change[0]["EffectText1"] = "カードを3枚引く。"

        self.identity.synchronize_cards(format_change, [resolution])
        with self.assertRaises(self.identity.CardIdentityValidationError):
            self.identity.synchronize_cards(semantic_change, [resolution])

    def test_resolution_must_cover_exact_current_conflict_fields(self):
        cards = [
            sample_card("UA01BT/TST-1-009C", Traits="A", Body="One"),
            sample_card("UAPR/TST-1-009C", Traits="B", Body="Two"),
        ]
        missing_field = resolution_for(cards, ["Traits"])
        extra_field = resolution_for(cards, ["Traits", "Body", "Name"])

        with self.assertRaises(self.identity.CardIdentityValidationError):
            self.identity.synchronize_cards(cards, [missing_field])
        with self.assertRaises(self.identity.CardIdentityValidationError):
            self.identity.synchronize_cards(cards, [extra_field])


class ReportAndCatalogTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.identity = load_card_identity()

    def test_report_contains_audit_details_and_unanswered_skeleton(self):
        cards = [
            sample_card(
                "UA01BT/TST-1-010C",
                EffectText1="カードを1枚引く。",
            ),
            sample_card(
                "UAPR/TST-1-010C",
                EffectText1="カードを2枚引く。",
            ),
        ]
        try:
            self.identity.synchronize_cards(cards, [])
        except self.identity.CardIdentityValidationError as error:
            report = self.identity.format_conflict_report(error.issues)
        else:
            self.fail("An unresolved conflict unexpectedly passed.")

        self.assertIn("TST-1-010", report)
        self.assertIn("UA01BT/TST-1-010C", report)
        self.assertIn("UAPR/TST-1-010C", report)
        self.assertIn("发行来源: UA01BT", report)
        self.assertIn("BT 候选", report)
        self.assertIn("EffectText1", report)
        self.assertIn("カードを1枚引く", report)
        self.assertIn("Normalized", report)
        self.assertIn('"AuthoritativeCardId": ""', report)
        self.assertIn('"Reason": ""', report)

    def test_validate_catalog_pair_accepts_synchronized_printings(self):
        raw = [
            sample_card("UA01BT/TST-1-011C", Traits="A"),
            sample_card("UAPR/TST-1-011C", Traits="B"),
        ]
        resolution = resolution_for(raw, ["Traits"])
        cloud = self.identity.synchronize_cards(raw, [resolution])
        unity = copy.deepcopy(cloud)
        unity[0]["ImageUrl"] = "images/UA01BT_TST-1-011C"
        unity[1]["ImageUrl"] = "images/UAPR_TST-1-011C"

        self.identity.validate_catalog_pair(cloud, unity, [resolution])

    def test_safe_filename_uses_existing_windows_replacement_contract(self):
        self.assertEqual(
            self.identity.make_safe_filename("UA01BT/TST:1*011C"),
            "UA01BT_TST_1_011C",
        )

    def test_validate_catalog_pair_rejects_order_data_and_address_mismatch(self):
        cloud = [sample_card("UA01BT/TST-1-012C")]
        unity = copy.deepcopy(cloud)
        unity[0]["ImageUrl"] = "images/wrong"

        with self.assertRaises(self.identity.CardIdentityValidationError):
            self.identity.validate_catalog_pair(cloud, unity, [])

        unity[0]["ImageUrl"] = "images/UA01BT_TST-1-012C"
        unity[0]["BP"] = "2000"
        with self.assertRaises(self.identity.CardIdentityValidationError):
            self.identity.validate_catalog_pair(cloud, unity, [])

    def test_scan_cli_is_read_only_and_writes_a_report(self):
        cards = [
            sample_card("UA01BT/TST-1-013C", Traits="A"),
            sample_card("UAPR/TST-1-013C", Traits="B"),
        ]
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            input_path = root / "cards.json"
            resolutions_path = root / "resolutions.json"
            report_path = root / "report.txt"
            input_path.write_text(
                json.dumps(cards, ensure_ascii=False),
                encoding="utf-8",
            )
            resolutions_path.write_text("[]", encoding="utf-8")
            before = input_path.read_bytes()

            with contextlib.redirect_stdout(io.StringIO()):
                result = self.identity.main([
                    "scan",
                    "--input",
                    str(input_path),
                    "--resolutions",
                    str(resolutions_path),
                    "--report",
                    str(report_path),
                ])

            self.assertEqual(result, 1)
            self.assertEqual(input_path.read_bytes(), before)
            self.assertTrue(report_path.is_file())
            self.assertIn("TST-1-013", report_path.read_text(encoding="utf-8"))

    def test_validate_pair_cli_is_read_only_and_returns_zero(self):
        cloud = [sample_card("UA01BT/TST-1-014C")]
        unity = copy.deepcopy(cloud)
        unity[0]["ImageUrl"] = "images/UA01BT_TST-1-014C"
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            cloud_path = root / "cloud.json"
            unity_path = root / "unity.json"
            resolutions_path = root / "resolutions.json"
            cloud_path.write_text(
                json.dumps(cloud, ensure_ascii=False),
                encoding="utf-8",
            )
            unity_path.write_text(
                json.dumps(unity, ensure_ascii=False),
                encoding="utf-8",
            )
            resolutions_path.write_text("[]", encoding="utf-8")
            before = (cloud_path.read_bytes(), unity_path.read_bytes())

            with contextlib.redirect_stdout(io.StringIO()):
                result = self.identity.main([
                    "validate-pair",
                    "--cloud",
                    str(cloud_path),
                    "--unity",
                    str(unity_path),
                    "--resolutions",
                    str(resolutions_path),
                ])

            self.assertEqual(result, 0)
            self.assertEqual(
                (cloud_path.read_bytes(), unity_path.read_bytes()),
                before,
            )


if __name__ == "__main__":
    unittest.main()
