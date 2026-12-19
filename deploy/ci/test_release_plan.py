import unittest
from unittest.mock import patch

from release_plan import aliases, publish, target


class ReleasePlanTests(unittest.TestCase):
    def test_exact_verified_current_ref_only(self):
        sha = "a" * 40
        newer = "b" * 40
        self.assertEqual("edge", target("refs/heads/main", sha, sha, sha))
        self.assertEqual("1.5.3", target("refs/tags/v1.5.3", sha, sha, sha))
        self.assertIsNone(target("refs/heads/main", sha, sha, newer))
        self.assertIsNone(target("refs/tags/v1.5.3", sha, newer, sha))
        self.assertIsNone(target("refs/pull/42/merge", sha, sha, sha))
        self.assertIsNone(target("refs/heads/v1.5.3", sha, sha, sha))
        self.assertIsNone(target("refs/tags/v1.5.3-rc.1", sha, sha, sha))
        self.assertIsNone(target("refs/tags/v01.05.03", sha, sha, sha))
        self.assertIsNone(target("refs/heads/main", "bad", "bad", "bad"))

    def test_maintenance_release_cannot_lower_latest(self):
        self.assertEqual(["1.5", "1"], aliases("1.5.3", ["2.0.0", "1.5.2", "latest", "edge"]))
        self.assertEqual([], aliases("1.5.2", ["2.0.0", "1.5.3", "1.5", "1"]))
        self.assertEqual(["1.5"], aliases("1.5.4", ["1.6.0", "2.0.0"]))
        self.assertEqual(["2.1", "2", "latest"], aliases("2.1.0", ["2.0.7", "1.9.9"]))
        self.assertEqual(["10.2", "10", "latest"], aliases("10.2.0", ["9.9.9", "10.1.20"]))

    @patch.dict("os.environ", {"GITHUB_REPOSITORY": "example/cartrack", "VERIFIED_SHA": "a" * 40})
    @patch("release_plan.command")
    @patch("release_plan.github_ref_commit", return_value="b" * 40)
    def test_stale_edge_does_not_change_any_tag(self, ref_commit, command):
        publish("refs/heads/main", "a" * 40, "edge", "sha256:" + "c" * 64)
        command.assert_not_called()
        ref_commit.assert_called_once_with("example/cartrack", "refs/heads/main")

    @patch.dict("os.environ", {"GITHUB_REPOSITORY": "example/cartrack", "VERIFIED_SHA": "a" * 40})
    @patch("release_plan.subprocess.run")
    @patch("release_plan.command")
    @patch("release_plan.registry_tags", return_value={"2.0.0", "latest", "1.5.2"})
    @patch("release_plan.github_ref_commit", return_value="a" * 40)
    def test_maintenance_release_publishes_only_eligible_tags(self, ref_commit, tags, command, run):
        run.return_value.returncode = 1
        publish("refs/tags/v1.5.3", "a" * 40, "1.5.3", "sha256:" + "c" * 64)
        calls = [call.args for call in command.call_args_list]
        published = [call[call.index("--tag") + 1] for call in calls if "--tag" in call]
        self.assertEqual(["ghcr.io/example/cartrack:1.5.3", "ghcr.io/example/cartrack:1.5", "ghcr.io/example/cartrack:1"], published)
        self.assertIn(("gh", "release", "create", "v1.5.3", "--repo", "example/cartrack", "--verify-tag", "--generate-notes", "--title", "v1.5.3"), calls)

    @patch.dict("os.environ", {"GITHUB_REPOSITORY": "example/cartrack", "VERIFIED_SHA": "a" * 40})
    @patch("release_plan.command", return_value='{"annotations":{"org.opencontainers.image.revision":"' + "b" * 40 + '"}}')
    @patch("release_plan.registry_tags", return_value={"1.5.3"})
    @patch("release_plan.github_ref_commit", return_value="a" * 40)
    def test_stable_tag_is_immutable(self, ref_commit, tags, command):
        with self.assertRaises(RuntimeError):
            publish("refs/tags/v1.5.3", "a" * 40, "1.5.3", "sha256:" + "c" * 64)
        command.assert_called_once_with("docker", "buildx", "imagetools", "inspect", "ghcr.io/example/cartrack:1.5.3", "--raw")

    def test_retry_and_non_release_aliases(self):
        self.assertEqual(["1.0", "1", "latest"], aliases("1.0.0", ["1.0.0", "edge", "latest", "v2.0.0-rc.1"]))
        self.assertEqual(["0.1", "0", "latest"], aliases("0.1.0", []))


if __name__ == "__main__":
    unittest.main()
