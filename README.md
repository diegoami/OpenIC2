# OpenIC2

An open port of *Imperial Conquest 2* (1996). It aims to play exactly as the original does, on modern systems, using the data,
sounds and saves from **your own copy** of the game. No original file is included here.

**Early days: there is nothing to play yet.** So far it loads the game's data, sets up a new game
and reads and writes saved games ([M1](docs/m1.md)), runs the rules at the end of a turn ([M2](docs/m2.md)),
carries out all orders, on the map and in dialogs ([M3](docs/m3.md)), fights battles ([M4](docs/m4.md)),
and plays the computer nations ([M5](docs/m5.md)). That is all of the game's rules; windows, maps and
sounds are next. [The plan](docs/openic2-plan.md) lists what follows, and
[the ledger](docs/ledger.csv) shows the state of each of the original's 444 game functions.

Not to be confused with [Open Imperial Conquest](https://github.com/diegoami/imperial_conquest_2), a modern remake with its own
data, campaigns and interface. OpenIC2 follows the original program instead of a written description of its rules.

## Layout

| Path | Contents |
|---|---|
| `src/OpenIC2.Engine` | The ported game logic, with no window or graphics code |
| `src/OpenIC2.Probe` | A command-line program that runs engine functions for the harness |
| `harness` | Runs the original's own functions in a CPU emulator and compares results |
| `tests` | Tests on invented data |
| `docs/plan.md`, `sources.json`, `check_sources.py` | The evidence plan and index this project started from |

## Checks

These need the .NET 10 SDK and Python 3.10 or later, and no original files:

```sh
python3 check_sources.py
python3 -m unittest discover -s tests -v
dotnet test OpenIC2.slnx -c Release
```

Comparing with the original needs private inputs; see the milestone reports, starting with [docs/m1.md](docs/m1.md).
