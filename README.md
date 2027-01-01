# OpenIC2

An open port of *Imperial Conquest 2* (1996). It plays as the original does, but for [some corrected faults](docs/m7.md), on modern systems, using the data,
sounds and saves from **your own copy** of the game. No original file is included here.

**It can be played on Windows and Linux.** Games of the computer and of a helped test player were run to every end the original has, but no person has played all
20 years yet. You need the original's files; how to start it is in
[Playing OpenIC2](docs/playing.md), and packages for Windows and Linux are among the
[releases](https://github.com/diegoami/OpenIC2/releases). The rules were compared with the original's own code step by step:
loading, saving and new games ([M1](docs/m1.md)), the end of a turn ([M2](docs/m2.md)), orders ([M3](docs/m3.md)), battles ([M4](docs/m4.md)) and
the computer nations ([M5](docs/m5.md)); then came the windows ([M6](docs/m6.md)) and options beyond the original ([M7](docs/m7.md)).
[The plan](docs/openic2-plan.md) lists what follows, and [the ledger](docs/ledger.csv) shows the state of each of the original's 444 game functions.

Not to be confused with [Open Imperial Conquest](https://github.com/diegoami/imperial_conquest_2), a modern remake with its own
data, campaigns and interface. OpenIC2 follows the original program instead of a written description of its rules.

## Play it

1. Download the package for Windows or Linux from the [releases](https://github.com/diegoami/OpenIC2/releases) and unpack it.
2. Have the original game in a folder of its own. Its version 1.01 calls itself freeware that may be copied; [where to look for it](docs/playing.md#getting-the-original), without
   any guarantee.
3. Start OpenIC2 and choose that folder. *File, New* begins a game, *Watch* shows one played by a program, and [*Two seats*](docs/two-seats.md) opens a campaign with two human players.

[Playing OpenIC2](docs/playing.md) has the details.

## Layout

| Path | Contents |
|---|---|
| `src/OpenIC2.Engine` | The ported game logic, with no window or graphics code |
| `src/OpenIC2.App` | The program: windows, maps, sounds and help |
| `src/OpenIC2.Original` | Reads windows, pictures and help from the player's copy of the original |
| `src/OpenIC2.AppCheck` | Plays the program at random without a screen, to find errors |
| `src/OpenIC2.Probe` | A command-line program that runs engine functions for the harness |
| `src/OpenIC2.Balance` | Measures what the optional fixes do to the balance of the game |
| `src/OpenIC2.Strategist` | A program that plays a nation, to [watch](docs/watching.md) |
| `src/OpenIC2.Trial` | Lets it play many games, see [the trial](docs/strategist-trial.md): it can win under the original's rules; not part of the program |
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

`./package.sh` builds the packages for players. A tag such as `v0.1.0` makes GitHub build and publish them as a test version.

## Licence

OpenIC2's own code is free software under the [GNU General Public License](LICENSE), version 3 or later. This does not cover *Imperial Conquest 2*, whose files are not in
this repository, nor the libraries and the font listed in [licences](licences/README.txt).
