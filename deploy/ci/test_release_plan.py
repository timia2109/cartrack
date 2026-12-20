import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from release_plan import aliases, publish, read_native_images, target, verify_run

NATIVE_DIGESTS = ("sha256:" + "c" * 64, "sha256:" + "d" * 64)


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
        publish("refs/heads/main", "a" * 40, "edge", NATIVE_DIGESTS, "0.1.0")
        command.assert_not_called()
        ref_commit.assert_called_once_with("example/cartrack", "refs/heads/main")

    @patch.dict("os.environ", {"GITHUB_REPOSITORY": "example/cartrack", "VERIFIED_SHA": "a" * 40})
    @patch("release_plan.subprocess.run")
    @patch("release_plan.command")
    @patch("release_plan.registry_tags", return_value={"2.0.0", "latest", "1.5.2"})
    @patch("release_plan.github_ref_commit", return_value="a" * 40)
    def test_maintenance_release_publishes_only_eligible_tags(self, ref_commit, tags, command, run):
        run.return_value.returncode = 1
        publish("refs/tags/v1.5.3", "a" * 40, "1.5.3", NATIVE_DIGESTS, "1.5.3")
        calls = [call.args for call in command.call_args_list]
        published = [call[call.index("--tag") + 1] for call in calls if "--tag" in call]
        self.assertEqual(["ghcr.io/example/cartrack:1.5.3", "ghcr.io/example/cartrack:1.5", "ghcr.io/example/cartrack:1"], published)
        self.assertEqual(tuple(f"ghcr.io/example/cartrack@{digest}" for digest in NATIVE_DIGESTS), calls[0][-2:])
        self.assertIn("index:org.opencontainers.image.revision=" + "a" * 40, calls[0])
        self.assertIn("index:org.opencontainers.image.version=1.5.3", calls[0])
        self.assertEqual("ghcr.io/example/cartrack:1.5.3", calls[1][-1])
        self.assertIn(("gh", "release", "create", "v1.5.3", "--repo", "example/cartrack", "--verify-tag", "--generate-notes", "--title", "v1.5.3"), calls)

    @patch.dict("os.environ", {"GITHUB_REPOSITORY": "example/cartrack", "VERIFIED_SHA": "a" * 40})
    @patch("release_plan.command", return_value='{"annotations":{"org.opencontainers.image.revision":"' + "b" * 40 + '"}}')
    @patch("release_plan.registry_tags", return_value={"1.5.3"})
    @patch("release_plan.github_ref_commit", return_value="a" * 40)
    def test_stable_tag_is_immutable(self, ref_commit, tags, command):
        with self.assertRaises(RuntimeError):
            publish("refs/tags/v1.5.3", "a" * 40, "1.5.3", NATIVE_DIGESTS, "1.5.3")
        command.assert_called_once_with("docker", "buildx", "imagetools", "inspect", "ghcr.io/example/cartrack:1.5.3", "--raw")

    def test_retry_and_non_release_aliases(self):
        self.assertEqual(["1.0", "1", "latest"], aliases("1.0.0", ["1.0.0", "edge", "latest", "v2.0.0-rc.1"]))
        self.assertEqual(["0.1", "0", "latest"], aliases("0.1.0", []))

    def test_native_image_digests_must_be_complete_and_match_versions(self):
        with tempfile.TemporaryDirectory() as directory:
            amd64 = Path(directory) / "amd64.json"
            arm64 = Path(directory) / "arm64.json"
            amd64.write_text(json.dumps({"digest": NATIVE_DIGESTS[0], "version": "1.0.0"}))
            with self.assertRaises(FileNotFoundError):
                read_native_images(directory)
            arm64.write_text(json.dumps({"digest": NATIVE_DIGESTS[0], "version": "1.0.0"}))
            with self.assertRaises(ValueError):
                read_native_images(directory)
            arm64.write_text(json.dumps({"digest": NATIVE_DIGESTS[1], "version": "1.0.1"}))
            with self.assertRaises(ValueError):
                read_native_images(directory)
            arm64.write_text(json.dumps({"digest": NATIVE_DIGESTS[1], "version": "1.0.0"}))
            self.assertEqual((NATIVE_DIGESTS, "1.0.0"), read_native_images(directory))

    @patch("release_plan.command")
    def test_manual_retry_requires_a_successful_push_of_the_repository_ci(self, command):
        run = {"id": 42, "path": ".github/workflows/ci.yml", "event": "push", "status": "completed",
               "conclusion": "success", "head_repository": {"full_name": "example/cartrack"}, "head_sha": "a" * 40}
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / "output"
            with patch.dict("os.environ", {"GITHUB_REPOSITORY": "example/cartrack", "GITHUB_OUTPUT": str(output)}):
                with self.assertRaises(ValueError):
                    verify_run("42/jobs")
                command.assert_not_called()
                for changes in ({"event": "pull_request"}, {"path": ".github/workflows/release.yml"},
                                {"conclusion": "failure"}, {"head_repository": {"full_name": "fork/cartrack"}}):
                    command.return_value = json.dumps(run | changes)
                    with self.assertRaises(ValueError):
                        verify_run("42")
                self.assertFalse(output.exists())
                command.return_value = json.dumps(run)
                verify_run("42")
                self.assertEqual(f"run-id=42\nsha={'a' * 40}\n", output.read_text())


if __name__ == "__main__":
    unittest.main()
