"""No accounts, keys, uploads or network required."""
from pathlib import Path
from unittest import TestCase, main
from unittest.mock import patch

import distribute as d

APP = "1:123:android:abcdef"
ROOT = "projects/123/apps/" + APP
RELEASE = ROOT + "/releases/xyz"
OP = RELEASE + "/operations/check"
DONE = {"done": True, "response": {"release": {"name": RELEASE, "buildVersion": "101"}}}
APK = Path("MyDefense-Staging.apk")
TREE = {"tree": [{"path": "Client", "sha": "cafe"}]}


class Distribution(TestCase):
    def setUp(self):
        for target, value in [("subprocess.check_output", "cafe"), ("time.sleep", None), ("request", None)]:
            mocked = patch("distribute." + target, return_value=value)
            self.addCleanup(mocked.stop)
            self.call = mocked.start()

    def publish(self, *results):
        self.call.side_effect = results
        d.distribute(APK, APP, 101)

    def test_success(self):
        self.publish(TREE, {}, {"name": OP}, DONE, TREE, {})
        self.call.assert_any_call(d.FIREBASE, "/upload/v1/" + ROOT + "/releases:upload", "POST", APK)
        self.call.assert_called_with(d.FIREBASE, "/v1/" + RELEASE + ":distribute", "POST", {"groupAliases": ["staging"]})

    def test_stale_before_upload(self):
        with self.assertRaises(RuntimeError):
            self.publish({"tree": []})
        self.assertEqual(self.call.call_count, 1)

    def test_stale_before_notification(self):
        with self.assertRaises(RuntimeError):
            self.publish(TREE, {}, DONE, {"tree": []})
        self.assertEqual(self.call.call_count, 4)

    def test_reject_old_or_duplicate_build_even_on_later_pages(self):
        for code in ("101", "102"):
            with self.assertRaises(RuntimeError):
                self.publish(TREE, {"nextPageToken": "next"}, {"releases": [{"buildVersion": code}]})

    def test_fail_closed(self):
        for invalid in ({"name": "https://example.invalid"}, {"done": True, "error": {}},
                        {"done": True, "response": {"release": {"name": RELEASE, "buildVersion": "1"}}},
                        {"done": True, "response": {"release": {"name": "other", "buildVersion": "101"}}}):
            with self.assertRaises(RuntimeError):
                self.publish(TREE, {}, invalid)

    def test_invalid_id(self):
        with self.assertRaises(ValueError):
            d.distribute(APK, "invalid", 101)
        self.call.assert_not_called()


if __name__ == "__main__":
    main()
