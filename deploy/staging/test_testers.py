import tempfile
import unittest
from pathlib import Path
from testers import update


class TesterAdminTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.path = Path(directory.name) / "approved"

    def test_approve_revoke(self):
        code = "ABCD-EF12-3456-7890-1234"
        normalized = "abcdef12345678901234"
        self.assertEqual([], update(self.path, "list", None))
        self.assertEqual([normalized], update(self.path, "approve", code))
        self.assertEqual((normalized + "\n").encode(), self.path.read_bytes())
        self.assertEqual([normalized], update(self.path, "approve", normalized))
        update(self.path, "approve", "0" * 20)
        self.assertEqual(["0" * 20], update(self.path, "revoke", code))
        self.assertEqual([], update(self.path, "revoke", "0" * 20))
        self.assertEqual(b"", self.path.read_bytes())
        with self.assertRaises(ValueError):
            update(self.path, "revoke", code)

    def test_reject_bad_input_without_change(self):
        for value in ("", "f" * 21, "g" * 20, "1234\n" * 5, "a" * 43):
            with self.assertRaises(ValueError):
                update(self.path, "approve", value)
        self.assertFalse(self.path.exists())
        self.path.write_bytes(b"invalid\n")
        with self.assertRaises(ValueError):
            update(self.path, "approve", "0" * 20)
        self.assertEqual(b"invalid\n", self.path.read_bytes())

    def test_dont_exceed_server_limit(self):
        original = "".join(f"{i:020x}\n" for i in range(65536 // 21)).encode()
        self.path.write_bytes(original)
        with self.assertRaises(ValueError):
            update(self.path, "approve", "f" * 20)
        self.assertEqual(original, self.path.read_bytes())


if __name__ == "__main__":
    unittest.main()
