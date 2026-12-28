# Finishing before the deadline: a study

**Result: nothing of this is in the program.** Strong nations lose time at the sea, but none of the changes tried wins more games. One question was settled on the way: why recruiting more heavy infantry helps the
other project and not OpenIC2.

The code of the trials is not in `main`. It is in [commit 2fec1d0](https://github.com/diegoami/OpenIC2/tree/2fec1d0/src/OpenIC2.Strategist), with everything switched off.

Development games with all fixes on, a player's sight and 480 turns ([every game](speed.tsv)). Near: 300 towns or more at the deadline. Differences are towns at the end, ± one standard error.

## Where the time goes

Ptolemaic, Seleucid, Carthage, Rome and Greece, random numbers 1001 to 1030, 144 games they survived: 52 won, 21 near, 38 with 250 to 299 towns.

- Of the turns of strong armies between turns 120 and 360, 20 to 37% go into the march to a ship in the games won. In 20 games looked at closely, armies on that march spent about 870 turns a game, two thirds of them far from the ship.
- A fleet takes twelve turns to build. Armies with nothing else to do waited about 340 turns a game for it.
- The winners hold 15,000 to 28,000 in the treasury late in the game, with mercenaries of about 200,000 men on offer.

## What was tried

| | Games | Won | Near | Lost | Difference |
|---|---|---|---|---|---|
| Today | 50 | 20 | 6 | 1 | |
| Two armies that go round for mercenaries, not one | 50 | 15 | 13 | 6 | −7 ± 9 |
| Three | 50 | 14 | 11 | 5 | −13 ± 9 |
| A landmass is left at 16 rival towns, not 8 | 50 | 12 | 12 | 5 | −8 ± 6 |
| Landing with two armies together, not four | 50 | 20 | 10 | 1 | +3 ± 6 |
| Today | 100 | 34 | 17 | 3 | |
| One fleet built in advance | 100 | 40 | 13 | 8 | +4.5 ± 5.5 |
| Two | 100 | 36 | 12 | 11 | −8.7 ± 6.1 |
| One, and an army stays for every 40 towns | 100 | 33 | 17 | 7 | −1.6 ± 5.3 |
| One, and an army stays for every 25 towns | 100 | 13 | 15 | 18 | −32 ± 7 |
| One, and [early defence](army-mix.md) | 100 | 34 | 19 | 6 | −2.8 ± 5.8 |
| Today, new random numbers 1021 to 1050 | 150 | 46 | 31 | 8 | |
| One fleet built in advance, the same | 150 | 47 | 34 | 10 | −1.2 ± 3.9 |

One fleet in advance takes 6% more towns a turn, in both sets of games. But 12% more armies are destroyed, and in the new games it won 47 to 46.

## Heavy infantry and pay

On the other project's engine two heavy infantry to one archer won 63 games to 35 ([the lab's issue 7](https://github.com/diegoami/open_imperial_conquest_lab/blob/15d34c2/results/issue-7/README.md)), here 54 to 52
([army mixes](army-mix.md)). Ptolemaic, Seleucid and Carthage, 90 games each:

| Games won | Usual recruiting | Two heavy infantry to one archer |
|---|---|---|
| Mercenaries paid at the end of the quarter only, as there | 24 | 39 |
| Mercenaries paid at every visit to a town, as in the program | 52 | 53 |

So most of the difference is the pay. Without it heavy infantry helps here as well (+23 ± 5 towns). With it, it does not.
