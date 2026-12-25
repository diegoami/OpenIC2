# A trial: can a program win under the original's rules?

**Yes, if battles are decided by the short formula; not on the battle map.** Measured on 2026-12-25.

The *strategist* of [Open Imperial Conquest](https://github.com/diegoami/imperial_conquest_2) (version 2, unchanged, from commit `61c8ea1`) played OpenIC2 for one nation against
fifteen nations led by the original's computer. `src/OpenIC2.Trial` lets it read the game and give orders. It orders only through what a player has, clicks on the map and
the original's dialogs, and changes nothing else in the game. It sees what a player can see or work out. It was tuned on that other game, not here.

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

## Why the battle map matters

- **Formula:** how computer nations fight each other. A player never gets it in the original, so these games are not the original's for a person.
- **Battle map:** what the original gives a player. Here the computer general led the player's army.

In 5,172 battles between armies from computer games both had the same winner in 94% of cases. But the map costs more men: attackers who won both ways lost 20% of theirs by the
formula and 33% on the map, and 42% against 24% when they were at most half as many again as the defender. Armies that are ground down take fewer cities. The strategist
also builds many archers, which count three times against cities. Whether the computer general wastes them was not studied, nor how well a person would do.

## Limits

- The seeds are only ten for each nation. Ten nations were not tried.
- With the formula, the nation still counted as a person's in all other rules. As a computer nation some of them differ, such as recruiting and landing.
- The trial answers offers of peace after a battle at once, by the strategist's own rule, because the original asks at once.
- A game takes about 15 seconds. The same seed gives the same game: one win was played again.
- No separate review has been done.

## Running it

With `DATA` the original's data file and `FOLDER` a checkout of diegoami/imperial_conquest_2:

```sh
dotnet build src/OpenIC2.Trial -c Release -p:Strategist=FOLDER/tools/Experiments/Strategist
src/OpenIC2.Trial/bin/Release/net10.0/OpenIC2.Trial DATA --nations ptolemaic,rome --seeds 101-110 --battles formula
```

`--battles map` fights on the battle map, `--trace FILE` keeps the strategist's reasons, and `--refused` counts the orders the original refused.
