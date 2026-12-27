"""Check the staging Nginx allowlist without opening a network socket."""
from pathlib import Path
import re
import unittest


SITE = Path(__file__).with_name("tester-https.conf.template").read_text(encoding="utf8")
RULES = [s.strip().split()[0].strip('"') for s in SITE.splitlines() if s.endswith(" 1;")]
MATCH = "/api/alpha/matches/4231eb48-8d55-43d6-ad22-4da24bc34236"


def allows(method, path):
    key = method + ":" + path
    return any(re.fullmatch(rule[1:], key) if rule.startswith("~") else rule.lower() == key.lower()
               for rule in RULES)


class GameRoutes(unittest.TestCase):
    def test_gate(self):
        self.assertIn('map "$request_method:$uri" $md_tester_route', SITE)
        self.assertIn("default 0;", SITE)
        self.assertIn("if ($md_tester_route = 0) { return 404; }", SITE)
        self.assertIn("auth_request /_md_tester_gate;", SITE)
        self.assertRegex(SITE, r"location = /_md_tester_gate \{\s+internal;")

    def test_gameplay(self):
        for path in ("shop/catalog", "aliens/1/upgrade-status", "clans/me", "planet-progressions",
                     "mythic-breeding/slots", "quests", "daily-contents", "battle/settlements/me",
                     "alpha/matches/active", "economy/balance", "lobby/info/guest_1"):
            self.assertTrue(allows("GET", "/api/" + path), path)
        for path in ("shop/purchases", "aliens/40/upgrade", "clans/commands", "quests/claims",
                     "mythic-breeding/slots/1/start", "alpha/matches", "tutorial/commands"):
            self.assertTrue(allows("POST", "/api/" + path), path)
        self.assertTrue(allows("GET", MATCH + "/snapshots"))
        for action in ("heartbeat", "abandon", "cancel", "leave", "ready", "settlement"):
            self.assertTrue(allows("POST", MATCH + "/" + action), action)

    def test_closed(self):
        for path in ("/internal/ready", "/api/game/cheat/gold", "/api/dev/daily-contents/results",
                     "/api/daily-contents/entries", "/api/daily-contents/sweeps", "/api/battle/settlements",
                     "/api/shop/development/ad-challenges/1/complete", "/api/aliens/x/upgrade",
                     "/api/alpha/matches/invalid/ready", MATCH + "/settlement/extra"):
            for method in ("GET", "POST", "PUT", "DELETE"):
                self.assertFalse(allows(method, path), (method, path))
        self.assertFalse(allows("POST", "/api/shop/catalog"))
        self.assertFalse(allows("GET", MATCH + "/settlement"))


if __name__ == "__main__":
    unittest.main()
