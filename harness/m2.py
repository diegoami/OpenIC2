"""Compares the port with the original program for milestone M2, the end of a turn.

  python3 harness/m2.py --saves DIR ... [--turns N] [--stress N] [--coverage]

Each save is played forward by the original's own code and by the port, with no orders in between, and the whole state is
compared after every turn. The stressed games add rebellions, wrecks, unpaid mercenaries and the like. --coverage lists
the original's instructions that no case reached (needs capstone; it watches a quarter of the cases). Prints no save names. Exit 1 on any difference.
"""
import argparse
import os
import random
import struct
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

from m1 import PROBE, Port, find_saves, first_difference, sha
from original import DATA_SHA256, SEED, Original, fill, private_file

END_TURN, SET_RELATION = 0x4514EC, 0x449B40
FUNCTIONS = (0x4514EC, 0x451B40, 0x4497CC, 0x449920, 0x449970, 0x4494E4, 0x4498D8, 0x44939C, 0x4496BC, 0x44A050, 0x44A878,
             0x44A698, 0x44A66C, 0x44A80C, 0x44AB90, 0x44AC3C, 0x44AD38, 0x44AE20, 0x44B4F8, 0x4498B0, 0x4499EC, 0x44B8D0,
             0x44C204, 0x449018, 0x44BED8, 0x44B8F4, 0x44A794, 0x44A610, 0x44C360, 0x44A98C, 0x44C8F0, 0x449B40, 0x449A44,
             0x449240, 0x451304, 0x4511BC, 0x449130)
CITY, ARMY, FLEET, NATION = (0x479590, 0x22), (0x47C1EC, 0x290), (0x49C26C, 0x1A), (0x474670, 0x494)


class State:
    """Reads a loaded game and collects changes to it, as [address, word] pairs."""

    def __init__(self, image, start):
        self.image, self.start, self.words = bytearray(image), start, []

    def get(self, table, index, field):
        return struct.unpack_from("<h", self.image, table[0] + index * table[1] + field - self.start)[0]

    def word(self, address, value=None):
        if value is None:
            return struct.unpack_from("<h", self.image, address - self.start)[0]
        value = (value + 32768) % 65536 - 32768
        struct.pack_into("<h", self.image, address - self.start, value)
        self.words.append((address, value))

    def set(self, table, index, field, value):
        self.word(table[0] + index * table[1] + field, value)

    def set32(self, table, index, field, value):
        self.set(table, index, field, value & 0xFFFF)
        self.set(table, index, field + 2, value >> 16)

    def cities(self, nation):
        return [self.get(NATION, nation, 0x48 + i * 2) for i in range(self.get(NATION, nation, 0x446))]

    def give(self, city, to):
        """Changes a city's owner, keeping both nations' lists in name order."""
        owner = self.get(CITY, city, 0x12)
        self.set(CITY, city, 0x12, to)
        name = lambda c: bytes(self.image[CITY[0] + c * 0x22 - self.start:][:14]).split(b"\0")[0]
        for nation, cities in ((owner, [c for c in self.cities(owner) if c != city]), (to, [*self.cities(to), city])):
            self.set(NATION, nation, 0x446, len(cities))
            for i, c in enumerate(sorted(cities, key=name) + [-1]):
                self.set(NATION, nation, 0x48 + i * 2, c)


def cell(x, y):
    return 0x45E870 + x * 0x118 + y * 2


def stress(rng, s):
    """Pushes a real game into rare situations. Tables that must agree with each other are kept in agreement."""
    alive = [n for n in range(16) if s.get(NATION, n, 0x440) > 0]
    armies = [a for a in range(s.word(0x4A0324)) if s.get(ARMY, a, 4) >= 0]
    fleets = [f for f in range(s.word(0x4A0326)) if s.get(FLEET, f, 8) >= 0]
    s.word(0x4A032E, rng.randrange(4))
    s.word(0x4A0330, rng.choice((9, 11, 11)))
    s.word(0x4A031E, rng.choice((-1, 5, 30, 38, 39)))
    unrest = rng.choice((0.1, 0.4, 0.9))
    for c in range(334):
        if rng.random() < unrest:
            s.set(CITY, c, 0x16, rng.randrange(-5, 45))
        if rng.random() < 0.3:
            s.set(CITY, c, 0x18, rng.choice((0, 1, 50)))
        if rng.random() < 0.3:
            s.set(CITY, c, 0x1A, rng.choice((99, 100, 101, 250, 1050, 2020)))
        if rng.random() < 0.3:
            s.set(CITY, c, 0x1C, rng.randrange(1, max(2, s.get(CITY, c, 0x1E) + 3)))
        if rng.random() < 0.05:
            s.set(CITY, c, 0x14, rng.randrange(16))
    for n in range(16):
        s.set(NATION, n, 0x44A, rng.choice((0, 5, 10, 11, 20, 50, 90)))
        s.set(NATION, n, 0x442, rng.randrange(0, 90))
        s.set(NATION, n, 0x490, rng.random() < 0.15)
        if n in alive:
            # The last choice gives a unity of exactly 400 after the season, the limit for overthrowing a leader.
            edge = 375 + s.get(NATION, n, 0x44A) // 2 + max(0, s.get(NATION, n, 0x442) - 3) // 5
            s.set(NATION, n, 0x440, rng.choice((1, 260, 390, 700, 985, edge, edge, edge)))
            s.set32(NATION, n, 0x438, rng.choice((-30000, -19000, -500, 0, 100, 90000)))
        for other in range(n):
            relation = rng.choice((-24, -6, -5, -3, -2, -1, 0, 1, 2, 3, 3))
            s.set(NATION, n, 0x26 + other * 2, relation)
            s.set(NATION, other, 0x26 + n * 2, relation)
        for i in range(rng.choice((0, 5, 40))):
            for field, value in zip((0, 2, 4, 6), (rng.randrange(-1, 25), rng.randrange(5), rng.randrange(0, 9000),
                                                 rng.randrange(334))):
                s.set(NATION, n, 0x2E4 + i * 8 + field, value)
    if len(alive) > 3:
        small = sorted(alive, key=lambda n: s.get(NATION, n, 0x446))
        for n in small[:rng.randrange(3)]:             # a nation about to lose every city
            s.set(NATION, n, 0x444, -1)
            to = rng.choice(small[3:])
            if armies and rng.random() < 0.5:
                s.set(ARMY, rng.choice(armies), 4, n)
            for c in range(334):
                if s.get(CITY, c, 0x12) == n:
                    s.set(CITY, c, 0x14, rng.choice((to, to, n)))
                    s.set(CITY, c, 0x16, 0)
        for n in small[3:3 + rng.randrange(3)]:        # former cities of a nation that has fallen, some of them calm
            former = [c for c in range(334) if s.get(CITY, c, 0x14) == n]
            if len(former) >= 6 and not any(s.get(ARMY, a, 4) == n for a in armies) and not any(
                    s.get(FLEET, f, 8) == n for f in fleets):
                calm, twins = rng.choice((0, 0.3)), rng.random() < 0.5
                for c in s.cities(n):
                    s.give(c, rng.choice(small[-2:]))
                s.set(NATION, n, 0x444, -1)
                for c in range(334):
                    if s.get(CITY, c, 0x14) == n:
                        s.set(CITY, c, 0x16, 60 if rng.random() < calm else rng.randrange(35))
                        s.set(CITY, c, 0x1A, 60 if twins else rng.choice((0, 60, 450, 2020)))
                        if twins:                      # equally strong cities compete to be the capital
                            s.set(CITY, c, 0x1C, 90)
                            s.set(CITY, c, 0x1E, 90)
                s.set(NATION, n, 0x440, 0)
    for a in armies:
        s.set(ARMY, a, 0xA, rng.choice((0, 5, 60, 900)))
        s.set(ARMY, a, 0xC, rng.choice((0, 0, 3, 500)))
        s.set(ARMY, a, 0xE, rng.choice((50, 52, 60, 69, 70, 90)))
        for u in range(20):
            if s.get(ARMY, a, 0x14 + u * 32) > 0:
                s.set(ARMY, a, 0x10 + u * 32, rng.choice((0, 0, 1, 7)))
                s.set(ARMY, a, 0x14 + u * 32, rng.choice((30, 300, 700, 1500, 9000)))
    for f in fleets:
        s.set(FLEET, f, 0xE, rng.choice((0, 20, 400)))
        s.set(FLEET, f, 0x12, rng.choice((3, 24, 26, 60, 100)))
        if s.get(FLEET, f, 0xA) != -1:
            s.set(FLEET, f, 0xA, rng.choice((2, 1, 8)))
            continue
        s.set(FLEET, f, 0x14, rng.choice((20, 41, 45, 60, 100)))
        s.set(FLEET, f, 0x18, rng.randrange(2))
        if s.get(FLEET, f, 0x16) == -1 and armies and rng.random() < 0.6:
            a = armies.pop()                           # put an army aboard
            if s.get(ARMY, a, 8) < 0:
                continue
            s.word(cell(s.get(ARMY, a, 0), s.get(ARMY, a, 2)), s.get(ARMY, a, 8))
            for field, value in ((0, s.get(FLEET, f, 0)), (2, s.get(FLEET, f, 2)), (4, s.get(FLEET, f, 8)), (8, -1)):
                s.set(ARMY, a, field, value)
            s.set(FLEET, f, 0x16, a)
    # New fleets: some building, some at sea beside a city. Far from open sea the original's search takes for ever,
    # so cities on the closed eastern waters are used only if the open sea is not too far.
    coast = [c for c in range(334) if s.get(CITY, c, 0xE) < 240 and any(
        s.word(cell(s.get(CITY, c, 0xE) + i, s.get(CITY, c, 0x10) + j)) in (0, 1) for i in (-2, 0, 2) for j in (-2, 0, 2))]
    for f in range(s.word(0x4A0326), rng.choice((0, 8, 40))):
        c = 0 if rng.random() < 0.1 else rng.choice(coast)     # city 0 tells "none" from "the first"
        if rng.random() < 0.2:                         # move the city to the edge of the closed waters
            x, y = rng.randrange(211, 217), rng.randrange(95, 102)
            s.set(CITY, c, 0xE, x)
            s.set(CITY, c, 0x10, y)
            for i in range(-3, 4):
                for j in range(-3, 4):
                    s.word(cell(x + i, y + j), 0)
        x, y = s.get(CITY, c, 0xE) + 1, s.get(CITY, c, 0x10)
        if c == 0:
            s.word(cell(x, y), 0)
        sea = s.word(cell(x, y)) == 0
        for field, value in zip(range(0, 26, 2), (x, y, 5, 5, s.get(CITY, c, 0x12), -1 if sea else 2, 9, 40, 0, 30,
                                                 90 if sea else c, -1, 0)):
            s.set(FLEET, f, field, value)
        if sea:
            s.word(cell(x, y), 316 + s.get(CITY, c, 0x12))
        s.word(0x4A0326, f + 1)
    return s.words


def work(job):
    dll, cases, coverage, fail_fast = job
    original, port, results = Original(), Port(dll), {}
    data_path = private_file("Imperial Conquest 2.dat", DATA_SHA256)
    original.blocks = {}
    if coverage:
        original.watch()
    for check, path, case, turns in cases:
        rng = random.Random(f"{case} {Path(path).stat().st_size}")
        seed, words = rng.getrandbits(32), []
        original.reset(fill(-1))
        original.load_data(data_path.read_bytes())
        original.load_game(Path(path).read_bytes())
        if check != "played on":
            words = stress(rng, State(original.state(), 0x45E000))
        original.poke(SEED, struct.pack("<I", seed))
        original.poke_words(words)
        original.events = []
        relations = [[*rng.sample(range(16), 2), rng.choice((0, 1, 2, 2, 3, 3))] for _ in range(6)] if check == "diplomacy" else []
        for nation, other, relation in relations:
            original.call(SET_RELATION, eax=nation, edx=other, ecx=relation)
        states = []
        request = dict(op="weeks", fill=-1, data=str(data_path), file=path, seed=seed, words=words, relations=relations, turns=turns)
        row = results.setdefault(check, [0, 0, 0, set(), ""])
        row[0] += 1
        reply = port.ask(**request)
        try:
            for turn in range(turns):
                original.call(END_TURN)
                states.append(sha(original.state()))
                if reply.get("states", states)[turn] != states[turn]:
                    break
        except Exception as e:
            states.append(f"original stopped: {e}")
        row[1] += len(states)
        row[3].update(e.split()[0] for e in original.events)
        if reply.get("states") != states or reply["events"] != original.events:
            row[2] += 1
            turn = len(states)
            what = reply.get("error") or f"turn {turn}: " + first_difference(port, {**request, "turns": turn}, original.state())
            row[4] = row[4] or f"{what}; {states[-1] if 'stopped' in states[-1] else ''}"
            if fail_fast:
                break
    port.close()
    return results, original.blocks


def unreached(blocks):
    """Instructions of the ported functions that never ran."""
    from capstone import CS_ARCH_X86, CS_MODE_32, Cs
    exe = private_file("Imperial Conquest 2.exe", __import__("original").SHA256).read_bytes()
    decoder, ran = Cs(CS_ARCH_X86, CS_MODE_32), set()
    for start, size in blocks.items():
        ran.update(range(start, start + size))
    total, missing = 0, []
    for function in FUNCTIONS:
        todo, seen = [function], set()
        while todo:
            at = todo.pop()
            while at not in seen:
                seen.add(at)
                i = next(decoder.disasm(exe[at - 0x400C00:at - 0x400C00 + 16], at, 1))
                if i.mnemonic.startswith("j") and i.op_str.startswith("0x"):
                    todo.append(int(i.op_str, 16))
                if i.mnemonic in ("jmp", "ret"):
                    break
                at += i.size
        total += len(seen)
        missing += [(function, at) for at in sorted(seen - ran)]
    return total, missing


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--saves", nargs="+", required=True)
    parser.add_argument("--probe", default=PROBE)
    parser.add_argument("--limit", type=int, default=100, help="use at most this many saves")
    parser.add_argument("--turns", type=int, default=24)
    parser.add_argument("--stress", type=int, default=600, help="number of stressed games")
    parser.add_argument("--coverage", action="store_true")
    parser.add_argument("--fail-fast", action="store_true", help="each worker stops at its first difference")
    parser.add_argument("--jobs", type=int, default=min(4, os.cpu_count() or 1))
    a = parser.parse_args()
    saves = find_saves(a.saves)
    if not saves:
        raise SystemExit("no saved games found")
    if len(saves) > a.limit:
        saves = random.Random(1).sample(saves, a.limit)
    cases = [("played on", s, 0, a.turns) for s in saves]
    cases += [("stressed", saves[i % len(saves)], i, 4) for i in range(a.stress)]
    cases += [("diplomacy", saves[i % len(saves)], -i, 1) for i in range(a.stress // 4)]
    parts = a.jobs * (1 if a.fail_fast else 4)
    jobs = [(str(a.probe), cases[i::parts], a.coverage and i % 4 == 0, a.fail_fast) for i in range(parts) if cases[i::parts]]
    total, blocks = {}, {}
    with ProcessPoolExecutor(a.jobs) as pool:
        for results, ran in pool.map(work, jobs):
            blocks.update(ran)
            for check, (games, turns, failures, events, example) in results.items():
                row = total.setdefault(check, [0, 0, 0, set(), ""])
                for i, value in enumerate((games, turns, failures)):
                    row[i] += value
                row[3] |= events
                row[4] = row[4] or example
    for check, (games, turns, failures, events, example) in total.items():
        print(f"{'FAIL' if failures else 'ok  '} {check}: {games - failures}/{games} games, {turns} turns, "
              f"requests seen: {', '.join(sorted(events)) or 'none'}{'  ' + example if example else ''}")
    if a.coverage:
        count, missing = unreached(blocks)
        print(f"instructions reached: {count - len(missing)}/{count}")
        for function in FUNCTIONS:
            gap = [f"{at:x}" for f, at in missing if f == function]
            if gap:
                print(f"  {function:#x}: {' '.join(gap)}")
    return any(row[2] for row in total.values())


if __name__ == "__main__":
    sys.exit(main())
