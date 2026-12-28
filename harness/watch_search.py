"""Search for the games that the menu Watch lists, and write src/OpenIC2.App/WatchedGames.cs.

Every nation plays random numbers 101 to 130 in the three ways of docs/strategist-v5.md, with all fixes. Needed after every change to the strategist, the engine or the fixes,
because the same number then gives another game. With four processors it takes about an hour and a half; it goes on where it stopped.

    dotnet build src/OpenIC2.Trial -c Release -o local/trial
    python3 harness/watch_search.py --data "/path/to/Imperial Conquest 2.dat" --out docs/strategist-search-VERSION.tsv

Then build src/OpenIC2.AppCheck and play the list in the window: OpenIC2.AppCheck ORIGINAL --watch --first N --games 1, for N from 0 to 31.
"""
import argparse, collections, concurrent.futures, csv, os, re, subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
NATIONS = "rome carthage seleucid ptolemaic macedonia numidia gaul greece celtiberia illyria dacia bithynia galatia armenia media thracia".split()
WAYS = {"standard": ("Standard", ["--planning", "standard"]), "conservative": ("Careful", ["--planning", "conservative"]), "purse": ("Paying", ["--arm", "purse"])}
PAYING = ("ptolemaic", "seleucid", "carthage")
LINE = re.compile(r"(\w+) (\d+) \S+ (\w+) turn (\d+) cities (\d+) peak (\d+)")


def play(cell, a):
    nation, seed, way = cell
    done = a.work / f"{nation}-{seed}-{way}.txt"
    if done.exists():
        return
    env = dict(os.environ, DOTNET_gcConcurrent="0", DOTNET_GCgen0size="0x4000000", DOTNET_TieredPGO="0")
    r = subprocess.run(["dotnet", str(a.trial), a.data, "--nations", nation, "--seeds", str(seed), "--fixes", "all", *WAYS[way][1], "--verify"], capture_output=True, text=True,
                       timeout=900, env=env)
    if r.returncode or not LINE.match(r.stdout):
        raise RuntimeError(f"{cell}: {r.stderr[-800:]}")
    if " WON " in r.stdout and "the same in all" not in r.stdout:
        raise RuntimeError(f"{cell}: the victory does not play again the same")
    part = done.with_suffix(".part")
    part.write_text(r.stdout)
    part.rename(done)


def write_list(rows):
    games = collections.defaultdict(list)
    for r in rows:
        turn, cities, peak = int(r["turn"]), int(r["cities"]), int(r["peak"])
        rank = (0, turn) if r["result"] == "WON" else (1, -cities) if r["result"] == "time" else (2, -peak, -turn)
        games[r["nation"]].append((rank, int(r["seed"]), list(WAYS).index(r["planning"]), turn, cities, peak, r["result"]))
    lines, usual = [], []
    for i, nation in enumerate(NATIONS):
        best = {}
        for g in sorted(games[nation]):
            best.setdefault(g[1], g)            # one game for each random number
        for _, seed, way, turn, cities, peak, _ in list(best.values())[:2]:
            lines.append(f"        new({i}, {seed}, Style.{list(WAYS.values())[way][0]}, {turn}, {cities}, {peak}),\n")
        score = lambda way: (sum(g[6] == "WON" for g in games[nation] if g[2] == way), sum(g[4] for g in games[nation] if g[2] == way))
        usual.append(f"        Style.{'Paying' if nation in PAYING else 'Careful' if score(1) > score(0) else 'Standard'},    // {nation.capitalize()}\n")
    target = ROOT / "src/OpenIC2.App/WatchedGames.cs"
    head, rest = target.read_text().split("    [\n", 1)
    middle = rest[rest.index("    ];"):].split("    [\n", 1)
    target.write_text(head + "    [\n" + "".join(lines) + middle[0] + "    [\n" + "".join(usual) + middle[1][middle[1].index("    ];"):])


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--data", required=True)
    p.add_argument("--out", type=Path, required=True)
    p.add_argument("--trial", type=Path, default=ROOT / "local/trial/OpenIC2.Trial.dll")
    p.add_argument("--work", type=Path, default=ROOT / "local/watch-search")
    p.add_argument("--jobs", type=int, default=4)
    a = p.parse_args()
    a.work.mkdir(parents=True, exist_ok=True)
    cells = [(n, s, w) for s in range(101, 131) for n in NATIONS for w in WAYS]
    with concurrent.futures.ThreadPoolExecutor(a.jobs) as pool:
        list(pool.map(lambda c: play(c, a), cells))
    rows = []
    for n, s, w in sorted(cells, key=lambda c: f"{c[0]}-{c[1]}-{c[2]}"):
        m = LINE.match((a.work / f"{n}-{s}-{w}.txt").read_text())
        rows.append(dict(nation=n, seed=s, planning=w, result=m[3], turn=m[4], cities=m[5], peak=m[6]))
    with open(a.out, "w", newline="") as f:
        t = csv.DictWriter(f, rows[0].keys(), delimiter="\t", lineterminator="\n")
        t.writeheader()
        t.writerows(rows)
    write_list(rows)
    print(collections.Counter(r["result"] for r in rows))


if __name__ == "__main__":
    main()
