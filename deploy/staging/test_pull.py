import hashlib
import io
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch, call
import zipfile

import pull


class PullTest(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.version = (100, 2, "a" * 40)
        self.run = dict(id=100, run_attempt=2, head_sha=self.version[2], head_branch="dev",
                        head_repository={"full_name": pull.REPO}, event="push",
                        status="completed", conclusion="success")
        self.artifact = dict(id=771, name="staging-" + self.version[2] + "-2", expired=False)
        self.bundle(pull.JARS)
        self.mock("ROOT", self.root)
        self.mock("metadata").side_effect = lambda path: (
            {"workflow_runs": [self.run]} if "workflows/" in path else {"artifacts": [self.artifact]})
        self.mock("github").side_effect = lambda path: io.BytesIO(self.data)
        self.service = self.mock("service")
        self.restart = self.mock("restart")

    def mock(self, name, *args):
        change = patch.object(pull, name, *args)
        self.addCleanup(change.stop)
        return change.start()

    def bundle(self, names):
        data = io.BytesIO()
        with zipfile.ZipFile(data, "w") as archive:
            for name in names:
                archive.writestr(name, b"test")
        self.data = data.getvalue()
        self.artifact["digest"] = "sha256:" + hashlib.sha256(self.data).hexdigest()

    def test_only_successful_dev_push(self):
        for field, bad in dict(event="pull_request", head_branch="main", conclusion="failure",
                               status="queued", head_repository={"full_name": "fork/example"}).items():
            with patch.dict(self.run, {field: bad}):
                self.assertIsNone(pull.latest())

    def test_tampering_and_unexpected_paths_rejected(self):
        self.data += b"changed"
        with self.assertRaisesRegex(ValueError, "digest"):
            pull.deploy()
        self.bundle(pull.JARS | {"../unexpected"})
        with self.assertRaisesRegex(ValueError, "bundle"):
            pull.deploy()
        self.service.assert_not_called()

    def test_superseded_build_is_not_activated(self):
        with patch.object(pull, "latest", side_effect=[self.version, None]):
            pull.deploy()
        self.service.assert_not_called()

    def test_restart_failure_restores_last_good_jar_and_quarantines_bad_build(self):
        pull.deploy()
        old = self.root / (self.root / "last-good").read_text() / "server.jar"
        pull.deploy()
        self.restart.assert_called_once()
        self.run["id"] = 101
        self.restart.side_effect = [RuntimeError("unhealthy"), None]
        with self.assertRaisesRegex(RuntimeError, "unhealthy"):
            pull.deploy()
        self.assertTrue((self.root / "current.jar").samefile(old))
        with self.assertRaisesRegex(RuntimeError, "quarantined"):
            pull.deploy()
        self.assertEqual(self.restart.call_count, 3)

    def test_interrupted_switch_restores_good_version_before_network_access(self):
        pull.deploy()
        old = self.root / (self.root / "last-good").read_text() / "server.jar"
        self.run["id"] = 101
        self.restart.side_effect = [KeyboardInterrupt(), None]
        with self.assertRaises(KeyboardInterrupt):
            pull.deploy()
        self.assertFalse((self.root / "current.jar").samefile(old))
        with patch.object(pull, "latest", side_effect=ConnectionError), self.assertRaises(ConnectionError):
            pull.deploy()
        self.assertTrue((self.root / "current.jar").samefile(old))
        self.assertFalse((self.root / "pending").exists())

    def test_migration_failure_does_not_restart_api(self):
        self.service.side_effect = RuntimeError("migration")
        with self.assertRaisesRegex(RuntimeError, "migration"):
            pull.deploy()
        self.restart.assert_not_called()
        self.assertFalse((self.root / "current.jar").exists())

    def test_first_failure_stops_service(self):
        self.restart.side_effect = RuntimeError("not ready")
        with self.assertRaises(RuntimeError):
            pull.deploy()
        self.assertEqual(self.service.call_args_list[-1], call("stop", "mydefense.service"))
        self.assertFalse((self.root / "current.jar").exists())


if __name__ == "__main__":
    unittest.main()
