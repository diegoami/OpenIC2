# Loyal towns, other mixes of troops and early defence: trials

**Result: nothing of this is in the program.** No version plays clearly better than today's strategist, and all with recruited light infantry play worse. These are development games; no version has earned
a deciding test with a plan fixed in advance.

The code of the trials is not in `main`. It is in [commit 2fec1d0](https://github.com/diegoami/OpenIC2/tree/2fec1d0/src/OpenIC2.Strategist), with everything switched off.

All games: eleven nations, all fixes on, 480 turns, a player's sight. 110 games are random numbers 1001 to 1010, 330 are 1001 to 1030. Every game is in [army-mix.tsv](army-mix.tsv). Differences are in towns
at the end, against today's strategist in the same games, ± one standard error.

## Why nations fall to unpopularity

57 of 660 control games of the [credit trial](finance.md) ended that way. They were played again with exact figures:

- From the last time unity stood at 650, a nation lost 19 towns on average before its leader fell. 8 were stormed and 11 went over by themselves.
- A town goes over with a stormed neighbour if unity is below 650, its own loyalty below 65, and the enemy strong enough (0x44BA1C). In large nations about 80% of the towns were below 65.
- Of the unity lost since then, about 380 points went with towns and armies, 98 with recruiting and 48 with taxes. The season gave 143 back.
- A computer nation never accepts a player's proposal of peace (0x452D94), so there is no way out by diplomacy.

## Lower taxes

Today taxes are 40% while unity is at least 720 and the treasury below 25,000, else 10%.

| Taxes are also low | Games | Won | Lost | by unpopularity | Difference |
|---|---|---|---|---|---|
| Today | 330 | 52 | 102 | 18 | |
| below unity 800 | 330 | 49 | 93 | 22 | +4.6 ± 4.1 |
| below unity 800 without debts, if over half the towns waver | 330 | 52 | 101 | 19 | +2.5 ± 1.7 |
| Today | 110 | 20 | 33 | 6 | |
| with 5,000 in the treasury | 110 | 18 | 34 | 7 | −2.6 ± 3.6 |
| without debts | 110 | 16 | 32 | 5 | +2.0 ± 6.0 |
| without debts, if over half the towns waver | 110 | 12 | 33 | 6 | −0.7 ± 3.4 |
| with 5,000, or below unity 800 | 110 | 18 | 27 | 6 | +7.4 ± 7.9 |

None prevents falls to unpopularity. Loyalty recovers slowly, and many collapses take 5 to 15 turns.

## Other troops

The owner's idea: too many archers make weak armies, and light infantry could take their place. In 2,190 battles of today's strategist, at about equal field strength, armies with less than 40% archers won 82%, with
40 to 60% archers 58% (36 battles), with more 38% (13 battles). The strategist's forecast of battles already counts the mix.

H is a battalion of heavy infantry, A archers, L light infantry, C light cavalry, ordered in this sequence. 110 games each:

| Recruiting | Men in L | Won | Lost | Difference |
|---|---|---|---|---|
| Today | | 20 | 33 | |
| HHA | | 17 | 33 | +1.5 ± 8.5 |
| HA | | 11 | 41 | −20 ± 8 |
| HAHC | | 10 | 50 | −49 ± 10 |
| HAHAHAHALA | 15,000 / 10,000 / 8,000 | 7 / 4 / 4 | 48 / 43 / 40 | −37 / −35 / −29 ± 9 |
| HALA | 15,000 / 10,000 / 8,000 | 0 / 1 / 0 | 83 / 76 / 65 | −107 / −89 / −85 ± 9 |
| HHAHHL | 8,000 | 10 | 40 | −32 ± 8 |
| HHAL | 8,000 | 7 | 38 | −31 ± 9 |
| Today, every fourth A is L | 8,000 | 10 | 43 | −25 ± 9 |
| Today, every second A is L | 8,000 | 10 | 41 | −35 ± 9 |

HHA alone kept up, so it played 330 games: 54 won and 108 lost, against 52 and 102 today, −2.7 ± 5.3. Neither better nor worse.

### Why the others do worse

Four random numbers with each nation were played again with full accounts. Turn 48, the 30 games of 44 in which the nation lives in all versions, means:

| | Towns | Recruiting limit used | Treasury | Pay a quarter | Battalions | Field strength | Siege strength |
|---|---|---|---|---|---|---|---|
| Today | 66 | 97% | −3,750 | 1,345 | 53 | 144,000 | 379,000 |
| HHA | 57 | 78% | −8,181 | 1,311 | 39 | 138,000 | 241,000 |
| HA | 69 | 87% | −6,512 | 1,276 | 45 | 137,000 | 296,000 |
| Every second A is L, 8,000 | 61 | 99% | −3,169 | 1,274 | 41 | 116,000 | 289,000 |
| HHAL, 8,000 | 61 | 90% | −5,478 | 1,585 | 46 | 149,000 | 299,000 |
| HALA, 15,000 | 58 | 98% | −1,445 | 1,336 | 42 | 107,000 | 353,000 |

A nation can be short of two things, money and the recruiting limit:

| One battalion | Price | Pay a quarter | Field | Siege |
|---|---|---|---|---|
| Heavy infantry, 6,000 | 600 | 60 | 6,000 | 6,000 |
| Archers, 3,500 | 70 | 17 | 1,400 | 10,500 |
| Light infantry, 8,000 | 80 | 40 | 1,600 | 8,000 |

- **Light infantry wastes the limit.** With the same limit used and the same pay as today, the army has 19% less field and 24% less siege strength. At 15,000 men the money even stays in the treasury, because the
  limit is full. The gap stays for the whole game.
- **Heavy infantry early wastes money.** The nation is at its debts before the limit is used, and storms fewer towns: Media had 28 towns instead of 39 at turn 48 with HHA (30 random numbers), Bithynia a lower credit
  limit for the whole game. Fewer towns mean less credit. Those who live long enough catch up later.
- Today's order, many archers first and more heavy infantry later, fits both. That is why it is hard to beat.

*Scarce* follows from this: about 30% heavy infantry while money is short, up to 75% once the recruiting limit is nearly full. 110 games: 18 won, 38 lost, +2.2 ± 8.9. Level with today.

## Armies with too many archers

Such an army goes beside a better mixed one in reach, also without an enemy near. They become one army, or exchange battalions until both have about the same share of archers. 110 games each:

| Too many | Joined / exchanged | Won | Lost | Battles lost | Difference |
|---|---|---|---|---|---|
| Today | | 20 | 33 | 849 of 7,581 | |
| over 50% | 102 / 217 | 17 | 34 | 816 of 7,390 | −1.8 ± 5.2 |
| over 35% | 254 / 339 | 15 | 36 | 791 of 7,436 | −2.5 ± 6.8 |

It works as meant but does not help.

## Defence before the first town falls

Today an army goes after an enemy army among our towns if it is up to 6 turns away, and up to 14 turns away once a town near it has fallen. In the trial ([`Defence.cs`](https://github.com/diegoami/OpenIC2/tree/2fec1d0/src/OpenIC2.Strategist/Defence.cs)) it also goes up to 14 turns if that enemy could
cost several towns: the one it storms, and at a unity of up to about 750 the disloyal ones around it.

| Goes for enemies that could cost | Weight | Games | Won | Lost | Difference |
|---|---|---|---|---|---|
| Today | | 110 | 20 | 33 | |
| two towns | 12 a town | 110 | 20 | 28 | +5.8 ± 5.3 |
| two towns | 25 a town | 110 | 18 | 33 | +0.3 ± 4.8 |
| one town | 12 a town | 110 | 16 | 37 | −12 ± 8 |
| Today | | 330 | 52 | 102 | |
| two towns | 12 a town | 330 | 51 | 101 | +2.2 ± 3.1 |

The best of the three looked good in the first 110 games. In the 220 that followed it won 31 games to 32, lost 73 nations to 69, and held 0.4 ± 3.9 towns more. It does not help, and falls to unpopularity were not
fewer (26 to 18).
