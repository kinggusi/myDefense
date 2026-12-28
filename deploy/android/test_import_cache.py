from pathlib import Path
from tempfile import TemporaryDirectory
from unittest import TestCase
from unittest.mock import patch

import import_cache as cache


class ImportCache(TestCase):
    def setUp(self):
        folder = TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        for name in ("ArtifactDB", "SourceAssetDB", "Artifacts/a", "ShaderCache/b", "Bee/other"):
            path = self.root / name
            path.parent.mkdir(exist_ok=True)
            path.write_bytes(b"test")

    def test_only_imports_are_reused(self):
        self.assertEqual(set(cache.PATHS), {"ArtifactDB", "SourceAssetDB", "Artifacts", "ShaderCache", cache.MARKER})
        self.assertTrue(cache.prepare_save(self.root, 0))
        self.assertTrue(cache.restore(self.root, True))
        self.assertTrue((self.root / "Artifacts/a").exists())
        self.assertFalse((self.root / cache.MARKER).exists())

    def test_partial_restore_only_drops_imports(self):
        cache.prepare_save(self.root, 0)
        (self.root / "Artifacts/a").write_bytes(b"truncated")
        self.assertFalse(cache.restore(self.root, True))
        self.assertEqual([p.name for p in self.root.iterdir()], ["Bee"])

    def test_miss_or_non_exact_restore_is_cold(self):
        cache.prepare_save(self.root, 0)
        self.assertFalse(cache.restore(self.root, False))
        self.assertEqual([p.name for p in self.root.iterdir()], ["Bee"])
        self.assertFalse(cache.restore(self.root / "missing", False))

    def test_budget_rejects_unknown_or_over_cap_usage(self):
        for used in (None, True, "0", -1, cache.MAX_TOTAL - 1):
            self.assertFalse(cache.prepare_save(self.root, used))
        with patch.object(cache, "MAX_IMPORT", 15):
            self.assertFalse(cache.prepare_save(self.root, 0))
        self.assertFalse((self.root / cache.MARKER).exists())

    def test_missing_imports_never_saved(self):
        (self.root / "ArtifactDB").unlink()
        with self.assertRaises(FileNotFoundError):
            cache.prepare_save(self.root, 0)
        self.assertFalse((self.root / cache.MARKER).exists())
