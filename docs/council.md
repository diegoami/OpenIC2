# The council: a first decision layer

**Result: in the program.** It passed its deciding test: no regression, and fewer nations lost.

## Why

The owner's point of 2026-12-28: nothing the strategist does should be absolute, everything should depend on circumstances. "Build a fleet in advance, if you can afford it and you are going to need it." Until then
each rule had its own fixed limit, and nobody compared them. About 40 variants that were always on ended level with the strategist of 0.1.5 or below. One reason: they helped in some situations and
harmed in others. A fleet built in advance cost nations with fewer than 66 towns at turn 120 nine leaders in 79 games, against none, and did not harm large ones.

## How

`src/OpenIC2.Strategist/Council.cs`. Every turn it judges the situation, as ranges from 0 to 1, from what a player sees:

- **need** of money: none with 8,000 to spare.
- **danger**: how close unity is to 650, below which disloyal towns go over with their neighbours.
- **haste**: how much a turn counts for victory before the deadline. Nothing when it is out of reach or as good as reached.

Then it counts gain and cost in one unit, towns. A thousand talents are worth 0.15 towns to a nation that has enough, and up to 1.65 to one in need. Three decisions come before it so far:

| | Gain | Cost |
|---|---|---|
| A fleet before anybody waits for it | the turns that armies would stand idle while it is built, less if there is danger at home | its price and upkeep, by the need of money |
| Taxes of 40% instead of 10% | the money, by the need of it | disloyal towns near enemy armies, by the danger |
| An army goes for an enemy that threatens our towns | the town it can storm and those that would go over, by the danger; less if there is haste | the conquest it leaves, which competes for the same army |

Everything else is as before. In debt taxes still follow the old rule. The reasons are in the log, for example:
`council: taxes down, worth 0.05 towns a turn against 0.20; need of money 0.99, danger 0.67, haste 1.00`.

## The deciding test

1,320 games, eleven nations with 60 random numbers each. [The plan](https://github.com/diegoami/open_imperial_conquest_lab/blob/53d250a/experiments/openic2/council.json) was fixed before the first game,
[every game](https://github.com/diegoami/open_imperial_conquest_lab/tree/claude/lucid-johnson-p90zde/results/openic2/council) is in the lab. It passed with at most 10 wins fewer, 10 lost nations more and 3 towns
fewer, about what chance alone moves.

| | Won | 300 towns or more at the deadline | Nation lost | by debt / unpopularity / conquest | Mean towns | Armies destroyed in 100 turns |
|---|---|---|---|---|---|---|
| Fixed limits (0.1.5) | 86 | 74 | 208 | 118 / 66 / 24 | 182.6 | 1.59 |
| Council | 97 | 59 | 183 | 114 / 36 / 33 | 189.1 | 1.64 |

- Lost only by one of them: 72 with fixed limits, 47 with the council (p = 0.027). Towns +6.4 (99% range +0.4 to +12.4).
- Won only by one of them: 45 with the council, 34 without (p = 0.26). That it wins more is not shown.
- Afterwards a fault turned up in the trial program: in 27 of the 60 pairs with Ptolemaic an enemy attacked before the first turn, and the strategist's first order was given with that battle still open, in the
  enemy's turn. Both versions had it. All 120 games with Ptolemaic were played again without it: four ended differently, and the result is the same, 97 wins to 86, 183 nations lost to 208, +6.4 towns.
- In the 550 pairs of development before, it was level: 82 wins to 81, 162 nations lost to 167.
- Falls to unpopularity went from 66 to 36. No single change before had achieved that.
- By nation: Thracia lost 21 leaders instead of 34, Ptolemaic won 42 games instead of 30, Carthage 15 instead of 19, Numidia lost 50 leaders instead of 47. For one nation the numbers are small.

## The list of games to watch

With the council, all 16 nations played random numbers 101 to 130 again, with all fixes and in the three ways of [version 5](strategist-v5.md), 1,440 games ([table](strategist-search-0.1.6.tsv)): 122 won, 710 nations lost,
608 at the time limit. The same games without it, [for version 0.1.5](strategist-search-0.1.5.tsv): 107, 732 and 601. All victories replayed. The program lists the two best games with each nation.

## Next

One decision at a time, each with its own test: protecting armies that hire, more risk when time runs out, armies with a bad mix.
