# Saving armies in danger: a trial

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

`src/OpenIC2.Strategist/Rescue.cs`, `OpenIC2.Trial --rescue`: **m** walks to the largest army in reach with room and joins it at once; **c** attacks, when no square in reach is safe,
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
