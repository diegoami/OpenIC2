"""Replays whole turns that were recorded from the original program while it ran, and compares the port with every save.

  python3 harness/m5_recorded.py --recordings DIR --starts DIR

DIR of --recordings holds the unpacked archives of two private experiments; --starts holds the owner's selected saves. All of
them began with a known random seed, and nobody gave an order. In the "watched" games the computer led all sixteen nations for
150 rounds in one go, in a program changed for that; in the others a player only ended the turn. Nothing is set right on
the way: the port gets the first save and the seed. Each save is compared in full. Prints no save names. Exit 1 on any
difference.
"""
import argparse
import re
import sys
from pathlib import Path

from m1 import PROBE, Port
from original import DATA_SHA256, private_file

NATIONS, NATION_BYTES, FLEETS, FLEET_BYTES = 0x474670, 0x494, 0x49C26C, 0x1A
WINDOWS, SHOWN = range(0x46E, 0x48A), range(0x48A, 0x48C)


def games(recordings, starts):
    """Yields (group, start save, seed, watched, saves in order)."""
    number = lambda p: int(re.search(r"t(\d+)", p.name).group(1))
    for start in sorted(recordings.rglob("*observer*/original/t00-start.SAV")):
        yield "watched for 150 rounds", start, 12345, True, sorted(start.parent.glob("t*-a00.SAV"), key=number)
    first = next(starts.glob("run0-start-*.SAV"))
    for seed in (12345, 999):
        yield "one round from a player's turn", first, seed, False, [starts / f"det-AUTO0721-seed{seed}.SAV"]
    for folder in sorted(p for p in recordings.rglob("orig-v1/S*") if p.is_dir()):
        saves = sorted(folder.glob("plain-t*.SAV"), key=number)
        start = next((p for p in recordings.rglob("civ-sweep/S*") if p.stem.lower() == folder.name.lower()), None)
        if start and saves:
            yield "five rounds as each nation", start, 12345, False, saves


def allowed(address, route_gone):
    """What the port leaves to its caller, or does not keep as the original does: see docs/m5.md."""
    offset = address - NATIONS
    if 0 <= offset < 16 * NATION_BYTES:
        return offset % NATION_BYTES in WINDOWS or offset % NATION_BYTES in SHOWN
    offset = address - FLEETS
    return 0 <= offset < 100 * FLEET_BYTES and offset % FLEET_BYTES in (6, 7) and offset // FLEET_BYTES in route_gone


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--recordings", type=Path, required=True)
    parser.add_argument("--starts", type=Path, required=True)
    parser.add_argument("--probe", default=PROBE)
    a = parser.parse_args()
    port, data = Port(a.probe), private_file("Imperial Conquest 2.dat", DATA_SHA256)
    total = {}
    for group, start, seed, watched, saves in games(a.recordings, a.starts):
        words = [(NATIONS + n * NATION_BYTES + 0x490, 0) for n in range(16)] if watched else []
        reply = port.ask(op="recorded turns", fill=-1, data=str(data), file=str(start), seed=seed, words=words, watch=watched,
                         saves=[str(s) for s in saves])
        row = total.setdefault(group, [0, 0, 0, ""])
        row[0] += 1
        wrong = reply.get("error", "")
        for i, (addresses, gone) in enumerate(zip(reply.get("differences", []), reply.get("no route", []))):
            real = [x for x in addresses if not allowed(x, gone)]
            if real:
                wrong = f"save {i + 1} of {len(saves)} differs at {', '.join(hex(x) for x in real[:8])} ({len(real)} bytes)"
                break
            row[1] += 1
        row[2] += bool(wrong)
        row[3] = row[3] or wrong
    port.close()
    for group, (count, saves, failures, example) in total.items():
        print(f"{'FAIL' if failures else 'ok  '} recorded games {group}: {count - failures}/{count}, {saves} saves the same"
              f"{'  ' + example if example else ''}")
    return not total or any(row[2] for row in total.values())


if __name__ == "__main__":
    sys.exit(main())
