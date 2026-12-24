"""Checks that harness/m1.py notices mistakes: builds deliberately wrong copies of the port and expects each to fail.

  python3 harness/mutants.py --saves DIR ...

The folders must include saves made during a battle, or mistakes in the battle block go unnoticed.

The working tree is not changed; copies are built in a temporary folder.
"""
import argparse
import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
MUTANTS = [  # description, file, original text, wrong text
    ("random: multiplier", "DelphiRandom.cs", "0x08088405u", "0x08088404u"),
    ("random: signed limit", "DelphiRandom.cs", "(ulong)(uint)limit * seed) >> 32", "(ulong)((long)limit * seed)) >> 32"),
    ("data: forgotten copy", "GameFiles.cs", "            m.Copy(n + 0x446, n + 0x448, 2);\n", ""),
    ("save: news line lost", "GameFiles.cs", "I16(LastNews) + 1", "I16(LastNews)"),
    ("save: battle words swapped", "GameFiles.cs", "f.Block(BattleFlag, 1);\n        f.Block(BattleWords + 6, 2);",
     "f.Block(BattleWords + 6, 2);\n        f.Block(BattleFlag, 1);"),
    ("save: window size swapped", "GameFiles.cs", "m.SetI16(WindowHeight, window.Height);", "m.SetI16(WindowHeight, window.Width);"),
    ("save: selection kept", "GameFiles.cs", "        m.SetI16(SelectedFleet, -1);\n    }", "    }"),
    ("mercenaries: rounding", "NewGame.cs", "* 3 / 2", "* 3 / 2 + 1"),
    ("mercenaries: empty slot chance", "NewGame.cs", "Next(m, 6) < 5", "Next(m, 6) < 4"),
    ("mercenaries: quality ceiling", "NewGame.cs", "(short)9", "(short)10"),
    ("storms: week boundary", "NewGame.cs", "week <= 5", "week < 5"),
    ("storms: coast ignored", "NewGame.cs", "near is >= 20 and <= 99", "near is >= 21 and <= 99"),
    ("storms: fleets missed", "NewGame.cs", "* FleetBytes + FleetInStorm, 1);", "* FleetBytes + FleetInStorm, 0);"),
    ("storms: first code past the coast", "NewGame.cs", "near is >= 20 and <= 99", "near is >= 20 and <= 100"),
    ("storms: fleet at last code", "NewGame.cs", "here is >= 300 and <= 347", "here is >= 300 and <= 346"),
    ("storms: covered fleet", "NewGame.cs", " && m.I16(fleet + FleetCoveredCell) > -1", ""),
    ("new game: small screen", "NewGame.cs", "screenHeight < 600", "screenHeight <= 600"),
]


def run(mutant, saves):
    name, file, old, new = mutant
    with tempfile.TemporaryDirectory() as d:
        work = Path(d)
        shutil.copy(ROOT / "Directory.Build.props", work)
        shutil.copytree(ROOT / "src", work / "src", ignore=shutil.ignore_patterns("bin", "obj"))
        source = work / "src/OpenIC2.Engine" / file
        text = source.read_text(encoding="utf-8")
        if text.count(old) != 1:
            return name, f"STALE: text found {text.count(old)} times"
        source.write_text(text.replace(old, new), encoding="utf-8")
        build = subprocess.run(["dotnet", "build", "src/OpenIC2.Probe", "-c", "Release", "--nologo", "-v", "q",
                                "-nodeReuse:false", "-p:UseSharedCompilation=false"],
                               cwd=work, capture_output=True, text=True)
        if build.returncode:
            return name, "DOES NOT BUILD"
        check = subprocess.run([sys.executable, str(ROOT / "harness/m1.py"), "--jobs", "1", "--quick", "--limit", "20", "--probe",
                                str(work / "src/OpenIC2.Probe/bin/Release/net10.0/OpenIC2.Probe.dll"), "--saves", *saves],
                               capture_output=True, text=True)
        failed = [line[5:].split(":")[0] for line in check.stdout.splitlines() if line.startswith("FAIL")]
        return name, "caught by: " + ", ".join(failed) if check.returncode == 1 and failed else "MISSED"


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--saves", nargs="+", required=True)
    parser.add_argument("--only", default="", help="run mutants whose description contains this")
    a = parser.parse_args()
    with ThreadPoolExecutor(4) as pool:
        results = list(pool.map(lambda m: run(m, a.saves), [m for m in MUTANTS if a.only in m[0]]))
    for name, outcome in results:
        print(f"{name}: {outcome}")
    caught = sum(outcome.startswith("caught") for _, outcome in results)
    print(f"{caught}/{len(results)} caught")
    return caught != len(results)


if __name__ == "__main__":
    sys.exit(main())
