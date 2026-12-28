import unittest

from check_release import compare, render, version

BASE = {"repository": "Flowseal/zapret-discord-youtube", "last_verified_packaged_version": "2.0.0"}


def release(tag, **extra):
    return {"tag_name": tag, "draft": False, "prerelease": False, **extra}


class TestReleaseMetadata(unittest.TestCase):
    def test_equal_or_v_prefix(self):
        for tag in ("2.0.0", "v2.0.0"):
            self.assertEqual(compare(BASE, release(tag))["state"], "unchanged")

    def test_numeric_comparison(self):
        self.assertEqual(compare(BASE, release("2.0.10"))["state"], "review-needed")
        self.assertEqual(compare(BASE, release("1.99.99"))["state"], "older-upstream")

    def test_reject_beta_and_draft(self):
        for item in (release("2.1.0", prerelease=True), release("2.1.0", draft=True)):
            with self.assertRaises(ValueError):
                compare(BASE, item)

    def test_reject_unsafe_tags(self):
        for tag in ("2.1.0-rc1", "2.1.0\n", "$(id)", "2.1.0/evil", "../../../file", None, "01.0.0"):
            with self.assertRaises(ValueError):
                version(tag)

    def test_only_trusted_text_in_report(self):
        item = release("2.1.0", body="\n# untrusted markup", html_url="https://invalid.example", assets=[{"browser_download_url": "https://invalid.example"}])
        report = render(compare(BASE, item))
        self.assertIn("https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.1.0", report)
        self.assertNotIn("invalid.example", report)
        self.assertNotIn("untrusted markup", report)

    def test_reject_unknown_repository(self):
        with self.assertRaises(ValueError):
            compare({"repository": "other/repo", "last_verified_packaged_version": "2.0.0"}, release("2.1.0"))

    def test_reject_missing_stability_flags(self):
        with self.assertRaises(ValueError):
            compare(BASE, {"tag_name": "2.1.0"})


if __name__ == "__main__":
    unittest.main()
