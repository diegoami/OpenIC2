# Strategist version 5: a trial in OpenIC2

Version 5 of the strategist of [Open Imperial Conquest](https://github.com/diegoami/imperial_conquest_2) is an experiment there
([its study](https://github.com/diegoami/imperial_conquest_2/blob/4f2a461a/docs/strategy/adaptive.md), code `e702d780`). It judges its own caution, recruits by need, and lets armies
exchange units. Here its parts are tried under the original's rules, with a player's sight.

## Plan, written on 2026-12-27 before the first campaign

- **Games:** Ptolemaic, Seleucid, Carthage, Rome, Greece, Macedonia, Media, Armenia, Bithynia, Thracia and Numidia. All fixes off, computer nations fight by strength, Focus 3 leads the
  player's battles. The five nations that almost always fall are left out: they would only add noise.
- **Variants:** baseline (the standard planning of version 0.1.3), caution, roles, both, specialists, and combined (specialists with caution). The rules are the other project's, but
  what a unit type is worth in the field was measured on OpenIC2's battle map before.
- **Development:** random numbers 301 to 304. Only for faults of the port. No numbers of the rules are tuned.
- **Confirmation:** random numbers 401 to 430, not looked at before. 30 x 11 = 330 games for each variant.
- **A crash of the original:** very rarely a game reaches a state in which the original divides by zero whatever chance decides (one of the 264 development games did). Such a game ends
  there: not won, not lost, with the cities held at that point. This was added after the development games and before the confirmation.
- **Decision:** a variant is taken into the program if, against the baseline,
  1. its mean number of cities at the end is higher, with the whole 99% interval above nothing (five comparisons; for each random number the mean over the eleven nations is one value, and
     a t interval is taken over the 30 values),
  2. it wins at least as many games, and
  3. it loses its nation in no more games.

  If several qualify, the one with the most cities is taken. If none does, the baseline stays and version 5 is not in the program.
- Every victory is played again from the record of its orders and clicks, without the strategist, and the game's memory has to be the same after every turn.

## A sixth variant, added on 2026-12-27 before any result of the confirmation was looked at

The development games showed that most men the strategist loses are not lost to enemies. An army can be given money only beside a town or a fleet. The strategist pays its mercenaries on
the last turn of a quarter, before it marches, and those in the field then get nothing and desert: 548,000 men in a game on average, of 920,000 lost in all.

Three corrections were tried on the 44 development games:

| Variant | Won | 300 cities or more at the end | Lost its nation | Cities at the end, mean | Men who left at the end of a quarter, no enemy near, in a game |
|---|---|---|---|---|---|
| Baseline | 6 | 2 | 13 | 180 | 548,000 |
| Every visit to a town fills the purse for one quarter | 7 | 4 | 10 | 187 | 266,000 |
| The same for two quarters | 6 | 2 | 19 | 155 | 101,000 |
| An army that collects mercenaries flees when no square is safe | 1 | 4 | 16 | 163 | 528,000 |

Only the first, `purse`, goes on. It plays the same 330 games of the confirmation, and the same three conditions decide, for this comparison by itself.


## Result of the confirmation

2,310 games, each game in [strategist-v5.tsv](strategist-v5.tsv). All 149 victories came out the same when played again from the record.

| Variant | Won | 300 cities or more at the end | Lost its nation | Cities at the end, mean | Against the baseline | 99% interval |
|---|---|---|---|---|---|---|
| Baseline | 24 | 37 | 95 | 179 | | |
| Caution | 29 | 33 | 92 | 182 | +2.4 | -11.7 to +16.6 |
| Roles | 10 | 29 | 132 | 160 | -19.0 | -30.2 to -7.8 |
| Both | 10 | 26 | 128 | 156 | -22.9 | -35.2 to -10.5 |
| Specialists | 19 | 24 | 145 | 155 | -24.1 | -41.5 to -6.6 |
| Combined | 17 | 23 | 129 | 155 | -24.7 | -39.5 to -9.8 |
| Purse | 40 | 31 | 122 | 175 | -4.7 | -20.1 to +10.6 |

**No variant qualifies.** The baseline stays, and none of them is used in the program.

- Recruiting by roles and specialists are worse than the baseline here. Caution by itself makes no difference that can be told from chance.
- `purse` fails the first and the third condition. It won in 28 games in which the baseline did not, and the baseline in 12 in which `purse` did not (sign test, p = 0.017, one of
  six comparisons), and it lost its nation in 27 games more. With the six large nations it won 36 to 24 and lost 33 to 16 of 180.

Won / 300 cities or more / nation lost / cities, 30 games each:

| Nation | Baseline | Caution | Roles | Both | Specialists | Combined | Purse |
|---|---|---|---|---|---|---|---|
| Ptolemaic | 12/10/0/307 | 17/8/0/316 | 2/9/1/273 | 6/8/1/273 | 8/9/5/284 | 9/11/1/294 | 14/7/0/307 |
| Seleucid | 9/13/0/305 | 5/14/1/298 | 6/9/0/297 | 3/11/0/293 | 7/5/2/282 | 4/4/1/266 | 15/11/1/315 |
| Carthage | 3/5/0/262 | 4/3/1/255 | 1/2/2/219 | 1/4/3/218 | 4/5/2/252 | 4/5/2/246 | 3/6/4/252 |
| Rome | 0/3/4/225 | 0/4/6/226 | 1/1/5/225 | 0/1/3/224 | 0/0/16/155 | 0/2/7/200 | 1/2/7/219 |
| Greece | 0/2/1/252 | 2/0/2/235 | 0/5/6/244 | 0/1/8/225 | 0/1/11/219 | 0/1/4/222 | 3/3/6/251 |
| Macedonia | 0/2/11/168 | 0/2/7/186 | 0/2/17/121 | 0/0/16/120 | 0/0/17/110 | 0/0/18/103 | 0/1/15/139 |
| Media | 0/2/8/159 | 0/1/8/163 | 0/1/17/115 | 0/1/13/121 | 0/4/7/175 | 0/0/15/120 | 2/1/7/174 |
| Armenia | 0/0/18/69 | 0/1/20/70 | 0/0/23/53 | 0/0/20/75 | 0/0/12/102 | 0/0/14/92 | 1/0/21/68 |
| Bithynia | 0/0/10/110 | 1/0/12/97 | 0/0/18/82 | 0/0/19/71 | 0/0/20/75 | 0/0/19/76 | 1/0/13/107 |
| Thracia | 0/0/16/106 | 0/0/11/128 | 0/0/17/111 | 0/0/20/87 | 0/0/27/39 | 0/0/24/62 | 0/0/23/73 |
| Numidia | 0/0/27/10 | 0/0/24/26 | 0/0/26/24 | 0/0/25/14 | 0/0/26/15 | 0/0/24/21 | 0/0/25/15 |

### What was found on the way

- **A battle without an end**, in one game of `caution` (Seleucid, 426): two units on one square, as the original's map allows, and no click reaches the enemy's. After 20 turns in which
  nothing changes the strategist now presses the button of the computer general, as a player could. The game in the table was played with this correction, all others without. The
  strategist of version 0.1.3 has the fault too.
- **How nations are lost.** Of the baseline's 95 losses 53 are an overdraft and 26 unpopularity; 16 are conquests. The credit limit is a 500th of the nation's wealth, and falls with every
  town lost: small nations owe 80 to 97% of it. But borrowing less does not help by itself: in the [search](strategist-search.tsv) for version 0.1.3 careful play lost 245 nations and
  standard play 248, of 480 each. The overdraft is mostly the last step of a war that goes badly.

### What the units are worth

On OpenIC2's battle map, 576 battles for each type added to the same army; victories more than without:

| | Heavy infantry | Light cavalry | Heavy cavalry | Light infantry | Archers |
|---|---|---|---|---|---|
| Here | 120 | 96 | 67 | 60 | 28 |
| The other project | 125 | 76 | 54 | 54 | 24 |

The same soldiers before and after 116 exchanges of the development games: the field army won 45.1% of its battles instead of 30.7%, the siege army 10.0% instead of 13.8%, and siege
strength rose by 9%. So exchanges do what they are meant to, and the games are still worse. Why is not known. Of the six large nations' men, 300,000 a game went down with destroyed
armies, against 187,000 for the baseline.

## Differences from the other project

- `Adaptive.cs`, `Specialize.cs`, `Aims.cs`, `Ferries.cs`, `FocusForecast.cs`, `FocusPlanning.cs`, `March.cs` and `Strategist.cs` are those of `e702d780` but for: the namespace, the five
  field values above, the hook that watches staging (left out), and `FillPurses` (only here).
- The adapter is OpenIC2's own: `PlayerSeat` exchanges units in the original's dialog, one at a time, and checks that each has moved. Focus leads battles by clicks, and tries its plans
  with the original's rules.
- A player's sight: strength of foreign armies, unity and morale are what the original tells a player. The original's rules, its bugs and its computer nations apply.
- The staging correction (a recruiting army in danger leaves) was in version 0.1.3 already.
- The variants `zero` and `one` gave the same orders and clicks as standard and conservative play in 4 of 4 games.

## Commands

With `DATA` the original's data file:

```sh
dotnet build src/OpenIC2.Trial -c Release
T=src/OpenIC2.Trial/bin/Release/net10.0/OpenIC2.Trial
$T DATA --nations rome --seeds 401-430 --arm baseline --verify      # or caution, roles, both, specialists, combined
$T DATA --arena arena.tsv
$T DATA --nations rome --seeds 301 --arm specialists --trace traces/rome-301.trace
$T DATA --exchanges exchanges.tsv --traces traces
```

`--verify` plays every victory again from its record, `--verify-all` every game.
Version 0.1.7 removed `--arm purse`. The option is available in the `v0.1.6` checkout.

## Second test of `purse`, planned on 2026-12-27 before its first game

More victories and more lost nations are not what the rule above can weigh, so `purse` is tried once more, on new numbers and for the one question of victories.

- Ptolemaic, Seleucid, Carthage, Rome, Greece and Macedonia, random numbers 501 to 600, `purse` and baseline: 1,200 games. Both with the correction for battles without an end.
- `purse` counts as better at winning if it wins more games, with p below 0.01 in a two-sided sign test over the games that only one of the two won.
- Lost nations and mean cities are reported beside it. If it wins more and also loses more, whether to use it is the owner's choice, not the test's.

### Result

**`purse` is better at winning, and loses more nations.** 1,199 of the 1,200 games ended, and all 225 victories replayed. One baseline game stopped (see below); its pair is left out.

Won / nation lost / mean cities:

| Nation | Baseline | Purse |
|---|---|---|
| Ptolemaic | 39/2/314 | 57/3/322 |
| Seleucid | 27/2/306 | 52/0/320 |
| Carthage | 15/3/256 | 31/6/276 |
| Rome | 0/19/215 | 1/25/221 |
| Greece | 1/8/255 | 2/17/253 |
| Macedonia (99 games) | 0/30/172 | 0/42/177 |
| All | 82/64/253 | 143/93/262 |

- Victories: 98 games were won only by `purse`, 37 only by the baseline (sign test, p = 0.00000015). The rule is met.
- Lost nations: 68 only by `purse`, 39 only by the baseline (p = 0.007).
- Mean cities: +8.5, 99% interval −0.7 to +17.6.
- The gain and the loss fall on different nations. With Ptolemaic, Seleucid and Carthage `purse` won 140 games to 81 and lost 9 nations to 7. With Rome, Greece and Macedonia it won 3 to 1
  and lost 84 to 57. The first test, 90 games on each side, points the same way: 32 to 24 won and 5 to 0 lost; 4 to 0 won and 28 to 16 lost. This split was made after seeing the results.

### A living nation that rises again

Baseline, Macedonia, 575 stopped in turn 396: a town was missing from its owner's list. The cause is a fault of the original:

1. A captured town costs its owner 15 unity, with no lower limit (0x44BB18). Here the Seleucids stood at −90 with 59 towns.
2. When an unhappy town that once belonged to them looks for a master, unity of 0 or less is taken to mean that the nation has fallen (0x44C204), so it is brought back (0x44C360). That
   sets its number of towns to 0 while it still owns 59, and only the towns that join it now are counted and listed.
3. When one of the other 59 changes hands, it is not in the list. The original goes on with a number left over from its caller; the port stops (see [M2](m2.md)). So M2 was wrong to say
   that this needs a damaged game.

The second step was checked in the original's own code, emulated: a nation with 65 towns and a unity of −90 rose again, owned 74 afterwards and counted 9. What the original does in the
third step was only read.

It is rare. All 1,200 games were played again to look for it: 1,199 ended as before, and a living nation rose again only in this one. The new fix *Only fallen nations rise again* (menu
*Fixes*, off at first, see [M7](m7.md)) lets the unhappy town join the nation instead. With it the game goes on to the end of the 20 years, with 235 towns.

## In the program: Ptolemaic, Seleucid and Carthage pay at every visit

Since 2026-12-27 the program plays with all [fixes](m7.md). So all 16 nations played random numbers 101 to 130 once more, with all fixes and in three ways, 1,440 games
([table](strategist-search-fixed.tsv)). All 100 victories replayed. Won / nation lost / mean cities, 30 games each:

| Nation | Standard | Careful | Purse |
|---|---|---|---|
| Ptolemaic | 16/0/316 | 14/0/309 | 22/0/331 |
| Seleucid | 6/1/299 | 11/0/309 | 16/1/316 |
| Carthage | 1/3/252 | 2/1/259 | 10/0/305 |
| Greece | 1/2/254 | 0/3/238 | 0/5/254 |
| Rome | 0/6/222 | 0/3/215 | 0/6/230 |
| Macedonia | 0/9/168 | 0/9/134 | 1/9/188 |
| Media | 0/4/174 | 0/4/165 | 0/7/166 |
| Thracia | 0/10/131 | 0/12/124 | 0/15/120 |
| Bithynia | 0/16/70 | 0/17/65 | 0/21/61 |
| Armenia | 0/19/66 | 0/17/69 | 0/18/71 |
| Celtiberia | 0/21/52 | 0/20/48 | 0/25/31 |
| Gaul | 0/29/32 | 0/29/16 | 0/27/43 |
| Numidia | 0/23/14 | 0/21/14 | 0/25/10 |
| Dacia | 0/30/4 | 0/30/3 | 0/30/4 |
| Illyria | 0/30/2 | 0/30/1 | 0/30/2 |
| Galatia | 0/30/2 | 0/30/2 | 0/30/3 |
| **All** | **24/233/129** | **27/226/123** | **49/249/134** |

With Ptolemaic, Seleucid and Carthage `purse` won 48 games to 23 and lost one nation to four. It is the third set of games to show this, and the first with the fixes, so version 0.1.4 plays these
three nations that way. The strategist decides it by the nation; there is nothing to set. The other nations keep the standard or careful way: `purse` gains them little and costs them
more nations (Rome, Greece and Macedonia 84 to 57 in the second test, all thirteen 248 to 229 here).

This is not what the first rule above asked for. It judged all eleven nations together, and there `purse` failed. Nothing else of version 5 is in the program.
