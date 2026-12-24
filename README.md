# Imperial Conquest 2 reference research

Independent verification of reported behaviour using reproducible observations. The eventual executable here is an offline **evidence checker**. It compares records and reports where they diverge. It does not simulate the game.

Start with [the plan](docs/plan.md) and [session instructions](CLAUDE.md). The source index points to three earlier projects. No sibling checkout, game installation, network access or third-party packages are needed for checks.

## Quick start

From the repository root with Python 3.10 or later, run

```sh
python3 check_sources.py
python3 -m unittest discover -s tests -v
```

These checks validate local metadata and synthetic cases only. A passing run establishes no behaviour of the original. Source paths were checked at the pinned revisions during bootstrap.

## Evidence boundary

Keep originals, saves and captures outside this repository. Only publish reviewed, non-sensitive metadata and synthetic examples. Distinguish original runs, instrumented runs, historical claims and candidate results throughout. Never resolve a disagreement by silently changing expected results.
