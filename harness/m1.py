"""Compares the port with the original program for milestone M1.

  python3 harness/m1.py [--saves DIR ...] [--probe DLL] [--limit N]

Prints counts only; file names and hashes of private saves are never printed. Exit 1 on any difference.
"""
import argparse
import hashlib
import json
import os
import random
import struct
import subprocess
import sys
import tempfile
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

from original import DATA_SHA256, END, START, Original, fill, private_file

ROOT = Path(__file__).resolve().parent.parent
PROBE = ROOT / "src/OpenIC2.Probe/bin/Release/net10.0/OpenIC2.Probe.dll"


def sha(data):
    return hashlib.sha256(data).hexdigest()


class Port:
    def __init__(self, dll):
        self.p = subprocess.Popen(["dotnet", str(dll)], stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True)

    def ask(self, **request):
        self.p.stdin.write(json.dumps(request) + "\n")
        self.p.stdin.flush()
        reply = self.p.stdout.readline()
        if not reply:
            raise RuntimeError("the port stopped")
        return json.loads(reply)

    def close(self):
        self.p.stdin.close()
        self.p.wait()


def counts(content):
    """Offsets of the bytes that decide the file's length: three counts and the battle flag."""
    word = lambda at: struct.unpack_from("<h", content, at)[0]
    armies = 0x15E00 + 0x2C5C
    fleets = armies + 2 + word(armies) * 0x290
    news = fleets + 2 + word(fleets) * 0x1A + 0x4940 + 50 * 0xC
    battle = news + 2 + (word(news) + 1) * 0x3D + 0x20 + 4 + 5 * 2 + 8
    return [armies, armies + 1, fleets, fleets + 1, news, news + 1, battle]


def crowded_sea(rng, centres):
    """Fleets, coasts and odd map codes around the storm centres, which the ordinary map hardly has."""
    words = [(0x4A0326, 100)]
    for i in range(100):
        cx, cy = rng.choice(centres)
        x, y = cx + rng.randrange(-8, 9), cy + rng.randrange(-8, 9)
        fleet = 0x49C26C + i * 0x1A
        words += [(fleet, x), (fleet + 2, y), (fleet + 8, rng.choice((0, 0, 0, -1))),
                  (0x45E870 + x * 0x118 + y * 2, rng.choice((299, 300, 315, 347, 348)))]
    for cx, cy in centres:
        for _ in range(6):
            words.append((0x45E870 + (cx + rng.randrange(-10, 11)) * 0x118 + (cy + rng.randrange(-10, 11)) * 2,
                          rng.choice((1, 2, 19, 20, 99, 100))))
    return words


def first_difference(port, request, state):
    with tempfile.TemporaryDirectory() as d:
        port.ask(**request, dump=f"{d}/state")
        other = Path(d, "state").read_bytes()
    return next((f"first at {START + i:#x}" for i in range(END - START) if state[i] != other[i]), "state equal")


def work(job):
    """One worker: its own emulator and its own port process. Returns {check: [cases, failures, example]}."""
    kind, dll, cases = job
    original, port, results = Original(), Port(dll), {}
    data_path = private_file("Imperial Conquest 2.dat", DATA_SHA256)
    data = data_path.read_bytes()

    def record(check, good, example=""):
        row = results.setdefault(check, [0, 0, ""])
        row[0] += 1
        if not good:
            row[1] += 1
            row[2] = row[2] or str(example)

    def game(check, content, path, pattern, window=None, words=()):
        request = dict(op="game", fill=pattern, file=str(path), words=words, **({"window": window} if window else {}))
        original.reset(fill(pattern))
        asked = original.load_game(content)
        loaded = original.state()
        original.poke_words(words)
        saved = original.save_game(window or asked)
        reply = port.ask(**request)
        good = (reply.get("window"), reply.get("loaded"), reply.get("saved"), reply.get("state")) == (
            asked, sha(loaded), sha(saved), sha(original.state()))
        record(check, good, reply.get("error") or first_difference(port, request, original.state()) if not good else "")
        return saved

    for case in cases:
        rng = random.Random(str((kind, case)))
        if kind == "random":
            seed, limits = rng.getrandbits(32), [rng.choice((1, 2, 6, 200, 32767, -5, 2**31 - 1)) for _ in range(200)]
            original.reset(fill(0), seed)
            values = [original.call(0x40284C, eax=n) for n in limits]
            reply = port.ask(op="random", fill=0, seed=seed, limits=limits)
            record("random numbers (200 draws)", (reply["values"], reply["state"]) == (values, sha(original.state())))
        elif kind == "data":
            original.reset(fill(case))
            original.load_data(data)
            request = dict(op="data", fill=case, file=str(data_path))
            good = port.ask(**request)["state"] == sha(original.state())
            record("data file", good, "" if good else first_difference(port, request, original.state()))
        elif kind == "new":
            seed, screen, top = rng.getrandbits(32), rng.choice((480, 599, 600, 768, 1080)), rng.choice((0, 0, 40))
            request = dict(op="new", fill=0, seed=seed, file=str(data_path), screen=screen, top=top)
            original.reset(fill(0), seed)
            original.load_data(data)
            original.screen, original.top = screen, top
            original.call(0x448AA4)
            good = port.ask(**request)["state"] == sha(original.state())
            record("new game", good, "" if good else first_difference(port, request, original.state()))
            season, week = case % 4, case // 4 % 6 * 2 + 1
            centres = [struct.unpack_from("<2h", original.state(), 0x479540 - START + i * 4) for i in range(20)]
            for check, words in (("mercenaries and storms", []), ("storms on a crowded sea", crowded_sea(rng, centres))):
                request = dict(op="new", fill=0, seed=seed, file=str(data_path), season=season, week=week, words=words)
                original.reset(fill(0), seed)
                original.load_data(data)
                original.poke_words(words + [(0x4A032E, season), (0x4A0330, week)])
                for address in (0x449130, 0x451304) * 2:
                    original.call(address)
                good = port.ask(**request)["state"] == sha(original.state())
                record(check, good, "" if good else first_difference(port, request, original.state()))
        elif kind == "saves":
            content = Path(case).read_bytes()
            saved = game("saved games", content, case, rng.randrange(256))
            record("saved games written back unchanged by the original", saved == content)
            record("... of which in battle", True) if original.state()[0x4A0B7C - START] else None
        elif kind == "odd":
            content = Path(case).read_bytes()
            with tempfile.NamedTemporaryFile(suffix=".tmp") as f:
                def variant(check, changed, window=None, pattern=None, words=()):
                    f.seek(0), f.truncate(), f.write(changed), f.flush()
                    game(check, changed, f.name, rng.randrange(256) if pattern is None else pattern, window, words)
                # Selected army and fleet, which saving clears.
                variant("window moved and units selected before saving", content,
                        [rng.randrange(-2000, 2000) for _ in range(4)], words=[(0x4A0328, 3), (0x4A032A, 4)])
                body, fixed = bytearray(content), counts(content)
                for i in rng.sample(range(len(body)), 5000) + list(range(fixed[-1] + 1, len(body))):
                    if i not in fixed:
                        body[i] = rng.randrange(256)
                variant("damaged contents", bytes(body))
                # From cleared memory: counts the file no longer supplies must not be the pattern's.
                variant("file cut short", content[:rng.randrange(len(content))], pattern=-1)
                variant("trailing bytes", content + b"extra")
    port.close()
    return results


def find_saves(folders):
    seen = {}
    for folder in folders:
        for path in sorted(Path(folder).rglob("*")):
            if path.suffix.lower() == ".sav" and path.is_file():
                seen.setdefault(sha(path.read_bytes()), str(path))
    return [seen[k] for k in sorted(seen)]


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--saves", nargs="*", default=[])
    parser.add_argument("--probe", default=PROBE)
    parser.add_argument("--limit", type=int, help="use at most this many saves")
    parser.add_argument("--jobs", type=int, default=min(4, os.cpu_count() or 1))
    parser.add_argument("--quick", action="store_true", help="fewer generated cases")
    a = parser.parse_args()
    saves = find_saves(a.saves)
    if a.limit and len(saves) > a.limit:
        saves = random.Random(1).sample(saves, a.limit)
    few = 8 if a.quick else 1
    plan = [("random", list(range(50 // few))), ("data", list(range(0, 256, 16 * few))), ("new", list(range(480 // few))),
            ("saves", saves), ("odd", random.Random(2).sample(saves, min(100, len(saves))))]
    jobs = [(kind, str(a.probe), cases[i::a.jobs]) for kind, cases in plan for i in range(a.jobs) if cases[i::a.jobs]]
    total = {}
    with ProcessPoolExecutor(a.jobs) as pool:
        for result in pool.map(work, jobs):
            for check, (cases, failures, example) in result.items():
                row = total.setdefault(check, [0, 0, ""])
                row[0] += cases
                row[1] += failures
                row[2] = row[2] or example
    for check, (cases, failures, example) in total.items():
        print(f"{'FAIL' if failures else 'ok  '} {check}: {cases - failures}/{cases}{'  ' + example if example else ''}")
    if not saves:
        print("note: no saved games given; use --saves")
    return any(row[1] for row in total.values())


if __name__ == "__main__":
    sys.exit(main())
