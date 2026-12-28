# Loyal towns and other mixes of troops: trials

**Result so far: nothing of this is in the program.** No version plays clearly better than today's strategist, and all with recruited light infantry play worse. These are development games; no version has earned
a deciding test with a plan fixed in advance.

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

Pay goes by men, and so does the part of the recruiting limit that depends on size, but a man of the light infantry has a fifth of the field strength of a heavy one. For the pay of 8,000 light infantry a nation keeps two battalions of
archers, which count 21,000 in a siege instead of 8,000. This is the likely reason, not a tested one. Mercenaries do not use up the recruiting limit; the strategist hires light infantry as before.

## Armies with too many archers

Such an army goes beside a better mixed one in reach, also without an enemy near. They become one army, or exchange battalions until both have about the same share of archers. 110 games each:

| Too many | Joined / exchanged | Won | Lost | Battles lost | Difference |
|---|---|---|---|---|---|
| Today | | 20 | 33 | 849 of 7,581 | |
| over 50% | 102 / 217 | 17 | 34 | 816 of 7,390 | −1.8 ± 5.2 |
| over 35% | 254 / 339 | 15 | 36 | 791 of 7,436 | −2.5 ± 6.8 |

It works as meant but does not help.
