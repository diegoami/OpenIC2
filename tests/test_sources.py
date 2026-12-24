import json
import unittest

from check_sources import INDEX, validate


class SourceTests(unittest.TestCase):
    def setUp(self):
        self.rows = json.loads(INDEX.read_text(encoding="utf-8"))

    def test_index(self):
        self.assertEqual(validate(self.rows), len(self.rows))

    def test_duplicate(self):
        with self.assertRaises(ValueError):
            validate(self.rows + self.rows)

    def test_bad_fields(self):
        for field, value in (("id", ""), ("ref", "main"), ("kind", "verified"),
                             ("repo", "local"), ("path", "../private.md"),
                             ("path", "game.SAV")):
            with self.subTest(field=field, value=value):
                with self.assertRaises(ValueError):
                    validate([{**self.rows[0], field: value}])

    def test_missing_data(self):
        for value in ([], {}, [None], [{}]):
            with self.assertRaises(ValueError):
                validate(value)
