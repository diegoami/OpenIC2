"""Offline structural checks for the public evidence index."""

import json
import re
from pathlib import Path

INDEX = Path(__file__).with_name("sources.json")
KINDS = {"research", "instrumented", "candidate", "historical"}


def validate(rows):
    if not isinstance(rows, list) or not rows:
        raise ValueError("expected a nonempty list")
    seen = set()
    for i, row in enumerate(rows, 1):
        if not isinstance(row, dict) or not all(
            isinstance(row.get(key), str) and row[key].strip()
            for key in ("id", "kind", "repo", "ref", "path")
        ):
            raise ValueError(f"row {i}: missing or empty metadata")
        key = row["id"]
        if not re.fullmatch(r"[a-z][a-z0-9-]*", key) or key in seen:
            raise ValueError(f"row {i}: invalid or duplicate ID")
        seen.add(key)
        if row["kind"] not in KINDS:
            raise ValueError(f"{key}: unknown evidence kind")
        if not re.fullmatch(r"[a-zA-Z0-9-]+/[a-zA-Z0-9_.-]+", row["repo"]):
            raise ValueError(f"{key}: invalid repository")
        if not re.fullmatch(r"[0-9a-f]{40}", row["ref"]):
            raise ValueError(f"{key}: expected a full commit SHA")
        parts = row["path"].split("/")
        if any(p in {"", ".", ".."} or not re.fullmatch(r"[A-Za-z0-9_.-]+", p)
               for p in parts) or not parts[-1].endswith(".md"):
            raise ValueError(f"{key}: expected a relative Markdown path")
    return len(seen)


if __name__ == "__main__":
    try:
        count = validate(json.loads(INDEX.read_text(encoding="utf-8")))
    except (OSError, ValueError) as error:
        raise SystemExit(str(error)) from error
    print(f"{count} source records passed offline metadata checks")
