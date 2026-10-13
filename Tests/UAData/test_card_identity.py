import csv
import importlib.util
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


if __name__ == "__main__":
    unittest.main()
