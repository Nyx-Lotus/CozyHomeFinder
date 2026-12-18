"""Keeps the plugin's Dalamud feed entry (repo.json on the latest full release) in step with the releases.

The feed reads repo.json from the latest full (non-pre-release) release. This script rewrites that file as the stable
entry plus testing fields that point at the newest pre-release above it, so people who opted in to testing versions
get the pre-release and everyone else stays on stable. With no newer pre-release, the testing fields are dropped.

Runs in the Release workflow after every build and promotion. Needs the gh CLI with GH_TOKEN and GITHUB_REPOSITORY.
--dry-run prints the entry without uploading it.
"""

import json
import os
import re
import subprocess
import sys
import tempfile
import time

TESTING_KEYS = ("TestingAssemblyVersion", "TestingDalamudApiLevel", "DownloadLinkTesting", "TestingChangelog",
                "IsTestingExclusive")


def version(tag):
    return tuple(int(part) for part in re.findall(r"\d+", tag))


def build_entry(stable, testing):
    """The feed entry: the stable release's own entry, plus testing fields from a newer pre-release's entry."""
    entry = {key: value for key, value in stable.items() if key not in TESTING_KEYS}
    if testing:
        entry["TestingAssemblyVersion"] = testing["AssemblyVersion"]
        entry["TestingDalamudApiLevel"] = testing["DalamudApiLevel"]
        entry["DownloadLinkTesting"] = testing["DownloadLinkInstall"]
        entry["TestingChangelog"] = testing.get("Changelog", "")
    else:
        entry["DownloadLinkTesting"] = entry["DownloadLinkInstall"]
    return entry


def gh(*args):
    return subprocess.check_output(["gh", *args], text=True)


def release_entry(repo, release):
    for asset in release["assets"]:
        if asset["name"] == "repo.json":
            raw = gh("api", f"repos/{repo}/releases/assets/{asset['id']}", "-H", "Accept: application/octet-stream")
            return json.loads(raw)[0]
    return None


def main():
    repo = os.environ["GITHUB_REPOSITORY"]
    dry_run = "--dry-run" in sys.argv

    stable = json.loads(gh("api", f"repos/{repo}/releases/latest"))
    releases = json.loads(gh("api", f"repos/{repo}/releases?per_page=100"))
    newer = [r for r in releases
             if r["prerelease"] and not r["draft"] and version(r["tag_name"]) > version(stable["tag_name"])]
    newest = max(newer, key=lambda r: version(r["tag_name"]), default=None)

    current = release_entry(repo, stable)
    if current is None:
        sys.exit(f"{stable['tag_name']} has no repo.json")
    testing = release_entry(repo, newest) if newest else None
    entry = build_entry(current, testing)

    label = f"stable {stable['tag_name']}" + (f", testing {newest['tag_name']}" if newest else ", no testing build")
    same = {k: v for k, v in entry.items() if k != "LastUpdate"} == {k: v for k, v in current.items() if k != "LastUpdate"}
    if same:
        print(f"Feed entry already up to date ({label}).")
        return

    entry["LastUpdate"] = int(time.time())
    if dry_run:
        print(f"Would upload ({label}):")
        print(json.dumps([entry], indent=2))
        return

    with tempfile.TemporaryDirectory() as folder:
        path = os.path.join(folder, "repo.json")
        with open(path, "w") as f:
            json.dump([entry], f, indent=2)
        gh("release", "upload", stable["tag_name"], path, "--clobber", "--repo", repo)
    print(f"Feed entry updated ({label}).")


if __name__ == "__main__":
    main()
