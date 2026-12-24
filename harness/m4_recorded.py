"""Replays battles that were recorded from the original program while it ran, and compares the port with every save.

  python3 harness/m4_recorded.py --battles DIR [--limit N]

DIR is the battles/ folder of the private test fixtures. The recordings come from the running game and not from this
harness: a save at the end of each turn and one after the battle, and for most battles a log of every random draw. Each
save is compared in full, not only its battle. Prints no save names. Exit 1 on any difference.
"""
import argparse
import csv
import re
import sys
from collections import Counter
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

from m1 import PROBE, Port
from original import DATA_SHA256, private_file

NATIONS, NATION_BYTES = 0x474670, 0x494
# Where a nation's windows go. A battle moves the information window, which the port leaves to its caller; loading a game in
# the running program can move others too.
INFORMATION_WINDOW, WINDOWS = range(0x47E, 0x486), range(0x46E, 0x486)
FIGHT = "0x4393ec"                          # the log's mark for the start of a turn's attacks


def series(folder):
    """Yields (group, start save, seed, saves of the turns, save after the battle or None, draw log or None)."""
    def turns(directory, name):
        return sorted(p for p in (folder / directory).glob(f"{name}_BATTLE*.SAV") if re.search(r"_BATTLE\d+\.SAV$", p.name))

    mixed = next((folder / "starts").glob("FLD-RG_*.SAV"))
    for after in sorted((folder / "hook").glob("*_r5_hook_post.SAV")):
        name = after.name[:-len("_post.SAV")]
        cell, seed = re.fullmatch(r"(.+)_s(\d+)_r5_hook", name).groups()
        yield "with a log", mixed if cell == "mix-rg" else folder / f"starts/{cell}_start.SAV", int(seed), turns("hook", name), after, \
            folder / f"hook/hooklog-{name}.csv"
    for name, seed in (("gate2_a", 1), ("gate2_s2a", 2)):
        yield "without a log", mixed, seed, turns("probe", name), folder / f"probe/{name}_post.SAV", None
    for seed in (1, 2, 3):
        name = f"hi-hi-one_s{seed}_r1"
        yield "without a log", folder / "starts/hi-hi-one_start.SAV", seed, turns("hi-hi-one", name), folder / f"hi-hi-one/{name}_post.SAV", None
    yield "resumed from a save", folder / "probe/gate2_a_BATTLE05.SAV", 1, turns("probe", "resume05_gate2_a_r1"), None, None
    for start in sorted((folder / "crafted").glob("CRAFT_*.SAV")):
        name = "b3_" + start.stem[len("CRAFT_"):]
        yield "resumed from an altered save", start, 1, turns("crafted", name), folder / f"crafted/{name}_post.SAV", None


def allowed(address, resumed):
    """The window places in the nations' records, which the original changes and the port does not."""
    offset = address - NATIONS
    return 0 <= offset < 16 * NATION_BYTES and offset % NATION_BYTES in (WINDOWS if resumed else INFORMATION_WINDOW)


def compare(port, data_path, case):
    group, start, seed, turns, after, log = case
    if not turns:
        return group, 0, 0, "no saves of its turns"
    reply = port.ask(op="recorded battle", fill=-1, data=str(data_path), file=str(start), seed=seed, turns=[str(t) for t in turns],
                     after=str(after) if after else None)
    if "error" in reply:
        return group, 0, 0, reply["error"]
    differences, seeds = reply["differences"], reply["seeds"]
    for i, addresses in enumerate(differences):
        wrong = [a for a in addresses if not allowed(a, "resumed" in group)]
        if wrong:
            return group, i, 0, f"save {i + 1} of {len(differences)} differs at {', '.join(hex(a) for a in wrong[:8])} ({len(wrong)} bytes)"
    if len(seeds) != len(turns) + 1:
        return group, len(differences), 0, "the battle goes on after the last save"
    draws = 0
    if log:
        with open(log, newline="") as f:
            rows = list(csv.DictReader(f))
        draws = sum(r["kind"] == "random" for r in rows)
        marks = [int(r["seed_before"]) for r in rows if r["kind"] == "marker" and r["site"] == FIGHT]
        last = [r for r in rows if r["kind"] == "random"][-1]
        # An offer of peace restarts the generator after the last draw of the log.
        end = next((None for r in rows if r["kind"] == "reseed"), int(last["seed_after"]))
        if marks != seeds[:-1]:
            return group, len(differences), 0, "the random draws differ"
        if end is not None and end != seeds[-1]:
            return group, len(differences), 0, "the random draws after the battle differ"
    return group, len(differences), draws, ""


def work(job):
    dll, cases = job
    port, data_path = Port(dll), private_file("Imperial Conquest 2.dat", DATA_SHA256)
    results = [compare(port, data_path, case) for case in cases]
    port.close()
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--battles", type=Path, required=True)
    parser.add_argument("--probe", default=PROBE)
    parser.add_argument("--limit", type=int, default=10000, help="use at most this many battles")
    parser.add_argument("--jobs", type=int, default=4)
    a = parser.parse_args()
    cases = list(series(a.battles))[:a.limit]
    with ProcessPoolExecutor(a.jobs) as pool:
        results = [r for part in pool.map(work, [(str(a.probe), cases[i::a.jobs]) for i in range(a.jobs)]) for r in part]
    failures = Counter(group for group, *_, wrong in results if wrong)
    for group in dict.fromkeys(case[0] for case in cases):
        rows = [r for r in results if r[0] == group]
        example = next((r[3] for r in rows if r[3]), "")
        print(f"{'FAIL' if failures[group] else 'ok  '} recorded battles {group}: {len(rows) - failures[group]}/{len(rows)}, "
              f"{sum(r[1] for r in rows)} saves the same, {sum(r[2] for r in rows)} random draws{'  ' + example if example else ''}")
    return bool(failures) or not cases


if __name__ == "__main__":
    sys.exit(main())
