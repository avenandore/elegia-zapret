"""Read-only stable-release metadata comparison. Never retrieves release assets."""
import json
import os
from pathlib import Path
import re
import sys
import urllib.request

REPOSITORY = "Flowseal/zapret-discord-youtube"
API = f"https://api.github.com/repos/{REPOSITORY}/releases/latest"
BASELINE = Path(__file__).with_name("flowseal-baseline.json")
TAG = re.compile(r"v?(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})")


def version(tag):
    if not isinstance(tag, str) or not (match := TAG.fullmatch(tag)):
        raise ValueError("Unsupported stable version format")
    return tuple(map(int, match.groups()))


def compare(baseline, release):
    if not isinstance(baseline, dict) or baseline.get("repository") != REPOSITORY:
        raise ValueError("Unexpected baseline repository")
    if not isinstance(release, dict) or release.get("draft") is not False or release.get("prerelease") is not False:
        raise ValueError("Expected stable published release metadata")
    current = baseline.get("last_verified_packaged_version")
    tag = release.get("tag_name")
    a, b = version(current), version(tag)
    state = "review-needed" if b > a else "unchanged" if b == a else "older-upstream"
    return {
        "state": state,
        "baseline": current,
        "latest": tag,
        "notes_url": f"https://github.com/{REPOSITORY}/releases/tag/{tag}",
        "immutable": release.get("immutable") is True,
    }


def fetch_latest():
    request = urllib.request.Request(API, headers={
        "Accept": "application/vnd.github+json",
        "User-Agent": "Elegia-release-metadata-check",
        "X-GitHub-Api-Version": "2022-11-28",
    })
    with urllib.request.urlopen(request, timeout=20) as response:
        if response.geturl() != API:
            raise ValueError("Unexpected API redirect")
        raw = response.read(2_000_001)
    if len(raw) > 2_000_000:
        raise ValueError("Release metadata too large")
    return json.loads(raw)


def render(result):
    labels = {
        "review-needed": "Новая стабильная версия: требуется ручная проверка.",
        "unchanged": "Новых стабильных версий нет.",
        "older-upstream": "Upstream старше проверенной сборки: изменение не требуется.",
    }
    return (
        "## Отчёт о стабильной версии Flowseal\n\n"
        + labels[result["state"]]
        + f"\n\n- Проверенная версия комплекта: `{result['baseline']}`"
        + f"\n- Последняя стабильная: [{result['latest']}]({result['notes_url']})"
        + "\n- Бинарные файлы не скачивались; сборка и выпуск не менялись."
        + "\n- Перед изменением комплекта отдельно проверяются лицензии, происхождение и совместимость.\n"
    )


def main():
    report = render(compare(json.loads(BASELINE.read_text(encoding="utf-8")), fetch_latest()))
    print(report)
    if os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as summary:
            summary.write(report)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, TypeError) as exc:
        print(f"Metadata check failed: {type(exc).__name__}", file=sys.stderr)
        sys.exit(1)
