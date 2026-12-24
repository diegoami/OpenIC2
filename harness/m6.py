"""Compares what the port's windows show with the original program, for milestone M6.

  python3 harness/m6.py --saves DIR ... [--games N] [--coverage]

The original's own window code runs with stand-ins for drawing, which record what it would draw. After every step the whole state,
which holds the texts of the information window, and all drawing are compared. How pictures and letters look is not covered.
Exit 1 on any difference.
"""
import argparse
import hashlib
import json
import random
import struct
import sys
import tempfile
from collections import Counter
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

from capstone import CS_ARCH_X86, CS_MODE_32, Cs

from m1 import PROBE, Port, find_saves, sha
from m2 import ARMY, CITY, FLEET, NATION, State, cell, stress
from m3 import place, prepare, units
from original import CONTROLS, DATA_SHA256, DIALOG, END, FORM_METHODS, MAP_WINDOW, SEED, START, STUBS, Original, fill, private_file

INFORMATION, AREA = DIALOG, DIALOG + 0x1000
TEXTS = {"nation": 0x43BA7C, "city": 0x43BE5C, "army": 0x43C33C, "fleet": 0x43C890, "mercenaries": 0x43CC40, "army units": 0x43CDD8,
         "fleet units": 0x43CF0C}
MARKS = (0x43E210, 0x43E288, 0x43E31C, 0x43E3AC, 0x43E4D8, 0x43E4E0, 0x43E4EC, 0x43E4F8, 0x43E504, 0x43E510)
LISTS = (0x1B0, 0x1C4, 0x1C8, 0x1CC, 0x1D0, 0x1D4, 0x1B4, 0x1B8)      # of pictures, in the port's order
LEADERS = 0x457404
BALANCE, FALLS, CITIES, FIND = 0x45376C, 0x455E38, 0x43D7DC, 0x43D93C
BALANCE_LABELS = (0x228, 0x22C, 0x230, 0x234, 0x244, 0x248, 0x24C, 0x250, 0x254, 0x240, 0x238, 0x23C)
FALLS_LABELS = (0x1BC, 0x1B8, 0x1D0, 0x1F4, 0x1F8, 0x1FC, 0x200, 0x204, 0x208, 0x20C, 0x210)
SQUARE, MAP, AREA_PAINT, TOGGLE, ALL, FOUND, CLICK, CENTRE = (0x445B38, 0x445D38, 0x43DE0C, 0x43DFD4, 0x43E440, 0x43E534, 0x43E63C, 0x4462AC)
FUNCTIONS = (*TEXTS.values(), *MARKS, 0x43E470, SQUARE, MAP, AREA_PAINT, TOGGLE, ALL, FOUND, CLICK, CENTRE, 0x43E594, 0x448F9C, LEADERS, BALANCE, FALLS, CITIES, FIND)


class Windows:
    """The original's windows with recorded drawing."""

    def __init__(self, original):
        self.o, self.seen, self.sizes = original, [], {}
        o = original
        for address in (*TEXTS.values(), SQUARE, MAP):
            o.u.mem_write(address, o.exe_bytes(address, 3))
        o._answer(0x43E114, self._mark, 0)
        o._answer(0x417200, self._picture, 0)
        o._answer(0x44A6C8, self._colours, 0)
        o._answer(0x419D14, self._draw, 4)
        # The leaders' window: a panel for each nation, with a check box and a name.
        o._answer(0x41439C, lambda: self._window() * 16 + self.o._registers()[0] if self._window() < 999 else self.o._registers()[0] + 1, 0)
        o._answer(0x42956C, lambda: int(self.leaders[self._window() // 16 - 1] is not None), 0)
        o._answer(0x412C6C, self._name, 0)
        for address in (0x419F1C, 0x43E760, 0x42AA10, 0x4211BC, 0x402A54, 0x4465A8, 0x446EF4):
            o._answer(address, None, 0)
        o.size = lambda which: self.sizes[self._window()][3 - which]

    def _window(self):
        from unicorn.x86_const import UC_X86_REG_EAX
        return self.o.u.reg_read(UC_X86_REG_EAX)

    def _name(self):
        where, size = self.o._registers()
        self.o.u.mem_write(where, self.leaders[self._window() // 16 - 1].encode("latin1")[:size - 1] + b"\0")

    def _mark(self):
        where, picture = self.o._registers()
        x, y = struct.unpack("<2h", struct.pack("<I", where))
        self.seen.append([x, y, picture & 0xFFFF, self.o.u.mem_read(AREA + 0x1EE, 1)[0]])

    def _picture(self):
        self.tile = [self._window() - 0x7000000, self.o._registers()[0], -1]

    def _colours(self):
        self.tile[2] = self._window() & 0xFFFF

    def _draw(self):
        x, y = self.o._registers()
        if self.tile:
            self.seen.append([x // 32, (y - 30) // 32, LISTS.index(self.tile[0]), *self.tile[1:]])
        self.tile = None

    def _patch(self, code):
        self.o.u.mem_write(MAP, bytes(code))
        self.o.u.ctl_remove_cache(MAP, MAP + 16)        # Unicorn would go on running the old code

    def open(self):
        u = self.o.u
        u.mem_write(INFORMATION, bytes(0x2000))
        for slot in LISTS:
            u.mem_write(MAP_WINDOW + slot, struct.pack("<I", 0x7000000 + slot))
        u.mem_write(MAP_WINDOW + 0x1BC, struct.pack("<2I", CONTROLS, CONTROLS + 0x200))
        u.mem_write(FORM_METHODS + 0x2C, struct.pack("<I", STUBS + 2 * 16))
        u.mem_write(AREA, struct.pack("<I", FORM_METHODS))
        u.mem_write(AREA + 0x1EC, b"\1")
        u.mem_write(AREA + 0x2B8, b"\xFF\xFF")
        self.o.hidden = {}
        for address, window in ((0x45E70C, INFORMATION), (0x45E718, AREA), (0x45E740, MAP_WINDOW)):
            self.o.hidden[address] = bytes(u.mem_read(address, 4))
            u.mem_write(address, struct.pack("<I", window))
        self.nothing = self.o.word(0x45E714)                    # a variable of the window that finds cities, unused by the port
        self.sizes = {AREA: (320, 170), MAP_WINDOW: (271, 301)}

    def step(self, kind, *a):
        o, self.seen, self.tile = self.o, [], None
        if kind in TEXTS:
            o.call(TEXTS[kind], INFORMATION, a[0] if kind == "nation" else a[1] << 16 | a[0])
        elif kind == "view":
            o.poke_words([(NATION[0] + o.word(0x4A0320) * NATION[1] + 0x48A, a[0])])
        elif kind == "mark":
            o.call(MARKS[a[0]], AREA)
        elif kind == "mark all":
            o.call(ALL, AREA)
        elif kind == "mark city":
            o.call(FOUND, AREA, a[0])
        elif kind == "repaint":
            o.call(AREA_PAINT, AREA)
            self.seen = [k for k in self.seen]
        elif kind == "set":
            o.poke_words([(a[0], a[1])])
        elif kind in ("balance", "falls"):
            o.open_window(INFORMATION, 0x258)
            if kind == "falls":
                o.poke_words([(0x4A032C, a[0])])
            copy = o.word(0x4A0B98)                             # the falling leader's window keeps the nation there for itself
            o.call(BALANCE if kind == "balance" else FALLS, INFORMATION)
            o.poke_words([(0x4A0B98, copy)])
            self.seen = [o.control(INFORMATION, slot).text for slot in (BALANCE_LABELS if kind == "balance" else FALLS_LABELS)]
        elif kind in ("cities", "find"):
            o.open_window(INFORMATION, 0x258)
            o.poke_words([(0x45E714, a[0])])
            o.call(CITIES, INFORMATION)
            box = o.control(INFORMATION, 0x1C0)
            lines = o.controls.setdefault(next(k for k, v in o.controls.items() if v is box), box).items or [
                line for k, v in o.controls.items() for line in v.items]
            if kind == "cities":
                self.seen = list(lines)
            elif lines:
                box.index = a[1] % len(lines)
                self.sizes[MAP_WINDOW] = a[2:]
                self._patch(b"\xC3")
                o.call(FIND, INFORMATION)
                self._patch(o.exe_bytes(MAP, 1))
                n = NATION[0] + o.word(0x4A0320) * NATION[1]
                o.u.mem_write(CONTROLS + 0x100, struct.pack("<i", o.word(n + 0x488)))
                o.u.mem_write(CONTROLS + 0x300, struct.pack("<i", o.word(n + 0x486)))
                marks = list(self.seen)
                o.call(MAP, MAP_WINDOW)
                self.seen = marks
            o.poke_words([(0x45E714, self.nothing)])
        elif kind == "leaders":
            self.leaders = a[0]
            o.call(LEADERS, INFORMATION)
        elif kind == "toggle":
            o.call(TOGGLE, AREA)
        elif kind == "square":
            o.call(SQUARE, MAP_WINDOW, a[1] << 16 | a[0])
            self.seen = [[0, 0, *k[2:]] for k in self.seen]
        elif kind == "map":
            o.u.mem_write(CONTROLS + 0x100, struct.pack("<i", a[0]))
            o.u.mem_write(CONTROLS + 0x300, struct.pack("<i", a[1]))
            self.sizes[MAP_WINDOW] = a[2:]
            o.call(MAP, MAP_WINDOW)
        elif kind == "centre":
            self.sizes = {AREA: a[2:4], MAP_WINDOW: a[4:]}
            # The click only scrolls; painting is checked by "map". The scroll bars take the new place.
            self._patch(b"\xC3")
            o.call(CLICK, AREA, 0, 0, stack=(a[1], a[0], 0))
            self._patch(o.exe_bytes(MAP, 1))
            nation = o.word(0x4A0320)
            x, y = o.word(NATION[0] + nation * NATION[1] + 0x488), o.word(NATION[0] + nation * NATION[1] + 0x486)
            o.u.mem_write(CONTROLS + 0x100, struct.pack("<i", x))
            o.u.mem_write(CONTROLS + 0x300, struct.pack("<i", y))
            o.call(MAP, MAP_WINDOW)
            self.seen = []
        last = o.word(AREA + 0x2B8)
        words = struct.unpack("<100h", o.u.mem_read(AREA + 0x1F0, 200))
        drawn = " ".join(f"{words[i * 2]},{words[i * 2 + 1]}" for i in range(last + 1))
        return [sha(o.state()), sha(json.dumps(self.seen, separators=(",", ":"), ensure_ascii=False).encode()), drawn]


def steps(rng, s, count):
    armies, fleets = units(s, ARMY), units(s, FLEET)
    aboard = [f for f in fleets if s.get(FLEET, f, 0x16) >= 0]
    hired = [s.word(0x49DA10 + i * 12 + 8) >= 0 and [s.word(0x49DA10 + i * 12), s.word(0x49DA10 + i * 12 + 2)] for i in range(50)]
    hired = [h for h in hired if h]
    result = []
    for _ in range(count):
        kind = rng.choice(("nation", "city", "city", "army", "army", "fleet", "fleet", "mercenaries", "army units", "fleet units", "view",
                           "mark", "mark", "mark", "mark all", "mark city", "repaint", "toggle", "square", "map", "centre", "leaders", "balance", "falls", "cities", "find"))
        side = [rng.randrange(256, 1200), rng.randrange(286, 900)]
        if kind in ("nation", "view"):
            result.append([kind, rng.randrange(16 if kind == "nation" else 17)])
        elif kind == "city" or kind == "mercenaries":
            result.append([kind, *(rng.choice(hired) if kind != "city" and hired and rng.random() < 0.7 else place(s, CITY, rng.randrange(334)))])
        elif kind.startswith("army") and armies:
            mine = units(s, ARMY, s.word(0x4A0320))
            result.append([kind, *place(s, ARMY, rng.choice(mine if mine and rng.random() < 0.6 else armies))])
        elif kind.startswith("fleet") and fleets:
            result.append([kind, *place(s, FLEET, rng.choice(aboard if aboard and rng.random() < 0.5 else fleets))])
        elif kind == "mark":
            result += [[kind, rng.randrange(10)]] * rng.choice((1, 1, 1, 2, 30))
        elif kind == "mark city":
            result.append([kind, rng.choice([s.get(NATION, n, 0x444) for n in range(16) if s.get(NATION, n, 0x444) >= 0] + [rng.randrange(334)] * 9)])
        elif kind in ("mark all", "repaint", "toggle"):
            result.append([kind])
        elif kind == "falls":                           # for each of the reasons and lengths of a reign
            n = rng.randrange(16)
            field = lambda at: NATION[0] + n * NATION[1] + at
            for address, value in ((0x4A0332, rng.choice((250, 255, 268, 269, 270))), (field(0x446), rng.choice((5, 333, 334))),
                                   (field(0x44E), rng.choice((-1, 3))), (field(0x440), rng.choice((300, 399, 400, 700)))):
                if rng.random() < 0.5:
                    result.append(["set", address, value])
            result.append([kind, n])
        elif kind in ("balance", "cities", "find"):
            result.append([kind, *([rng.randrange(16)] if kind != "balance" else []), *([rng.randrange(999), *side] if kind == "find" else [])])
        elif kind == "leaders":
            result.append([kind, [rng.choice(("Hannibal", "A", "x" * 24, "y" * 25, "z" * 26, "\u00c9lan"))
                                  if s.get(NATION, n, 0x440) and s.get(NATION, n, 0x444) >= 0 and rng.random() < 0.4 else None for n in range(16)]])
        elif kind == "square":
            result.append([kind, *rng.choice([(rng.randrange(320), rng.randrange(140))] + [place(s, t, rng.choice(i)) for t, i in (
                (ARMY, armies), (FLEET, fleets), (CITY, range(334))) if i])])
        elif kind == "map":
            result.append([kind, rng.randrange(320), rng.randrange(140), *side])
        elif kind == "centre":
            wide = rng.randrange(320, 900)
            result.append([kind, rng.randrange(wide), rng.randrange(30, wide * 140 // 320 + 30), wide, wide * 140 // 320 + 30, *side])
    return result


def work(job):
    dll, saves, games, coverage = job
    original, port = Original(), Port(dll)
    windows = Windows(original)
    if coverage:
        original.watch()
    data_path = private_file("Imperial Conquest 2.dat", DATA_SHA256)
    data, failures, kinds = data_path.read_bytes(), [], Counter()
    with tempfile.TemporaryDirectory() as folder:
        for game in games:
            rng = random.Random(6000 + game)
            save = Path(folder, "save")
            save.write_bytes(rng.choice(saves))
            original.reset(fill(game % 200))
            original.load_data(data)
            original.load_game(save.read_bytes())
            before = original.state()
            s = State(before, START)
            if game % 3:
                (stress if game % 3 == 1 else prepare)(rng, s)
            if game % 5 == 0:                           # the map's odd codes and a merciful player
                for _ in range(300):
                    s.word(cell(rng.randrange(320), rng.randrange(140)), rng.choice((1, 60, 83, 99, 231, 247, 316, 331, 347)))
            s.word(0x4A0320, rng.randrange(16))
            todo, now = steps(rng, s, 25), bytes(s.image)
            words = [[START + i, struct.unpack_from("<h", now, i)[0]] for i in range(0, END - START, 2) if before[i:i + 2] != now[i:i + 2]]
            original.reset(now, game)
            windows.open()
            expected, stopped = [], None
            for step in todo:
                try:
                    expected.append(windows.step(*step))
                    kinds[step[0]] += 1
                except Exception as e:
                    stopped = repr(e)[:80] + original.why_stopped()
                    break
            request = dict(op="look", fill=game % 200, data=str(data_path), file=str(save), seed=game, words=words, orders=todo)
            reply = port.ask(**request)
            got = reply.get("steps", [])
            if stopped:
                kinds["original stopped"] += 1
                got, good = got[:len(expected)], "stopped" in reply
            else:
                good = "stopped" not in reply
            if got != expected or not good:
                i = next((i for i, (a, b) in enumerate(zip(got, expected)) if a != b), min(len(got), len(expected)))
                parts = [n for n, a, b in zip(("state", "drawing", "history"), got[i], expected[i]) if a != b] if i < min(len(got), len(expected)) else []
                failures.append(f"game {game} step {i} {todo[i] if i < len(todo) else ''} {parts} {stopped or ''} {reply.get('stopped', '')}{reply.get('error', '')}")
    port.close()
    return len(games), failures, kinds, original.blocks if coverage else {}


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--saves", nargs="+", required=True)
    parser.add_argument("--games", type=int, default=400)
    parser.add_argument("--jobs", type=int, default=4)
    parser.add_argument("--probe", default=str(PROBE))
    parser.add_argument("--fail-fast", action="store_true", help="accepted like the other checks do")
    parser.add_argument("--coverage", action="store_true")
    a = parser.parse_args()
    saves = [Path(p).read_bytes() for p in find_saves(a.saves)][:200]
    jobs = [(a.probe, saves, range(i, a.games, a.jobs), a.coverage) for i in range(a.jobs)]
    with ProcessPoolExecutor(a.jobs) as pool:
        results = list(pool.map(work, jobs))
    failures, kinds, blocks = [f for r in results for f in r[1]], sum((r[2] for r in results), Counter()), {}
    for r in results:
        blocks.update(r[3])
    print(f"{'FAIL' if failures else 'ok  '} windows: {a.games - len(failures)}/{a.games} games" + "".join(f"\n     {f}" for f in failures[:6]))
    print(", ".join(f"{k} {v}" for k, v in sorted(kinds.items())))
    if a.coverage:
        cover(blocks)
    return 1 if failures else 0


def cover(blocks):
    """Lists the original's instructions that no case reached."""
    import csv
    starts = sorted(int(r["address"], 16) for r in csv.DictReader(open(Path(__file__).parent.parent / "docs/ledger.csv")))
    original, reached, total, missing = Original(), 0, 0, {}
    ran = {address for start, size in blocks.items() for address in range(start, start + size)}
    code = Cs(CS_ARCH_X86, CS_MODE_32)
    for f in FUNCTIONS:
        end = next(a for a in starts if a > f)
        for i in code.disasm(bytes(original.exe_bytes(f, end - f)), f):
            total += 1
            reached += i.address in ran
            if i.address not in ran:
                missing.setdefault(f, []).append(f"{i.address:x}")
            if i.mnemonic == "ret" and i.address + i.size not in {a for a in ran if f <= a < end} and not any(a > i.address and a < end for a in ran):
                break
    print(f"instructions reached: {reached}/{total}")
    for f, places in missing.items():
        print(f"  {f:#x}: {' '.join(places)}")


if __name__ == "__main__":
    sys.exit(main())
