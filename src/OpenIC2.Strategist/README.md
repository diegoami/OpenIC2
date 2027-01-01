# The strategist

A program that leads one nation in the player's place, see [the trial](../../docs/strategist-trial.md) and [watching it](../../docs/watching.md).

- `Strategist.cs`, `Aims.cs`, `March.cs`, `Ferries.cs`, `Strikes.cs`, `Recruiters.cs`, `Reinforcements.cs`, `Geography.cs`, `FocusPlanning.cs` and `FocusForecast.cs` were copied on
  2026-12-26 from [Open Imperial Conquest](https://github.com/diegoami/imperial_conquest_2), folder `src/IC2.Strategist`, commit `68587947`. Apart from namespaces one thing was changed, marked with "OpenIC2:" in `March.cs`:
  an army that waits for recruits now gives way to a stronger enemy. Both projects have the same owner; here the files are under this project's licence. Issue and task numbers in their comments are that project's.
- `Focus.cs` follows Focus 2 and 3 of the same commit (`ImprovedComputerGeneral.cs` and `FocusV3.cs`), but tries its plans with OpenIC2's own rules.
- `Adaptive.cs` and `Specialize.cs` are from commit `e702d780` and only used in [a trial](../../docs/strategist-v5.md).
- `Council.cs` is OpenIC2's own. It weighs fleets, taxes, defence and mercenary pay in the situation at hand. See [the council](../../docs/council.md).
- `PlayerSeat.cs` is what the strategist sees and how it gives orders: only through what a player has, clicks on the map and the original's dialogs.
- `Autopilot.cs` puts them together. The window and the trial are its stages.

Trials that changed nothing in the program: [credit for lost towns](../../docs/finance.md), [taxes, mixes of troops and early defence](../../docs/army-mix.md), [guard](../../docs/guard.md) and
[finishing before the deadline](../../docs/speed.md). [Armies in danger](../../docs/rescue.md) did.
