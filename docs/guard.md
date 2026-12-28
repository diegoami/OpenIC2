# Guard: armies that look after themselves first, a trial

**Result: not in the program.** Guard loses 13 to 21% fewer armies, but none of five versions wins more games than today's strategist.

The code of the trials is not in `main`. It is in [commit 2fec1d0](https://github.com/diegoami/OpenIC2/tree/2fec1d0/src/OpenIC2.Strategist), with everything switched off.

## The idea

On the other project's engine "guard" won 46 games to 41 and then 47 to 35, in two trials of 480 games ([the lab's issue 4](https://github.com/diegoami/open_imperial_conquest_lab/blob/15d34c2/results/issue-4/README.md) and
[issue 6](https://github.com/diegoami/open_imperial_conquest_lab/blob/15d34c2/results/issue-6/README.md)), with about 19% fewer armies destroyed. [`Guard.cs`](https://github.com/diegoami/OpenIC2/tree/2fec1d0/src/OpenIC2.Strategist/Guard.cs) is a version of its own for OpenIC2, by letters:

- **r**: an army that goes round for mercenaries and is in danger leaves its errand. It joins another army, goes to a safe square, fights if it is cornered and has a chance, or runs.
- **f**: the same for armies on their way to a ferry.
- **s**: no siege from a square where an enemy could catch the army afterwards. A siege costs it 1 to 15% of its men and all its moves.
- **k**: with a safe square in reach, it steps aside and keeps its errand.

## Development games

Eleven nations, random numbers 1001 to 1020, all fixes on, 220 games each ([every game](guard.tsv)). Near: 300 towns or more at the time limit. Differences ± one standard error.

| | Won | Near | Lost | by debt / unpopularity / conquest | Towns at the end | Armies destroyed in 100 turns |
|---|---|---|---|---|---|---|
| Today | 34 | 18 | 69 | 43 / 12 / 14 | 179 | 1.63 |
| r | 31 | 17 | 63 | 36 / 16 / 11 | −1.0 ± 4.3 | 1.41 |
| rf | 30 | 16 | 67 | 37 / 19 / 11 | −1.0 ± 4.3 | 1.33 |
| rfs | 29 | 26 | 71 | 44 / 18 / 9 | +4.8 ± 5.3 | 1.29 |
| rfk | 23 | 21 | 78 | 41 / 26 / 11 | −2.4 ± 4.4 | 1.39 |
| rfsk | 31 | 13 | 71 | 39 / 23 / 9 | −1.8 ± 5.1 | 1.28 |

- With r, 19% fewer hired armies were completed (644 to 797), because most in danger joined another army at once. k was meant to cure that. It did (802), but the games were not better. So this was not the reason.
- Fewer conquests of the nation and more falls to unpopularity, in all five.
- Why guard helps there and not here is not known. Since version 0.1.5 armies in danger join others or fight anyway ([rescue](rescue.md)), and an army that goes round for mercenaries only ever chose safe squares to
  stop on. So less may be left to gain.
