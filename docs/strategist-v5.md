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
