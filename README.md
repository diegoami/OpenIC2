# OpenIC2

An open port of *Imperial Conquest 2* (1996). It aims to play exactly as the original does, on modern systems, using the data,
sounds and saves from **your own copy** of the game. No original file is included here.

**It can be played, but no person has finished a game with it yet.** You need the original's files; how to build and start it is in
[the report on M6](docs/m6.md). The rules were compared with the original's own code step by step: loading, saving and new games
([M1](docs/m1.md)), the end of a turn ([M2](docs/m2.md)), orders ([M3](docs/m3.md)), battles ([M4](docs/m4.md)) and
the computer nations ([M5](docs/m5.md)). [The plan](docs/openic2-plan.md) lists what follows, and
[the ledger](docs/ledger.csv) shows the state of each of the original's 444 game functions.

Not to be confused with [Open Imperial Conquest](https://github.com/diegoami/imperial_conquest_2), a modern remake with its own
data, campaigns and interface. OpenIC2 follows the original program instead of a written description of its rules.

## Layout

| Path | Contents |
|---|---|
| `src/OpenIC2.Engine` | The ported game logic, with no window or graphics code |
| `src/OpenIC2.App` | The program: windows, maps, sounds and help |
| `src/OpenIC2.Original` | Reads windows, pictures and help from the player's copy of the original |
| `src/OpenIC2.AppCheck` | Plays the program at random without a screen, to find errors |
| `src/OpenIC2.Probe` | A command-line program that runs engine functions for the harness |
| `harness` | Runs the original's own functions in a CPU emulator and compares results |
| `tests` | Tests on invented data |
| `docs/plan.md`, `sources.json`, `check_sources.py` | The evidence plan and index this project started from |

## Checks

These need the .NET 10 SDK and Python 3.10 or later, and no original files:

```sh
export AVALONIA_TELEMETRY_OPTOUT=1   # or the window library's build tools report to their maker
python3 check_sources.py
python3 -m unittest discover -s tests -v
dotnet test OpenIC2.slnx -c Release
```

Comparing with the original needs private inputs; see the milestone reports, starting with [docs/m1.md](docs/m1.md).
