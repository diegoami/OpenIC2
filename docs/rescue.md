# Saving armies in danger: a trial

**Result: an army in danger now joins the largest one in reach, and one that is cornered fights if it has a real chance.** It saves about one army in twenty, no more, see [below](#result).

The owner's wish of 2026-12-27: no army of the strategist waits to be caught. It joins another, leaves, or fights on purpose.

## How armies were caught

21 games of eleven nations, all fixes on, 148 armies destroyed. State at the end of the strategist's own turn:

| | Armies | Men |
|---|---|---|
| In danger, no safe square in reach (35 were groups out to hire mercenaries) | 58 | 1,280,000 |
| In danger, moves used up (15 after a siege, 11 with every target blocked) | 50 | 1,430,000 |
| Not recognised as in danger | 35 | 1,340,000 |
| In danger, could have left | 5 | 170,000 |

"In danger" is the strategist's own judgement: an enemy army within 11 squares that would probably destroy it.

## What was tried

`src/OpenIC2.Strategist/Rescue.cs`, by letters that could be switched on one by one (commit 66f0706): **m** walks to the largest army in reach with room and joins it at once; **c** attacks, when no square in reach is safe,
the enemy with the best chance if that is at least 40%; **s** starts no siege on a square in danger; **p** counts the two worst enemies one after the other; **r** lets groups that hire
mercenaries use m.

Development, random numbers 701 to 704, 44 games each:

| | Won | Nation lost | Mean cities | Difference | Armies destroyed in 100 turns |
|---|---|---|---|---|---|
| As in 0.1.4 | 7 | 11 | 194 | | 1.66 |
| m | 7 | 7 | 203 | +8.5 ± 10.9 | 1.38 |
| c | 7 | 8 | 197 | +2.2 ± 11.7 | 1.79 |
| s | 7 | 11 | 194 | none, the same games | 1.66 |
| p | 5 | 11 | 190 | −4.2 ± 7.3 | 1.72 |
| m, c | 6 | 7 | 209 | +14.3 ± 9.6 | 1.50 |
| m, c, s, p | 4 | 9 | 199 | +4.7 ± 10.1 | 1.48 |
| m, c, s, p, r | 7 | 11 | 187 | −7.0 ± 12.0 | 1.56 |

(± one standard error.) Only **m** and **m, c** go on.

## The test, planned on 2026-12-27 before its first game

- Ptolemaic, Seleucid, Carthage, Rome, Greece, Macedonia, Media, Armenia, Bithynia, Thracia and Numidia, random numbers 801 to 860, all fixes on: 660 games each as in 0.1.4, with m, and with m, c.
  Ptolemaic, Seleucid and Carthage fill their purses in all three.
- The aim is to save armies without playing worse. A variant is taken into the program if, against 0.1.4,
  1. fewer armies are destroyed per turn, with the 99% interval of the difference below nothing (for each random number one value: armies destroyed in 100 turns over the eleven games),
  2. the mean number of cities at the end is not lower, and
  3. it does not win clearly less or lose clearly more nations (two-sided sign test over the games in which only one of the two did, p below 0.05).
- If both qualify, the one with more cities is taken. If none does, the program stays as it is.

## Result

1,980 games on 2026-12-27, all of them in [rescue.tsv](rescue.tsv). An army counts as destroyed in the table whoever destroyed it, or if it dissolved.

| | Won | Nation lost | Mean cities | Difference | Armies destroyed in 100 turns |
|---|---|---|---|---|---|
| As in 0.1.4 | 89 | 204 | 180 | | 1.77 |
| m | 89 | 217 | 182 | +1.4 ± 2.9 | 1.64 |
| m, c | 96 | 202 | 182 | +2.1 ± 2.9 | 1.67 |

| Against 0.1.4 | m | m, c |
|---|---|---|
| Armies destroyed in 100 turns, difference with its 99% interval | −0.13 (−0.22 to −0.04) | −0.09 (−0.18 to −0.01) |
| Won only with it / only without it | 38 / 38 | 42 / 35, p = 0.49 |
| Nation lost only with it / only without it | 80 / 67, p = 0.32 | 70 / 72, p = 0.93 |

- Both meet all three conditions. **m, c** has more cities, by less than chance would explain, and is in the program. The parts s, p and r are gone from the code.
- It is a small gain: 5 to 7% fewer armies destroyed, and about as many victories and cities as before. The 17% of the development games was mostly luck.
- An army joins another 12 to 13 times a game, and fights when cornered about twice.
- What it does not touch is in the first table: armies that have used up their moves, and those that do not see the danger.
- Of the 202 nations lost, 120 fell because the armies were not paid and 62 because the ruler was unpopular; 20 were conquered.

One game with m stopped for good at turn 432: a computer nation divided by the strength of an army that had none, a fault of the original (see [M5](m5.md)) that did not depend on
chance there. It is now corrected like the others (*Armies without strength do not stop the game*, see [M7](m7.md)); the game goes on to the end.

## The list of games to watch

With this in the program, all 16 nations played random numbers 101 to 130 again, with all fixes and in the three ways of [version 5](strategist-v5.md), 1,440 games ([table](strategist-search-0.1.5.tsv)): 107 won,
732 nations lost, 601 at the time limit. All victories replayed. The program lists the two best games with each nation.
