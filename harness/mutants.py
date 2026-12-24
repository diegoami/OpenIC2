"""Checks that harness/m1.py, m2.py and m3.py notice mistakes: builds deliberately wrong copies of the port and expects each to fail.

  python3 harness/mutants.py --saves DIR ...

The folders must include saves made during a battle, or mistakes in the battle block go unnoticed.

Build the solution in Release first. The working tree is not changed; copies are built in a temporary folder.
"""
import argparse
import os
import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

os.environ.setdefault("DOTNET_CLI_TELEMETRY_OPTOUT", "1")
ROOT = Path(__file__).resolve().parent.parent
PROBE = ROOT / "src/OpenIC2.Probe/bin/Release/net10.0"
M1 = [  # description, file, original text, wrong text
    ("random: multiplier", "DelphiRandom.cs", "0x08088405u", "0x08088404u"),
    ("random: signed limit", "DelphiRandom.cs", "(ulong)(uint)limit * seed) >> 32", "(ulong)((long)limit * seed)) >> 32"),
    ("data: forgotten copy", "GameFiles.cs", "            m.Copy(n + 0x446, n + 0x448, 2);\n", ""),
    ("save: news line lost", "GameFiles.cs", "I16(LastNews) + 1", "I16(LastNews)"),
    ("save: battle words swapped", "GameFiles.cs", "f.Block(BattleFlag, 1);\n        f.Block(BattleWords + 6, 2);",
     "f.Block(BattleWords + 6, 2);\n        f.Block(BattleFlag, 1);"),
    ("save: window size swapped", "GameFiles.cs", "m.SetI16(WindowHeight, window.Height);", "m.SetI16(WindowHeight, window.Width);"),
    ("save: selection kept", "GameFiles.cs", "        m.SetI16(SelectedFleet, -1);\n    }", "    }"),
    ("mercenaries: rounding", "Game.New.cs", "* 3 / 2", "* 3 / 2 + 1"),
    ("mercenaries: empty slot chance", "Game.New.cs", "Random(6) < 5", "Random(6) < 4"),
    ("mercenaries: quality ceiling", "Game.New.cs", "(short)9", "(short)10"),
    ("storms: week boundary", "Game.New.cs", "week <= 5", "week < 5"),
    ("storms: coast ignored", "Game.New.cs", "is >= 20 and <= 99) return", "is >= 21 and <= 99) return"),
    ("storms: fleets missed", "Game.New.cs", "Fleet.At(FindFleet(x, y)) + Fleet.Cell, 1);", "Fleet.At(FindFleet(x, y)) + Fleet.Cell, 0);"),
    ("storms: first code past the coast", "Game.New.cs", "is >= 20 and <= 99) return", "is >= 20 and <= 100) return"),
    ("storms: fleet at last code", "Game.New.cs", "here is >= 300 and <= 347", "here is >= 300 and <= 346"),
    ("storms: lost fleet", "Game.Units.cs", " && m.I16(Fleet.At(f) + Fleet.Owner) > -1) return f;", ") return f;"),
    ("new game: small screen", "Game.New.cs", "screenHeight < 600", "screenHeight <= 600"),
]
M2 = [
    ("week: length of the season", "Game.Week.cs", "+ 2) % 12", "+ 2) % 14"),
    ("week: year changes in spring", "Game.Week.cs", "if (m.I16(Season) == 0) Add16(Year, -1);", "if (m.I16(Season) == 1) Add16(Year, -1);"),
    ("week: recruits wait", "Game.Week.cs", "(short)24, ", "(short)26, "),
    ("city: harvest", "Game.Week.cs", "Forage - 40", "Forage - 41"),
    ("city: harvest under siege", "Game.Week.cs", "harvest = Math.Min(harvest, (short)0);", "harvest = 0;"),
    ("city: siege of building work", "Game.Week.cs", "m.SetI16(fort, m.I16(fort) % 100);", "m.SetI16(fort, m.I16(fort) / 100);"),
    ("city: building order", "Game.Week.cs", "if (m.I16(fort) <= 100) return;", "if (m.I16(fort) < 100) return;"),
    ("army: food aboard", "Game.Week.cs", "troops / 200)", "troops / 201)"),
    ("army: hunger limit", "Game.Week.cs", "if (fed < 10)", "if (fed <= 10)"),
    ("army: morale floor", "Game.Week.cs", "(short)51", "(short)50"),
    ("fleet: winter", "Game.Week.cs", "Math.Min((short)5, (short)(wear * 2))", "Math.Min((short)6, (short)(wear * 2))"),
    ("fleet: shelter", "Game.Week.cs", "> -1) wear /= 2;", "> 0) wear /= 2;"),
    ("fleet: draws", "Game.Week.cs", "&& Random(20) == 0) wear = 30", "&& Random(21) == 0) wear = 30"),
    ("fleet: moves when worn", "Game.Week.cs", ") / 4));", ") / 5));"),
    ("fleet: launch in closed sea", "Game.Units.cs", "x > 213 && y > 98", "x > 213 && y > 99"),
    ("fleet: army lost with it", "Game.Units.cs", "i <= lost", "i < lost"),
    ("army: small units", "Game.Units.cs", "label == 0 ? 10 : 5", "label == 0 ? 10 : 6"),
    ("season: mercenary pay", "Game.Season.cs", "else if (m.I16(army + Army.Money) > 0)", "else if (m.I16(army + Army.Money) >= 0)"),
    ("season: original relations bug fixed", "Game.Season.cs", "other < 8", "other < 16"),
    ("season: taxes", "Game.Season.cs", "taxBase / 4", "taxBase / 5"),
    ("season: trade", "Game.Season.cs", "Relation.Trade or Relation.Alliance", "Relation.Trade"),
    ("season: leader deposed", "Game.Season.cs", "< 400 ||", "<= 400 ||"),
    ("unrest: distance", "Game.Cities.cs", "< 10\n", "<= 10\n"),
    ("unrest: neighbours", "Game.Cities.cs", ">> owner & 1) == 0 || ", ">> owner & 1) != 0 || "),
    ("defection: loyalty", "Game.Cities.cs", "(short)65", "(short)66"),
    ("defection: list order", "Game.Cities.cs", "))) < 0) position = i;", "))) > 0) position = i;"),
    ("defection: fleets of a fallen nation", "Game.Cities.cs", "if (m.I16(fleet + Fleet.Countdown) == -1) RemoveFleet(f);", "if (m.I16(fleet + Fleet.Countdown) < 100) RemoveFleet(f);"),
    ("revival: number of cities", "Game.Cities.cs", "rising <= 7", "rising <= 6"),
    ("revival: capital", "Game.Cities.cs", "strength > best", "strength >= best"),
    ("relations: ally's wars", "Game.Nations.cs", "relation == Relation.Alliance ? Relation.War : Relation.Alliance", "Relation.Alliance"),
    ("relations: capitals", "Game.Nations.cs", "relation == Relation.War && human", "human"),
    ("leader: same name again", "Game.Nations.cs", "while (CompareStrings(name, n + Nation.Leader) == 0);", "while (false);"),
    ("news: full page", "Game.cs", "m.I16(LastNews) == NewsCapacity - 1", "m.I16(LastNews) == NewsCapacity"),
]
M3 = [
    ("walk: detours", "Game.Moves.cs", "second >= first ? one : two", "second > first ? one : two"),
    ("walk: steep lines", "Game.Moves.cs", "if (line.Steep) (one, two) = (two, one);", ""),
    ("walk: first row", "Game.Moves.cs", "y is <= 0 or", "y is < 0 or"),
    ("walk: computer's last moves", "Game.Moves.cs", "> m.I16(army + Army.Moves)) m.SetI16(army + Army.Moves, 0);", "> m.I16(army + Army.Moves)) { }"),
    ("sail: army aboard", "Game.Moves.cs", "            m.SetI16(army + Army.Y, y);\n        }", "        }"),
    ("supply: price", "Game.Moves.cs", "int price = amount / 5;", "int price = (amount + 1) / 5;"),
    ("supply: purse", "Game.Moves.cs", "> 1000)", "> 1001)"),
    ("embark: room", "Game.Moves.cs", "Fleet.Ships) * 500;", "Fleet.Ships) * 501;"),
    ("embark: a third stays", "Game.Moves.cs", "Add16(army + goods, -(m.I16(army + goods) / 3));", ""),
    ("land: free place", "Game.Moves.cs", "(x, y) = FindNear(x, y, land: true);", "(x, y) = FindNear(x, y, land: false);"),
    ("siege: archers", "Game.Attacks.cs", "UnitType.Archers ? 3 : 1", "UnitType.Archers ? 2 : 1"),
    ("siege: own people", "Game.Attacks.cs", "defence = defence * 9 / 10;", "defence = defence * 8 / 10;"),
    ("siege: least damage", "Game.Attacks.cs", "value * 19 / 20 + 1", "value * 19 / 20"),
    ("siege: losses", "Game.Attacks.cs", "Math.Min((short)15,", "Math.Min((short)16,"),
    ("capture: neighbours", "Game.Attacks.cs", ">= 10) continue;", ">= 9) continue;"),
    ("capture: neighbours' unity", "Game.Attacks.cs", "< 650 &&", "< 600 &&"),
    ("capture: capital moves", "Game.Attacks.cs", "Nation.Cities) > 6 &&", "Nation.Cities) > 5 &&"),
    ("capture: last cities", "Game.Attacks.cs", "Nation.Cities) < 6)", "Nation.Cities) < 5)"),
    ("capital: distance", "Game.Attacks.cs", "distance <= 10", "distance < 10"),
    ("conquest: treasury", "Game.Attacks.cs", "if (m.I32(loser + Nation.Treasury) > 0) Add32", "Add32"),
    ("conquest: neighbours", "Game.Attacks.cs", "            SetNeighbour(n, conqueror);\n", ""),
    ("conquest: old capital's sign", "Game.Attacks.cs", "        DrawCity(capital);\n", ""),
    ("battle: loser's supplies", "Game.Attacks.cs", "Math.Min(m.I16(attacker + Army.Supplies), (short)(troops / 100))", "m.I16(attacker + Army.Supplies)"),
    ("battle: experience", "Game.Attacks.cs", "Math.Max((short)6,", "Math.Max((short)5,"),
    ("battle: peace afterwards", "Game.Attacks.cs", "Nation.Cities) > 7)", "Nation.Cities) > 8)"),
    ("peace: random restart", "Game.Attacks.cs", "m.SetI32(RandomSeed, winner + loser);", ""),
    ("peace: allies", "Game.Attacks.cs", "if (AreNeighbours(ally, enemy) ||", "if (AreNeighbours(enemy, ally) ||"),
    ("sea fight: tie", "Game.Attacks.cs", "= defence < attack ? (a, d, attack", "= defence <= attack ? (a, d, attack"),
    ("click: right button", "Game.Orders.cs", "        if (rightButton)\n", "        if (!rightButton)\n"),
    ("click: boarding limit", "Game.Orders.cs", "/ 500 > m.I16", "/ 500 >= m.I16"),
    ("click: docked fleet", "Game.Orders.cs", "CityOfNationNextTo(owner, x, y) >= 0", "CityOfNationNextTo(owner, x, y) > 400"),
    ("join: troops", "Game.Orders.cs", "> 100000)", "> 90000)"),
    ("disband: goods", "Game.Orders.cs", "Add16(City.At(city) + City.Supplies, m.I16(army + Army.Supplies));", ""),
]


def run(mutant, saves):
    name, file, old, new = mutant
    with tempfile.TemporaryDirectory() as d:
        work = Path(d)
        shutil.copy(ROOT / "Directory.Build.props", work)
        shutil.copytree(ROOT / "src/OpenIC2.Engine", work / "engine", ignore=shutil.ignore_patterns("bin", "obj"))
        shutil.copytree(PROBE, work / "probe")
        source = work / "engine" / file
        text = source.read_text(encoding="utf-8")
        if text.count(old) != 1:
            return name, f"STALE: text found {text.count(old)} times"
        source.write_text(text.replace(old, new), encoding="utf-8")
        build = subprocess.run(["dotnet", "build", "engine/OpenIC2.Engine.csproj", "-c", "Release", "--nologo", "-v", "q",
                                "-o", str(work / "out")], cwd=work, capture_output=True, text=True)
        if build.returncode:
            return name, "DOES NOT BUILD"
        shutil.copy(work / "out/OpenIC2.Engine.dll", work / "probe")
        script = "m1.py" if mutant in M1 else "m2.py" if mutant in M2 else "m3.py"
        options = ["--fail-fast", "--games", "440"] if mutant in M3 else ["--quick", "--limit", "20"] if mutant in M1 else [
            "--fail-fast", "--limit", "20", "--turns", "2", "--stress", "400"]
        check = subprocess.run([sys.executable, str(ROOT / "harness" / script), "--jobs", "1",
                                *options, "--probe", str(work / "probe/OpenIC2.Probe.dll"), "--saves", *saves],
                               capture_output=True, text=True)
        failed = [line[5:].split(":")[0] for line in check.stdout.splitlines() if line.startswith("FAIL")]
        return name, "caught by: " + ", ".join(failed) if check.returncode == 1 and failed else "MISSED"


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--saves", nargs="+", required=True)
    parser.add_argument("--milestone", type=int, choices=(1, 2, 3), help="only the mistakes in one milestone's rules")
    parser.add_argument("--only", default="", help="run mutants whose description contains this")
    a = parser.parse_args()
    with ThreadPoolExecutor(4) as pool:
        results = list(pool.map(lambda m: run(m, a.saves), [m for m in ([M1, M2, M3][a.milestone - 1] if a.milestone else M1 + M2 + M3) if a.only in m[0]]))
    for name, outcome in results:
        print(f"{name}: {outcome}")
    caught = sum(outcome.startswith("caught") for _, outcome in results)
    print(f"{caught}/{len(results)} caught")
    return caught != len(results)


if __name__ == "__main__":
    sys.exit(main())
