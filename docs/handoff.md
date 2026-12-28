# Handoff, 2026-12-28

For a session that goes on with OpenIC2 somewhere else. Read [CLAUDE.md](../CLAUDE.md) first: its rules hold. This file says where things stand and what it does not say. When something here is
done, change it or delete the file.

## Where things stand

- **Released:** 0.1.6, tag `v0.1.6` on `main` (03d8e97). The strategist has [the council](council.md), a decision layer for fleets, taxes and home defence.
- **Branch `claude/council-pay-1798492585`** (this file is on it), no PR yet. It has three things that `main` lacks:
  1. **Pay by decision**, `PayAhead` in `Council.cs`, still off (`CouncilPays`, in the trial `--council-pays`). It passed its deciding test, see below.
  2. **A thirteenth fix, `Fixes.Cargo`**: an army lost at sea is struck from the fleet that carried it ([M7](m7.md)). Without it a watched game can break off, also in 0.1.6. It is rare. With all fixes off, m2, m3
     and 200 games of m5 still agree with the original.
  3. `harness/watch_search.py`, the search for the list of games to watch.
- **[PR 31](https://github.com/diegoami/OpenIC2/pull/31)**: reports only (taxes, army mixes, early defence, guard, faster finishes). Ready, waits for the owner's word. The reports link to the branch
  `claude/loyal-towns-1798407116`, which holds the trial code: do not delete it.
- **The lab**, [open_imperial_conquest_lab](https://github.com/diegoami/open_imperial_conquest_lab), branch `claude/lucid-johnson-p90zde`: the plans and results of *finance*, *council* and *pay* are pushed there, but not merged
  into its `main`. Links in our reports point to commits of that branch. It needs a PR, with the owner's word.
- Nothing is running.

## The last result: pay by decision

1,980 games, seeds 4001 to 4060 ([plan](https://github.com/diegoami/open_imperial_conquest_lab/blob/a5282ef/experiments/openic2/pay.json),
[every game](https://github.com/diegoami/open_imperial_conquest_lab/tree/dbf8223/results/openic2/pay)):

| Mercenaries are paid ahead | Won | Near | Lost | Mean towns | Armies destroyed in 100 turns |
|---|---|---|---|---|---|
| with three nations, always (0.1.6) | 100 | 67 | 184 | 190.7 | 1.62 |
| with every nation, by decision | 107 | 87 | 183 | 192.7 | 1.73 |
| with every nation, always | 105 | 88 | 184 | 193.2 | 1.72 |

No regression, so by the plan it goes in. It is not shown to be stronger, and not better than always paying; 7% more armies are destroyed. Say so in the notes.

## Next: version 0.1.7

1. Turn `CouncilPays` on for good. The rule by nation (`Paying`, `FillPurses`, `Style.Paying`) is then without effect. Take it out: the list of games and `Usual` in `WatchedGames.cs` keep only *Standard* and *Careful*, and
   `harness/watch_search.py` needs only those two ways, 960 games. Check with a few games that the traces are the same as with `--council-pays` in the tested build (8b3feb3).
2. Add the result to `docs/council.md`.
3. Search again, build `OpenIC2.AppCheck`, and play **all 32 listed games in the window** before saying that they pass. A PR was once opened too early with that claim.
4. Version, release notes (`docs/releases/`, take the last one as a pattern), all checks, `./package.sh`, then a PR. Merge only on the owner's word. The owner pushes the tag; then check the release: tag, checksums,
   no original files, version, that it starts.

Then one decision at a time, each with its own trial: how armies that go round for mercenaries are protected, more risk when time runs out, joining for armies with a bad mix.

## Open with the owner

- Has the owner tried 0.1.5 or 0.1.6 on Windows? The icon and the battle sounds from the first moment of a battle are untested there.
- PR 31, and a PR for the lab's branch.
- [Issue 29](https://github.com/diegoami/OpenIC2/issues/29): field and siege armies in pairs, put off by the owner.

## What the owner wants

- Behaviour depends on circumstances, never on or off for good. The AI decides; it is no setting for the player.
- More human judgement is accepted **if there is no regression** in wins, lost nations and towns. It need not win more. Say plainly when something is not proven.
- Do not keep behaviour that is worse. Fixes are all on in the program; the menu shows only with `--debug`.
- No cheating: the strategist sees and does only what a player can.
- Plain words and short tables, one question at a time. When asked for a prompt for the other project, give a text to paste.
- The remake, `imperial_conquest_2`, has its own session. Read its code if needed, change nothing there. Results of the two engines are kept apart.

## How trials are done

- Development games first, then new random numbers, then a deciding test with a plan committed in the lab **before the first game**: `experiments/openic2/*.json`, run by `openic2_trial.py` (plan, build, run, report), and an issue with
  the label `experiment:running`, later `experiment:reported`. Games with the original's data run privately, never on public CI.
- Used random numbers: 101 to 130 (search), 1001 to 1050 (development), 2001 to 2060, 3001 to 3060 and 4001 to 4060 (deciding tests). Take new ones.
- **Do not trust the first round.** Early defence, a fleet in advance and pay all looked better on 110 to 330 games than afterwards. Two versions of one game end about 75 towns apart by chance.
- About 17 games a minute with four processors. A deciding test of 1,320 games takes over an hour.
- A crash is a finding. Two real faults came out of trials: the enemy's attack before the first turn (Ptolemaic) and the fleet's cargo.

## What was tried and is not in the program

| | Where |
|---|---|
| Credit kept for lost towns | [finance](finance.md) |
| Lower taxes by fixed rules, other army mixes, light infantry, regrouping by mix, early defence | PR 31, `army-mix.md` |
| Guard, five versions | PR 31, `guard.md` |
| More hiring armies, leaving a coast earlier, fleets always built in advance | PR 31, `speed.md` |
| Specialised armies, caution | [version 5](strategist-v5.md) |

What was learned: debt and unpopularity are mostly how a losing war ends. Light infantry wastes the recruiting limit, heavy infantry too early wastes money. Unpaid mercenaries were the largest single loss: on the
remake, which lacked early pay, it raised wins from 30 to 63 ([issue 15](https://github.com/diegoami/open_imperial_conquest_lab/issues/15)).

## Setting up

- .NET 10 SDK, Python 3.10 or later; `AVALONIA_TELEMETRY_OPTOUT=1` and `DOTNET_CLI_TELEMETRY_OPTOUT=1` in every shell.
- **Original files** (needed for trials, the window check and the comparisons): the folder with `Imperial Conquest 2.exe` and `.dat`. The owner has them in the private repository `diegoami/imp_conquest_original`, and on Google
  Drive, which is read-only: `rclone copyto`, never `sync`. Put them outside every Git checkout. The saves for the harness are in the private `diegoami/ic2-test-fixtures`. Nothing of this, nor anything made
  from it, enters a repository.
- In the cloud a push of tags is refused, and a background command ends after two hours; `openic2_trial.py run` and `watch_search.py` go on where they stopped.
- Without a screen: `OpenIC2.AppCheck ORIGINAL --watch --first N --games 1` plays the listed game N in the real window code.
