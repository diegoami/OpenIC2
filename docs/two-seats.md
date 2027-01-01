# Two-seat campaigns

Open **Two seats** in the game and choose **Dacia and Thracia**, **Galatia and Bithynia**, or **Illyria and Greece**. Each preset starts a new campaign from your game data with two human seats. Play whichever nation the title shows. Ending its turn advances the game until the next human turn or battle. If a leader loses their seat, the game hands that nation to the computer and the other player can continue.

Dacia and Thracia, and Galatia and Bithynia, already share alliances in the standard campaign data. Illyria and Greece start the preset with a prepared alliance. Illyria normally starts at peace with Greece and can propose an alliance through Politics. In the solo Illyria Watch campaign, the Survival strategist forms that alliance on its first turn.

**Two seats → Joint alliance** starts these campaigns with the joint rule enabled:

- Galatia and Bithynia, seed 171
- Illyria and Greece, seed 157
- Dacia and Thracia, seed 165 or 171

For the standard presets, **Two seats → Keep alliance and share war declarations** enables the same rule for future starts. The rule binds the two seats while both players still lead them. The pair shares opening wars and any new declarations of war, including wars brought in by other alliances. Either seat may still accept a separate peace with a third nation. That peace ends its own war and leaves the pact with the other seat in force. A saved OpenIC2 campaign remembers the chosen rule.

The standard presets use fixed opening seeds. Dacia and Galatia use seed 165, and Illyria uses seed 157. Each seat has its own army, treasury, and victory condition.

## Lab trials

From the repository root with your own local game data in `OPENIC2_DATA`:

```sh
dotnet run --project src/OpenIC2.Trial -c Release -- "$OPENIC2_DATA" --scenario dacia-thracia --seeds 165 --fixes all --planning conservative --arm survival --verify
```

Add `--joint-alliance` to enable the same rule in the trial. The other scenario IDs are `galatia-bithynia` and `illyria-greece`. The trial runs an independent strategist for each seat. Human battles use the map and computer-only battles use strength. With `--verify`, a second game replays both players' orders, tactical clicks, and answers and compares the state after the opening and every seat turn. Results give the holdings at each seat's own finish and its peak while controlled.
