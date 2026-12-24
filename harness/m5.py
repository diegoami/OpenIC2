"""Compares the port with the original program for milestone M5, the computer nations' turns.

  python3 harness/m5.py --saves DIR ... [--games N] [--only KIND] [--rounds N] [--coverage]

Plays on from real saves with the original's own code, from the end of a player's turn through all computer nations to the
start of the next: diplomacy, recruiting, taxes, marches, voyages, attacks, battles with a human player, and overthrown
leaders. The computer leads the human players' armies in battle; otherwise they only end their turns. After every order the
state and all requests are compared. Prints no save names. Exit 1 on any difference.
"""
import argparse
import random
import struct
import sys
import tempfile
from collections import Counter
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import m2
from m1 import PROBE, Port, find_saves, sha
from m2 import ARMY, CITY, FLEET, NATION, State, cell, stress
from m3 import differences, place
from original import BATTLE_WINDOW, DATA_SHA256, DIALOG, END, END_TURN_DIALOG, FORM, SEED, START, Original, fill, private_file

IN_BATTLE, CURRENT, SEAT, SEATS, INTERRUPTED = 0x4A0B7C, 0x4A0320, 0x4A0322, 0x49EFE8, 0x45E6A7
FUNCTIONS = (0x449050, 0x449078, 0x44AAB4, 0x44AB0C, 0x44ABE0, 0x44AD7C, 0x44ADB0, 0x44CA30, 0x44CAB4, 0x44CB40, 0x44CD08, 0x44CEC8, 0x44D010,
             0x44D174, 0x44D9A8, 0x44DA88, 0x44DB38, 0x44DBA8, 0x44E1FC, 0x44E41C, 0x44E5DC, 0x44E670, 0x44E84C, 0x44E920, 0x44E9A8, 0x44EB18,
             0x44EB9C, 0x44EBE8, 0x44ECE4, 0x44EE60, 0x44EFC8, 0x44F31C, 0x44F4F8, 0x44F608, 0x44F7E4, 0x44FA20, 0x44FAA0, 0x44FB50, 0x44FB7C,
             0x44FFBC, 0x4501F4, 0x4502E0, 0x4504F4, 0x450768, 0x450858, 0x4509F0, 0x450B30, 0x451FDC, 0x452034, 0x459740, 0x4597D8, 0x459828,
             0x45AC5C, 0x45AE68, 0x45AF00, 0x45B0A8, 0x45B24C, 0x45B660, 0x45C084, 0x45C238)
KINDS = ("games", "wars", "turns", "stressed")


class Turns:
    """Whole turns in the original."""

    def __init__(self, original):
        self.o = original

    def human(self):
        return self.o.u.mem_read(0x474B00 + self.o.word(CURRENT) * 0x494, 1)[0] != 0

    def do(self, order):
        o, name = self.o, order[0]
        o.opened = []
        if name == "computer turn":
            o.call(0x44FA20)
        elif name == "play":
            o.call(0x451FDC)
        elif name == "end turn":
            lines = self.warnings()
            o.opened = []
            o.call(0x45B0A8, eax=FORM)
            return lines if END_TURN_DIALOG in o.opened else []
        elif name == "abdicate":
            o.call(0x45B24C, eax=FORM)
        else:
            self.battle(order[1])

    def warnings(self):
        """The dialog's lines, whether or not the original will open it."""
        o = self.o
        saved = bytes(o.u.mem_read(START, END - START)), list(o.events)
        o.open_window(DIALOG, 0x1C8)
        o.call(0x459828, eax=DIALOG)
        count = o.word(DIALOG + 0x3AE)
        return [o.text(DIALOG + 0x1C8 + i * 0x51) for i in range(count)]

    def battle(self, peace):
        o = self.o
        for _ in range(4):
            if o.u.mem_read(IN_BATTLE, 1)[0]:
                o.call(0x437AB8, eax=BATTLE_WINDOW)
        for init, ok, end in ((0x458BC8, 0x459220, 0x2D0),):
            o.open_window(DIALOG, end)
            o.call(init, eax=DIALOG)
            o.opened = []
            o.call(ok, eax=DIALOG)
        follow = {0x457600: (0x4577EC, 0x457C60, 0x1F4), 0x457CD0: (0x457FA8, 0x458688, 0x210)}
        for init, ok, end in [follow[k] for k in o.opened]:
            o.open_window(DIALOG, end)
            o.call(init, eax=DIALOG)
            if peace:
                o.call(ok, eax=DIALOG)
        if not self.human():
            o.call(0x451FDC)

    def state(self):
        return comparable(self.o.state())


def comparable(state):
    """The state as the port's TurnRunner.Comparable gives it."""
    image = bytearray(state)
    for n in range(16):
        at = 0x474670 + n * 0x494 + 0x47E - START
        image[at:at + 8] = bytes(8)
    for f in range(100):
        at = 0x49C26C + f * 0x1A + 4 - START
        if image[at:at + 2] == b"\xff\xff":
            image[at + 2:at + 4] = bytes(2)
    return bytes(image)


def title(original):
    """Notes the state at the start of every turn."""
    original.capture, original.captured = -1, None

    def note():
        state = comparable(original.state())
        if len(original.events) == original.capture:
            original.captured = state
        return sha(state)[:12]
    return note


def situation(rng, s, humans):
    """Sometimes moves armies and fleets to where the computer has something special to do."""
    armies = [a for a in range(s.word(0x4A0324)) if s.get(ARMY, a, 4) >= 0 and s.get(ARMY, a, 8) >= 0]
    fleets = [f for f in range(s.word(0x4A0326)) if s.get(FLEET, f, 8) >= 0 and s.get(FLEET, f, 0xA) == -1]
    rng.shuffle(armies)

    def put(a, squares):
        free = [(x, y) for x, y in squares if 2 <= s.word(cell(x, y)) <= 11]
        if not free:
            return
        s.word(cell(*place(s, ARMY, a)), s.get(ARMY, a, 8))
        x, y = rng.choice(free)
        for field, value in ((0, x), (2, y), (8, s.word(cell(x, y)))):
            s.set(ARMY, a, field, value)
        s.word(cell(x, y), 200 + s.get(ARMY, a, 4))

    if rng.random() < 0.15 and len(humans) > 1 and armies:          # another player is about to lose the last city
        loser, winner, a = humans[-1], rng.choice([n for n in range(16) if n not in humans]), armies.pop()
        capital, *others = rng.sample(s.cities(loser), len(s.cities(loser))) or [None]
        for c in others:
            s.give(c, winner)
            s.word(cell(*place(s, CITY, c)), 20 + winner)
        if capital is not None:
            s.set(NATION, loser, 0x444, capital)
            for at, value in ((0x1A, 5), (0x1C, 5), (0x16, 5)):
                s.set(CITY, capital, at, value)
            x, y = place(s, CITY, capital)
            s.set(ARMY, a, 4, winner)
            put(a, [(x + dx, y + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1) if 0 <= x + dx < 320 and 0 <= y + dy < 140])
            for u in range(8):
                for at, value in ((0x10, 0), (0x12, 1), (0x14, 9000), (0x16, 8)):
                    s.set(ARMY, a, at + u * 32, value)
            for at, value in ((6, 9), (0xA, 900), (0xC, 500), (0xE, 80)):
                s.set(ARMY, a, at, value)
            s.set(NATION, loser, 0x26 + winner * 2, 3)
            s.set(NATION, winner, 0x26 + loser * 2, 3)
    if rng.random() < 0.4:                                          # armies on an island, where cities belong to an enemy
        left, right, top, bottom = (s.word(0x4794E8 + rng.randrange(8) * 8 + i * 2) for i in range(4))
        left, right, top, bottom = sorted((left, right)) + sorted((top, bottom))
        for a in armies[:4]:
            put(a, [(x, y) for x in range(max(0, left), min(319, right) + 1) for y in range(max(0, top), min(139, bottom) + 1)])
            for c in range(334):
                x, y = place(s, CITY, c)
                if left <= x <= right and top <= y <= bottom:
                    n = s.get(ARMY, a, 4)
                    enemy = rng.choice([m for m in range(16) if m != n])
                    s.give(c, enemy)
                    s.word(cell(x, y), 20 + enemy)
                    s.set(NATION, n, 0x26 + enemy * 2, 3)
                    s.set(NATION, enemy, 0x26 + n * 2, 3)
    if rng.random() < 0.4 and fleets:                               # tired fleets on their way
        for f in rng.sample(fleets, len(fleets) // 2):
            x, y = place(s, FLEET, f)
            s.set(FLEET, f, 0xC, rng.randrange(1, 5))
            near = [(x + dx, y + dy) for dx in range(-3, 4) for dy in range(-3, 4) if 0 <= x + dx < 320 and 0 <= y + dy < 140
                    and s.word(cell(x + dx, y + dy)) in (0, 1)]
            if near:
                for i, value in enumerate(rng.choice(near)):
                    s.set(FLEET, f, 4 + i * 2, value)
                if rng.random() < 0.5:                              # a storm on the last square
                    s.word(cell(s.get(FLEET, f, 4), s.get(FLEET, f, 6)), 1)
    if rng.random() < 0.4 and fleets and armies:                    # a player's army at sea, fresh and without supplies or money
        f, a, n = rng.choice(fleets), armies[-1], humans[0]
        if s.get(FLEET, f, 0x16) == -1:
            s.word(cell(*place(s, ARMY, a)), s.get(ARMY, a, 8))
            for field, value in zip((0, 2, 4, 8, 0xA, 0xC), (*place(s, FLEET, f), n, -1, rng.choice((0, 0, 500)), rng.choice((0, 0, 900)))):
                s.set(ARMY, a, field, value)
            s.set(FLEET, f, 8, n)
            s.word(cell(*place(s, FLEET, f)), 316 + n)
            s.set(FLEET, f, 0x16, a)
            s.set(FLEET, f, 0xE, rng.choice((0, 300)))
            troops = sum(max(0, s.get(ARMY, a, 0x14 + u * 32)) for u in range(20))
            ships, condition = max(1, s.get(FLEET, f, 0x12)), s.get(FLEET, f, 0x14)
            moves = 30 - int((ships - 50) / 10) - (troops // 100 // ships + 1) - 3 * (s.get(FLEET, f, 0xE) == 0)
            s.set(FLEET, f, 0xC, moves - ((70 - condition) // 4 if condition < 70 else 0))


def arrange(kind, rng, s):
    """Chooses human players and gives the computer something to do."""
    alive = [n for n in range(16) if s.get(NATION, n, 0x440) > 0]
    if len(alive) < 3:
        return False
    if kind == "stressed":
        stress(rng, s)
        alive = [n for n in range(16) if s.get(NATION, n, 0x440) > 0]
        if len(alive) < 3:
            return False
        for n in alive:                                             # a nation that lives has cities and a capital
            if not s.cities(n):
                s.set(NATION, n, 0x440, 0)
            elif s.get(NATION, n, 0x444) < 0:
                s.set(NATION, n, 0x444, rng.choice(s.cities(n)))
        alive = [n for n in alive if s.cities(n)]
    humans = rng.sample(alive, rng.choice((1, 1, 2)))
    for n in range(16):
        s.set(NATION, n, 0x490, n in humans)
    if kind == "wars":
        for n in alive:
            s.set32(NATION, n, 0x438, rng.choice((-3000, 0, 500, 4000, 60000)))
            s.set(NATION, n, 0x440, rng.choice((300, 480, 640, 700, 990)))
            for other in alive:
                if other < n:
                    relation = rng.choice((0, 0, 0, 1, 2, 3, 3, -4))
                    s.set(NATION, n, 0x26 + other * 2, relation)
                    s.set(NATION, other, 0x26 + n * 2, relation)
        s.word(0x4A0330, rng.choice((1, 5, 9, 11)))
    if kind in ("wars", "turns"):
        situation(rng, s, humans)
    if s.image[IN_BATTLE - START]:
        s.image[IN_BATTLE - START] = 0
    s.image[INTERRUPTED - START] = 0
    seat = rng.randrange(16)
    if kind != "turns":                                             # a player's turn is about to end
        seat = next(i for i in range(16) if s.word(SEATS + i * 2) == humans[0])
    s.word(SEAT, seat)
    s.word(CURRENT, s.word(SEATS + seat * 2))
    return True


def compare(original, port, data_path, path, case, kind, rounds, capture=-1):
    """Returns (orders, computer turns, events, what went wrong or "")."""
    rng = random.Random(f"turns {case} {Path(path).stat().st_size}")
    original.reset(fill(-1))
    original.load_data(data_path.read_bytes())
    original.load_game(Path(path).read_bytes())
    s = State(original.state(), START)
    if not arrange(kind, rng, s):
        return None
    seed = rng.getrandbits(32)
    before = original.state()
    words = [(START + i, struct.unpack_from("<h", s.image, i)[0]) for block in range(0, END - START, 256)
             if before[block:block + 256] != s.image[block:block + 256]
             for i in range(block, min(block + 256, END - START), 2) if before[i:i + 2] != s.image[i:i + 2]]
    original.poke(START, bytes(s.image))
    original.poke(SEED, struct.pack("<I", seed))
    original.events, original.capture = [], capture
    original.show_windows()
    turns, orders, seen, error = Turns(original), [], [], ""
    try:
        for _ in range(rounds):
            if original.u.mem_read(IN_BATTLE, 1)[0]:
                order = ["battle", rng.random() < 0.5]
            elif not any(original.u.mem_read(0x474B00 + n * 0x494, 1)[0] for n in range(16)):
                break
            elif kind == "turns" and not turns.human():
                order = ["computer turn"]
            elif turns.human():
                order = ["abdicate"] if rng.random() < 0.02 else ["end turn"]
            else:
                order = ["play"]
            orders.append(order)
            shown = turns.do(order)
            seen.append((shown, sha(turns.state()), len(original.events)))
    except Exception as e:
        error = str(e) or type(e).__name__
        original.events.append("crash " + original.why_stopped())
    request = dict(op="turns", fill=-1, data=str(data_path), file=path, seed=seed, words=words)
    if capture >= 0:                                                # only to see what differs at this event
        with tempfile.TemporaryDirectory() as d:
            port.ask(**request, orders=orders, capture=[capture, f"{d}/state"])
            return differences(original.captured, Path(d, "state").read_bytes())
    reply = port.ask(**request, orders=orders)
    steps = reply["steps"]
    played = sum(e.startswith("title") for e in original.events)
    outcome = lambda text: (len(seen), played, original.events, text)
    for i, (shown, state, events) in enumerate(seen):
        where = f"{kind} {case}, order {i} {orders[i]}"
        if reply["events"][:events] != original.events[:events]:
            k = next(k for k, (a, b) in enumerate(zip([*original.events, None], [*reply["events"], None])) if a != b)
            one, other = original.events[k:k + 1], reply["events"][k:k + 1]
            if one and other and one[0].startswith("title") and one[0].rsplit(" ", 1)[0] == other[0].rsplit(" ", 1)[0]:
                result = outcome("")
                return *result[:2], list(result[2]), f"{where}: at event {k}, {one[0][27:-13]}, " + compare(
                    original, port, data_path, path, case, kind, rounds, k)
            return outcome(f"{where}: event {k} differs, {original.events[max(0, k - 1):k + 3]} and {reply['events'][max(0, k - 1):k + 3]}, {reply.get('stopped')}")
        if i >= len(steps):
            return outcome(f"{where}: the port stopped, {reply.get('stopped')}")
        if steps[i][0] != shown:
            return outcome(f"{where}: warnings {shown} and {steps[i][0]}")
        if steps[i][1] != state:
            if i < len(seen) - 1:                                   # play it again up to here
                return compare(original, port, data_path, path, case, kind, i + 1)
            with tempfile.TemporaryDirectory() as d:
                port.ask(**request, orders=orders, dump=f"{d}/state")
                other = Path(d, "state").read_bytes()
            return outcome(f"{where}: {differences(turns.state(), comparable(other))}")
    if error and original.events[-1] in ("crash stack", "crash outside"):                               # the port has gone on from there
        return outcome("")
    if error and not (len(steps) == len(seen) and "stopped" in reply):
        return outcome(f"{kind} {case}, order {len(seen)} {orders[-1]}: the original stopped, {error}; port {reply.get('stopped')}")
    return outcome("")


def work(job):
    dll, cases, rounds, coverage, fail_fast = job
    original, port, results, requests = Original(), Port(dll), {}, Counter()
    original.play_for_real(title(original))
    data_path = private_file("Imperial Conquest 2.dat", DATA_SHA256)
    if coverage:
        original.watch()
    for path, case, kind in cases:
        outcome = compare(original, port, data_path, path, case, kind, rounds)
        if outcome is None:
            continue
        orders, played, events, wrong = outcome
        row = results.setdefault(kind, [0, 0, 0, 0, "", Counter()])
        row[5].update(e for e in events if e.startswith(("crash", "hang")))
        for i, value in enumerate((1, orders, played, bool(wrong))):
            row[i] += value
        row[4] = row[4] or wrong
        requests.update(e.split()[0] + (" " + e.split()[1] if e.startswith(("sound", "crash")) else "") for e in events)
        if wrong and fail_fast:
            break
    port.close()
    return results, requests, original.blocks if coverage else {}


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--saves", nargs="+", required=True)
    parser.add_argument("--probe", default=PROBE)
    parser.add_argument("--limit", type=int, default=100, help="use at most this many saves")
    parser.add_argument("--games", type=int, default=200)
    parser.add_argument("--first", type=int, default=0, help="number of the first game")
    parser.add_argument("--rounds", type=int, default=6, help="orders in each game, most of them a round of all nations")
    parser.add_argument("--only", choices=KINDS)
    parser.add_argument("--coverage", action="store_true")
    parser.add_argument("--fail-fast", action="store_true", help="each worker stops at its first difference")
    parser.add_argument("--jobs", type=int, default=4)
    a = parser.parse_args()
    saves = find_saves(a.saves)
    if not saves:
        raise SystemExit("no saved games found")
    if len(saves) > a.limit:
        saves = random.Random(1).sample(saves, a.limit)
    kinds = [a.only] if a.only else list(KINDS)
    cases = [(saves[i // len(kinds) % len(saves)], i, kinds[i % len(kinds)]) for i in range(a.first, a.first + a.games)]
    random.Random(3).shuffle(cases)
    parts = a.jobs * (1 if a.fail_fast else 4)
    jobs = [(str(a.probe), cases[i::parts], a.rounds, a.coverage, a.fail_fast) for i in range(parts) if cases[i::parts]]
    total, requests, blocks = {}, Counter(), {}
    with ProcessPoolExecutor(a.jobs) as pool:
        for results, heard, ran in pool.map(work, jobs):
            requests += heard
            blocks.update(ran)
            for kind, row in results.items():
                sums = total.setdefault(kind, [0, 0, 0, 0, "", Counter()])
                sums[5].update(row[5])
                for i in range(4):
                    sums[i] += row[i]
                sums[4] = sums[4] or row[4]
    for kind in kinds:
        games, orders, played, failures, example, stops = total.get(kind, [0, 0, 0, 0, "", {}])
        print(f"{'FAIL' if failures else 'ok  '} computer {kind}: {games - failures}/{games} games, {orders} orders, {played} turns of nations"
              f"{'; the original stopped: ' + ', '.join(f'{k} {v}' for k, v in stops.items()) if stops else ''}"
              f"{'  ' + example if example else ''}")
    print(", ".join(f"{k} {v}" for k, v in sorted(requests.items())))
    if a.coverage:
        m2.FUNCTIONS = FUNCTIONS
        count, missing = m2.unreached(blocks)
        print(f"instructions reached: {count - len(missing)}/{count}")
        for function in FUNCTIONS:
            gap = [f"{at:x}" for f, at in missing if f == function]
            if gap:
                print(f"  {function:#x}: {' '.join(gap)}")
    return any(row[3] for row in total.values())


if __name__ == "__main__":
    sys.exit(main())
