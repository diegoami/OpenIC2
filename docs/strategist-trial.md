# A trial: can a program win under the original's rules?

**Yes, sometimes.** Version 3 of the *strategist* of [Open Imperial Conquest](https://github.com/diegoami/imperial_conquest_2) conquered all 334 cities in 13 of 60 games
with six of the larger nations, and in 1 of 200 with the ten others. It had the rules of a person, battles on the battle map, and only what a player sees. Measured on 2026-12-26.
Version 2 never won that way; [that first trial](#the-first-trial-version-2) is below.

## Version 3

`src/OpenIC2.Trial` lets the strategist play OpenIC2 for one nation against fifteen nations led by the original's computer. It gives orders only through what a player has, clicks on the
map and the original's dialogs, and changes nothing else in the game. In battles *Focus 3*, a general of the same project, leads the player's army, also by clicks. Both are unchanged,
from commit `68587947`. They were tuned on that other game, not here.

Every game was played once with random seeds 101 to 110 and counted, all fixes off. [The table of all 440 games](strategist-trial-v3.tsv).

| Nation (cities at the start) | Won | Turns of the 480 it took | 300 cities or more at the end | Lost its nation | Most cities |
|---|---|---|---|---|---|
| Ptolemaic (46) | 6 of 10 | 363 to 471 | 2 | 1 | 334 |
| Seleucid (62) | 5 | 355 to 479 | 1 | 0 | 334 |
| Carthage (34) | 2 | 425, 447 | 2 | 0 | 334 |
| Greece (21) | 0 | | 3 | 0 | 309 |
| Rome (25) | 0 | | 1 | 2 | 320 |
| Macedonia (16) | 0 | | 1 | 3 | 302 |
| **These six** | **13 of 60** | | **10** | **6** | |

The other ten nations played with the strategist's standard and with its *conservative* planning, which borrows less and fights more carefully:

| Nation (cities at the start) | Won, standard / conservative | Lost its nation | Cities at the end, mean | Most cities |
|---|---|---|---|---|
| Bithynia (13) | 0 / **1** (turn 441) | 5 / 2 | 85 / 145 | 184 / 334 |
| Media (14) | 0 / 0 | 1 / 2 | 189 / 200 | 246 / 292 |
| Thracia (12) | 0 / 0 | 6 / 3 | 108 / 139 | 280 / 270 |
| Armenia (10) | 0 / 0 | 7 / 3 | 73 / 124 | 198 / 240 |
| Celtiberia (19) | 0 / 0 | 9 / 9 | 26 / 24 | 164 / 167 |
| Numidia (8) | 0 / 0 | 10 / 9 | 8 / 9 | 19 / 70 |
| Gaul (28) | 0 / 0 | 10 / 10 | 22 / 12 | 41 / 28 |
| Dacia (8), Galatia (9), Illyria (9) | 0 / 0 | 30 / 30 | 4 / 2 | 12 / 11 |
| **All ten** | **0 / 1 of 100** | **78 / 68** | **52 / 66** | |

Four of the wins were played again and came out the same: one each with Ptolemaic, Seleucid, Carthage and Bithynia.

## What the strategist sees

A player learns the troops of a foreign army by type, but not its morale, the number of its units or their quality. Unity, loyalty and morale are told in words, each for a range of
values. Foreign cities do not show their supplies. In battle the quality and morale of enemy units are not told.

The strategist and its general were made for a game that gives them the numbers. Here they get the middle of what the word stands for. For what is not told they get one fixed guess,
the usual value in games among computer nations. In battle a unit's morale is guessed from its losses and from the units that ran. Shots can be counted, so they are known.

With the exact numbers, 60 games each with the six nations:

| General | Won with a player's sight | Won with the exact numbers |
|---|---|---|
| Focus 3 | 13 | 14 |
| Focus 2 | 4 | 10 |

**The first trial below used the exact numbers.** An earlier version of this report said that the strategist saw only what a player can see or work out. That was wrong.

## Computer nations on the battle map

OpenIC2 can let computer nations fight each other on the battle map too (menu *Rules*, `--others map` here). The other project does so in its watched games, where version 3 won more
often. The same 60 games with the six larger nations, Focus 3, standard planning and a player's sight:

| Computer nations | Won | 300 cities or more at the end | Lost its nation | Cities at the end, mean |
|---|---|---|---|---|
| By strength, as in the original | 13 of 60 | 10 | 6 | 260 |
| On the battle map | 11 | 11 | 5 | 255 |
| On the battle map, no peace among them after a battle, and no second turn after a battle with the player | 21 | 15 | 5 | 280 |

The map alone made no difference that these games could show. The last row was played with a changed copy of OpenIC2. It suggests that peace or the second turn matters, or both together.
Which one was not tried, and 21 against 13 can still be chance (p = 0.16; 0.06 against 11).

## Checks

- With exact numbers the new program plays three games of the first trial exactly as before.
- The general was first run on its own project's board, and its orders were given here. Both boards were compared after 101,429 turns. They differed after 265. In all 63 of these
  that were looked at, the original's map was already wrong: two units on one square, or one missing from the map. A click then finds nobody or another unit. This is a fault of the original, and
  it costs the player's side its order. Now the general sees OpenIC2's board after every order. Two games with exact numbers came out the same both ways.
- In the 60 games with Focus 3, 181 of 623,867 orders in battle had no effect.

## The first trial, version 2

**Yes, if battles are decided by the short formula; not on the battle map.** Measured on 2026-12-25.

The *strategist* of [Open Imperial Conquest](https://github.com/diegoami/imperial_conquest_2) (version 2, unchanged, from commit `61c8ea1`) played OpenIC2 for one nation against
fifteen nations led by the original's computer. `src/OpenIC2.Trial` lets it read the game and give orders. It orders only through what a player has, clicks on the map and
the original's dialogs, and changes nothing else in the game. It read exact numbers where a player sees words or nothing. It was tuned on that other game, not here.

Six nations, ten games each with random seeds 101 to 110, every game played once and counted, all fixes off. [The table of all 120](strategist-trial.tsv).

| Nation (cities at the start) | Won with the formula | Its other results: cities after 20 years | Won on the battle map | Most cities on the battle map |
|---|---|---|---|---|
| Ptolemaic (46) | 8 of 10 | 317 to 327 | 0 of 10 | 322 |
| Carthage (34) | 7 | 266 to 325 | 0 | 220 |
| Seleucid (62) | 5 | 292 to 328 | 0 | 328 |
| Rome (25) | 1 | 255 to 320 | 0 | 257 |
| Greece (21) | 1 | 272 to 322, one overthrown | 0 | 246 |
| Macedonia (16) | 0 | 230 to 322 | 0 | 240 |
| **All** | **22 of 60** | | **0 of 60** | |

Winning means all 334 cities within 20 years, by the original's own message. In its own game the strategist also won 22 of 60 with these nations, though spread differently (9, 3, 5,
2, 0 and 3). The original's computer never held more than 122 cities in 200 games without a player.

### Why the battle map matters

- **Formula:** how computer nations fight each other. A player never gets it in the original, so these games are not the original's for a person.
- **Battle map:** what the original gives a player. Here the computer general led the player's army.

In 5,172 battles between armies from computer games both had the same winner in 94% of cases. But the map costs more men: attackers who won both ways lost 20% of theirs by the
formula and 33% on the map, and 42% against 24% when they were at most half as many again as the defender. Armies that are ground down take fewer cities. The strategist
also builds many archers, which count three times against cities. Whether the computer general wastes them was not studied, nor how well a person would do.

### Why the strategist wins on the battle map in its own game

There, with a computer general on both sides, it won 30 of 160 games on the battle map, 25 of 60 with these six nations. Two things were compared.

**The battles themselves are the same.** The same armies with the same random numbers fought 2,082 battles in both programs. The winner was always the same, and the winner lost 31% to
32% of its men in both. In 41 of the 694 battles between two computer armies something small differed. The original's own code agreed with OpenIC2 in all 41. Most of them come from how the
other program sorts a computer army before a battle: units of equal strength end up in another order. With that sort corrected, 19 of 1,036 battles still differed, for reasons not found.
Neither order is better: winners and losses stayed the same.

**The conditions are not.** Each was switched on in a copy of OpenIC2:

| Conditions | Won | Cities at the end, mean |
|---|---|---|
| As the original treats a person | 0 of 60 | 193 (30 of the games) |
| The player's army gets what the original gives only to computer nations: 3 more morale in every battle, which it keeps, and its strongest units first | 3 of 30 | 226 |
| Computer nations also fight each other on the battle map | 1 of 30 | 212 |
| Both, and a computer nation does not play its turn once more after a battle with the player | 12 of 60 | 257 |
| The same, and computer nations never make peace after a battle | 17 of 60 | 268 |

The last row has all differences that were found. Its 17 of 60 and the other game's 25 of 60 can differ by chance. A person has none of these conditions in the original.

### Limits of the first trial

- The seeds are only ten for each nation. Ten nations were not tried.
- With the formula, the nation still counted as a person's in all other rules. As a computer nation some of them differ, such as recruiting and landing.
- The trial answers offers of peace after a battle at once, by the strategist's own rule, because the original asks at once.
- A game takes about 15 seconds. The same seed gives the same game: one win was played again.
- No separate review has been done.

## Limits

- Ten seeds for each nation are few. A nation that never won here may win with others.
- The conservative planning was not tried with the six larger nations.
- The guesses are one fixed set. A person would learn more from watching an army over several turns.
- It cannot be said how much of the gain over version 2 is due to the strategist and how much to the general. Both changed.
- The trial answers offers of peace after a battle at once, by the strategist's own rule, because the original asks at once.
- The same seed gives the same game.
- No separate review has been done.

## Running it

Since the results above the strategist has become part of OpenIC2 (`src/OpenIC2.Strategist`), and its general tries its plans with OpenIC2's own rules. Of 68 games played again 47 are
the same to the last city. The others take another course after a battle in which the original's map had lost a unit or had two on one square: the old program planned with the right
places of the units there, and the new one with the clicks a player has. In four of these games all 2,947 plans on a right map were the same, and 8 of 94 on a wrong one were not. In all, the
new version also won 13 of the 60 games, not all with the same numbers. The table has the old version's.

With `DATA` the original's data file:

```sh
dotnet build src/OpenIC2.Trial -c Release
src/OpenIC2.Trial/bin/Release/net10.0/OpenIC2.Trial DATA --nations ptolemaic,seleucid --seeds 101-110
```

`--planning conservative` changes the strategist's planning, `--general focus2` or `computer` who leads its battles, and `--sight exact` gives it the game's own numbers.
`--general computer --sight exact` with `--battles map` or `--battles formula` repeats the first trial. `--trace FILE` keeps the strategist's reasons, and `--refused` counts the orders
the original refused. A game takes 10 to 15 seconds.
