# Working agreement

This repository holds **OpenIC2**: an open port of *Imperial Conquest 2* (1996) that behaves as the original does and reads
the player's own copy of the game. The owner changed its scope from evidence checks only on 2026-12-24. Read
[README.md](README.md), [the plan](docs/openic2-plan.md) and the milestone reports ([M1](docs/m1.md), [M2](docs/m2.md), [M3](docs/m3.md), [M4](docs/m4.md), [M5](docs/m5.md), [M6](docs/m6.md), [M7](docs/m7.md)).

## Porting

- Port function by function, literally first: integer widths, signedness, rounding, order of work and random draws. Tidy up
  only once the function matches. Cite the original address in the port.
- Work from the instructions, not only the decompiler's text, wherever sign, width or rounding matters.
- Use `harness/m2.py --coverage` or the like to see which of the original's instructions the cases reach, and explain the rest.
- A function is `matched` in [the ledger](docs/ledger.csv) only when a check in `harness/` compares it with the original's own
  code. Add a deliberate mistake to `harness/mutants.py` for each new rule, and see it caught. If catching it
  takes luck, set the situation up on purpose.
- Keep the original's bugs. A deviation needs a stated reason in the code and in the milestone report.
- Corrections are options in `Fixes`, off by default in the engine. With all of them off every comparison with the original must still hold.
- The program turns them all on (the owner's decision, 2026-12-27) and shows the menu *Fixes* only with `--debug`.
- "Matched" means on the inputs tried. Say which. Never claim equality in general.

## Windows

- Window layouts, texts and pictures come from the player's files at run time. Never copy them into the repository, not even as a screenshot.
- Every order starts through `Look.Later`, after the click that caused it. The rules run on the window's thread and wait in nested loops.
- Set `AVALONIA_TELEMETRY_OPTOUT=1` in every shell that builds.

## Private material

- Never commit original files, saves, memory images, decompiler or disassembler output, credentials or machine paths, and never
  print private file names or per-save hashes. Inspect staged files before each commit.
- Google Drive and the owner's other repositories are read-only sources from here, unless the owner says otherwise.
- CI and unit tests use invented data only. Checks against the original run where the private inputs are available.

## Evidence work

R0 to R3 of [the evidence plan](docs/plan.md) stay as the evidence layer. Distinguish original runs, instrumented runs,
emulated functions and historical claims. Never change an expected result to settle a disagreement.

## Process

- Run the README's checks before and after a change, and report commands and results.
- Work on a branch and open a PR against `main`. Do not merge, tag or publish releases without the owner's word.
