# Keeping credit for bad times: a trial

**Result: not built in.** Fewer nations fall to their debts, but as many fall in all, and fewer games are won.

## The fault it was meant to cure

In the [trial of armies in danger](rescue.md), 120 of 202 lost nations fell because of their debt. A leader is deposed when the debt is above one part in 500 of the nation's wealth, at most 20,000. The strategist
borrows most of that in the first turns. Each lost town lowers the limit, so one lost town can depose a leader at once, whether a bill is due or not.

## What was tried

The switches were in commit 637521c and are gone again:

- **Reserve**: debts stay so low that the nation could lose its one, two, three or five largest towns at once.
- **Dismissing early**: battalions go as soon as the debt eats into the reserve, not only before a bill that cannot be paid. It added nothing.
- **Steady tax**: the need for a high tax is judged by the income without it, so that the rate does not jump between 10% and 40%.

A reserve of three towns with steady tax was the best of eight variants in development: 78 nations lost against 96, in 180 pairs of games with six small nations. A reserve of five towns was worse than none.

## The deciding test

1,320 new games, eleven nations with 60 random numbers each. [The plan](https://github.com/diegoami/open_imperial_conquest_lab/blob/0d7f2af/experiments/openic2/finance.json) was fixed before the first game, and
[every game](https://github.com/diegoami/open_imperial_conquest_lab/tree/71373be/results/openic2/finance) is in the lab.

| | Won | Nation lost | by debt | by unpopularity | by conquest | Mean cities |
|---|---|---|---|---|---|---|
| As it was | 100 | 212 | 123 | 57 | 32 | 179.7 |
| Reserve of three, steady tax | 91 | 213 | 31 | 95 | 87 | 177.2 |

It had to win as many games, lose no more nations and hold as many cities. It did none of the three. The differences are small enough to be chance (cities −2.5, 99% range −13 to +8), so it is not shown to be
worse either. The gain in development came from choosing the best of eight.

## What it teaches

Of the 123 nations that fell to debt, 75 fell all the same with the reserve: 42 were conquered, 19 became unpopular and 14 still fell to debt. The debt is mostly how a losing war ends, not why it is lost.
