import csv
import re
import unittest
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
STATES = {"unported", "ported", "partial", "matched"}


class LedgerTests(unittest.TestCase):
    def setUp(self):
        with open(ROOT / "docs/ledger.csv", newline="", encoding="utf-8") as f:
            self.rows = list(csv.DictReader(f))
        self.source = "\n".join(p.read_text(encoding="utf-8") for p in (ROOT / "src/OpenIC2.Engine").rglob("*.cs") if "obj" not in p.parts)
        self.harness = "".join((ROOT / "harness" / f).read_text(encoding="utf-8") for f in ("m1.py", "m2.py", "m3.py", "m3_dialogs.py", "m4.py", "m5.py", "m6.py"))

    def test_every_game_function_is_listed_once(self):
        self.assertEqual(max(Counter(r["address"] for r in self.rows).values()), 1)
        self.assertEqual(sum(r["kind"] != "library" for r in self.rows), 444)

    def test_states_carry_what_they_claim(self):
        for r in self.rows:
            with self.subTest(r["address"]):
                self.assertRegex(r["address"], r"^00[0-9a-f]{6}$")
                self.assertIn(r["state"], STATES)
                self.assertEqual(bool(r["port"]), r["state"] != "unported")
                self.assertEqual(bool(r["check"]), r["state"] in ("partial", "matched"))
                if r["check"]:
                    self.assertTrue(re.search(rf"\b{r['check']}\b", self.harness), "no such check in harness/")
                if re.fullmatch(r"\w+\.\w+", r["port"]) and not r["port"].startswith("Math."):
                    self.assertTrue(re.search(r"\b" + r["port"].split(".")[1] + r"(\(|\s*=>|\s*\{|\s*:|\n)", self.source), "no such method")
                    self.assertTrue(f'riginal 0x{r["address"][2:].upper()}' in self.source, "address not cited in the port")


if __name__ == "__main__":
    unittest.main()
