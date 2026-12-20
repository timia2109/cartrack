"""Validate release candidates and publish only tags belonging to the tested commit."""

import argparse
import base64
import json
import os
import re
import subprocess
import urllib.parse
import urllib.request
from pathlib import Path

STABLE = re.compile(r"(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)")
COMMIT = re.compile(r"[a-f0-9]{40}")
DIGEST = re.compile(r"sha256:[a-f0-9]{64}")


def version_tuple(text):
    match = STABLE.fullmatch(text)
    return tuple(map(int, match.groups())) if match else None


def target(ref, sha, verified_sha, current_sha):
    if not COMMIT.fullmatch(sha) or sha != verified_sha or sha != current_sha:
        return None
    if ref == "refs/heads/main":
        return "edge"
    if ref.startswith("refs/tags/v"):
        version = ref.removeprefix("refs/tags/v")
        if version_tuple(version) is not None:
            return version
    return None


def aliases(version, existing_tags):
    current = version_tuple(version)
    if current is None:
        raise ValueError("A stable release version is required")
    versions = {parsed for tag in existing_tags if (parsed := version_tuple(tag)) is not None}
    versions.add(current)
    major, minor, _ = current
    result = []
    if current == max(v for v in versions if v[:2] == current[:2]):
        result.append(f"{major}.{minor}")
    if current == max(v for v in versions if v[0] == major):
        result.append(str(major))
    if current == max(versions):
        result.append("latest")
    return result


def command(*args):
    return subprocess.check_output(args, text=True).strip()


def github_ref_commit(repository, ref):
    if ref != "refs/heads/main" and not (
        ref.startswith("refs/tags/v") and version_tuple(ref.removeprefix("refs/tags/v")) is not None
    ):
        return None
    data = json.loads(command("gh", "api", f"repos/{repository}/git/ref/{ref.removeprefix('refs/')}"))
    obj = data["object"]
    # Annotated tags point to a tag object; follow it to the commit.
    for _ in range(8):
        if obj["type"] == "commit":
            return obj["sha"]
        if obj["type"] != "tag" or not COMMIT.fullmatch(obj["sha"]):
            break
        obj = json.loads(command("gh", "api", f"repos/{repository}/git/tags/{obj['sha']}"))["object"]
    return None


def read_candidate(path):
    data = json.loads(Path(path).read_text())
    ref, sha = data.get("ref"), data.get("sha")
    if not isinstance(ref, str) or not isinstance(sha, str) or not COMMIT.fullmatch(sha):
        raise ValueError("Invalid CI candidate")
    return ref, sha


def verify_run(run_id):
    if not re.fullmatch(r"[1-9][0-9]*", run_id):
        raise ValueError("Invalid CI run ID")
    repository = os.environ["GITHUB_REPOSITORY"]
    run = json.loads(command("gh", "api", f"repos/{repository}/actions/runs/{run_id}"))
    sha = run.get("head_sha", "")
    if (str(run.get("id")) != run_id or run.get("path") != ".github/workflows/ci.yml"
            or run.get("event") != "push" or run.get("status") != "completed"
            or run.get("conclusion") != "success" or (run.get("head_repository") or {}).get("full_name") != repository
            or not COMMIT.fullmatch(sha)):
        raise ValueError("The run must be a successful push CI run from this repository")
    with open(os.environ["GITHUB_OUTPUT"], "a") as out:
        print(f"run-id={run_id}\nsha={sha}", file=out)


def resolve(path):
    ref, sha = read_candidate(path)
    repository = os.environ["GITHUB_REPOSITORY"]
    checked = os.environ["VERIFIED_SHA"]
    # Only resolve allowed refs against the remote repository, and only for the exact CI commit.
    selected = target(ref, sha, checked, github_ref_commit(repository, ref)) if checked == sha else None
    with open(os.environ["GITHUB_OUTPUT"], "a") as out:
        print(f"publish={'true' if selected else 'false'}", file=out)
        if selected:
            print(f"ref={ref}\nsha={sha}\nversion={selected}", file=out)


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


def registry_tags(repository):
    image = repository.lower()
    credentials = f"{os.environ['GITHUB_ACTOR']}:{os.environ['GH_TOKEN']}".encode()
    authorization = "Basic " + base64.b64encode(credentials).decode("ascii")
    query = urllib.parse.urlencode({"service": "ghcr.io", "scope": f"repository:{image}:pull"})
    request = urllib.request.Request(f"https://ghcr.io/token?{query}", headers={"Authorization": authorization})
    opener = urllib.request.build_opener(NoRedirect())
    with opener.open(request, timeout=30) as response:
        token = json.load(response)["token"]
    base = f"https://ghcr.io/v2/{image}/tags/list"
    url = base + "?n=100"
    tags = set()
    for _ in range(1000):
        request = urllib.request.Request(url, headers={"Authorization": "Bearer " + token})
        with opener.open(request, timeout=30) as response:
            tags.update(json.load(response).get("tags") or [])
            link = response.headers.get("Link")
        if not link:
            return tags
        match = re.fullmatch(r'\s*<([^>]+)>;\s*rel="next"\s*', link)
        if not match:
            raise RuntimeError("Unexpected registry pagination")
        url = urllib.parse.urljoin(base, match.group(1))
        if not url.startswith(base + "?"):
            raise RuntimeError("Unexpected registry pagination target")
    raise RuntimeError("Registry pagination exceeded its limit")


def read_native_images(directory):
    images = [json.loads((Path(directory) / f"{arch}.json").read_text()) for arch in ("amd64", "arm64")]
    digests = tuple(image["digest"] for image in images)
    version = images[0]["version"]
    if len(set(digests)) != 2 or not all(DIGEST.fullmatch(digest) for digest in digests):
        raise ValueError("Two distinct native image digests are required")
    if not version_tuple(version) or images[1]["version"] != version:
        raise ValueError("Native images must have the same valid build version")
    return digests, version


def publish(ref, sha, version, digests, build_version):
    repository = os.environ["GITHUB_REPOSITORY"]
    image = f"ghcr.io/{repository.lower()}"
    if version != "edge" and build_version != version:
        raise ValueError("Native image version does not match the release")
    if target(ref, sha, os.environ["VERIFIED_SHA"], github_ref_commit(repository, ref)) != version:
        print("The approved ref changed after CI; aliases will not be updated.")
        return

    sources = [f"{image}@{digest}" for digest in digests]
    create = ("docker", "buildx", "imagetools", "create",
              "--annotation", f"index:org.opencontainers.image.revision={sha}",
              "--annotation", f"index:org.opencontainers.image.version={build_version}")
    if version == "edge":
        command(*create, "--tag", f"{image}:edge", *sources)
        return

    tags = registry_tags(repository)
    if version in tags:
        # Keep an already-published stable tag immutable, including on retries.
        raw = json.loads(command("docker", "buildx", "imagetools", "inspect", f"{image}:{version}", "--raw"))
        if raw.get("annotations", {}).get("org.opencontainers.image.revision") != sha:
            raise RuntimeError("The stable image tag already exists for a different or unknown revision")
    else:
        command(*create, "--tag", f"{image}:{version}", *sources)
    source = f"{image}:{version}"
    for alias in aliases(version, tags):
        command("docker", "buildx", "imagetools", "create", "--tag", f"{image}:{alias}", source)
    tag = "v" + version
    existing = subprocess.run(["gh", "release", "view", tag, "--repo", repository], capture_output=True)
    if existing.returncode != 0:
        command("gh", "release", "create", tag, "--repo", repository, "--verify-tag", "--generate-notes", "--title", tag)


def main():
    parser = argparse.ArgumentParser()
    sub = parser.add_subparsers(dest="action", required=True)
    verify_parser = sub.add_parser("verify-run")
    verify_parser.add_argument("run_id")
    resolve_parser = sub.add_parser("resolve")
    resolve_parser.add_argument("candidate")
    publish_parser = sub.add_parser("publish")
    for item in ("ref", "sha", "version", "digests"):
        publish_parser.add_argument(item)
    args = parser.parse_args()
    if args.action == "verify-run":
        verify_run(args.run_id)
    elif args.action == "resolve":
        resolve(args.candidate)
    else:
        digests, build_version = read_native_images(args.digests)
        publish(args.ref, args.sha, args.version, digests, build_version)


if __name__ == "__main__":
    main()
