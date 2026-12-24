"""Compares the port with the original program for milestone M4, the battle map.

  python3 harness/m4.py --saves DIR ... [--games N] [--only KIND] [--coverage]

Each game sets up a battle between two armies and plays it through the original's own window code: clicks on the map, the
buttons, the computer's own play, and the dialogs afterwards. The orders are chosen from the state of the original's battle;
the port then gets the same ones. After each order the state, the texts on show and all requests are compared, among them the
sounds and pauses that mark every single step, shot and attack. Prints no save names. Exit 1 on any difference.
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
from m2 import ARMY, NATION, State, stress
from m3 import differences
from m3_dialogs import WORDS, Scene, Session, Window
from original import BATTLE_WINDOW, DATA_SHA256, DIALOG, END, SEED, START, Original, fill, private_file

UNITS, GRID, WORDS_AT, SIDE, TURN, IN_BATTLE, FIGHTING = 0x4A0344, 0x4A0A24, 0x4A0B74, 0x4A0B78, 0x4A0B7A, 0x4A0B7C, 0x4A0B7D
TYPES, INTERRUPTED = 0x478FB0, 0x45E6A7
RESULT = Window(None, 0x458BC8, 0x2D0, [], (0x1B0, 0x1B4, *range(0x27C, 0x294, 4), *range(0x294, 0x2AC, 4), 0x1B8, *range(0x2AC, 0x2C4, 4),
                                            0x1BC, 0x1C0), ok=("plain", 0x459220))
OFFER = Window(None, 0x4577EC, 0x1F4, WORDS(0x1F4, 2), (0x1E4, 0x1E8, 0x1EC, 0x1F0), ok=("plain", 0x457C60), cancel=("plain", 0x457C8C))
TERMS = Window(None, 0x457FA8, 0x210, [], tuple(range(0x1DC, 0x204, 4)), change=("spin", 0x4585EC, 0x204), ok=("plain", 0x458688),
               cancel=("plain", 0x4586C8))
PAUSES = Window(None, 0x4367E0, 0x1F0, [], (0x1E4, 0x1E8), change=("four", 0x436A54, 0x1D4), ok=("plain", 0x436B64),
                cancel=("plain", 0x436C8C))
NAMES = {id(RESULT): "BattleOverDialog", id(OFFER): "PeaceOfferDialog", id(TERMS): "SettlementDialog", id(PAUSES): "PausesDialog"}
BUTTONS = {"end": 0x437A94, "lead": 0x437AB8, "surrender": 0x437AD8, "own units": 0x437724, "enemy units": 0x4378F8, "moves": 0x437718}
FUNCTIONS = (0x436FB4, 0x437308, 0x43747C, 0x43755C, 0x4375EC, 0x437718, 0x437724, 0x4378F8, 0x437A60, 0x437A94, 0x437AB8, 0x437AD8, 0x437B8C,
             0x437C40, 0x437CAC, 0x437D10, 0x437DE4, 0x4381A4, 0x438378, 0x4383BC, 0x4383F8, 0x438420, 0x43845C, 0x438504, 0x438808, 0x438848,
             0x438904, 0x4389AC, 0x438A6C, 0x438D24, 0x438F78, 0x438FB0, 0x43910C, 0x4393EC, 0x439968, 0x439C20, 0x439C84, 0x439CE8, 0x439D0C,
             0x439DE8, 0x439E08, 0x439F00, 0x43A058, 0x43A098, 0x43A110, 0x43A160, 0x43A31C, 0x43A544, 0x43A718, 0x43AA60, 0x43ABB4, 0x43CF3C,
             0x458BC8, 0x459220, 0x4577EC, 0x457C60, 0x457C8C, 0x457FA8, 0x4584B8, 0x4585EC, 0x458688, 0x4586C8, 0x4367E0, 0x436920,
             0x436A54, 0x436B64, 0x436C8C)
KINDS = ("clicks", "computer", "two players", "led", "saved")


class Battle(Session):
    """A battle in the original."""

    def __init__(self, original):
        self.o, self.window = original, None

    def word(self, address):
        return self.o.word(address)

    def unit(self, u):
        """x, y, label, type, troops, quality, morale, moves, shots, target"""
        return struct.unpack("<10h", self.o.u.mem_read(UNITS + u * 44, 20))

    def show(self, window):
        self.window = window
        self.start(DIALOG, window)

    def do(self, order):
        o, name = self.o, order[0]
        if name == "start":
            o.call(0x436FB4, eax=BATTLE_WINDOW)
        elif name == "click":
            x, y, right = order[1:]
            o.call(0x437308, eax=BATTLE_WINDOW, ecx=right, stack=(y * 32 + 30 + (x * 7 + y) % 32, x * 32 + (x + y * 11) % 32, 0))
        elif name in BUTTONS:
            o.call(BUTTONS[name], eax=BATTLE_WINDOW)
        elif name == "pauses":
            self.show(PAUSES)
        elif name == "pauses change":
            attacks, large, down = order[1:]
            slot = 0x1D4 + attacks * 8 + large * 4
            o.call(0x436A54, eax=DIALOG, edx=struct.unpack("<I", o.u.mem_read(DIALOG + slot, 4))[0], ecx=down)
        elif name == "result":
            self.show(RESULT)
        elif name == "result ok":
            o.opened = []
            self.button(DIALOG, RESULT, "ok", [])
            self.window = None
            if o.opened:
                self.show({0x457600: OFFER, 0x457CD0: TERMS}[o.opened[0]])
        elif name == "terms change":
            self.button(DIALOG, TERMS, "change", order[1:])
        else:
            self.button(DIALOG, self.window, "cancel" if name == "cancel" else "ok", [])
            self.window = None

    def view(self):
        title = self.o.controls[BATTLE_WINDOW].text if BATTLE_WINDOW in self.o.controls else ""
        if not self.window:
            return [title, None, None]
        return [title, NAMES[id(self.window)], [f for f in self.figures(DIALOG, self.window) if f]]


def arrange(kind, rng, s):
    """Sets up two armies. Returns False if this game has none."""
    if kind == "saved":
        for u in range(40):                                         # some units on the brink
            if rng.random() < 0.3 and s.word(UNITS + u * 44 + 8) > 0:
                s.word(UNITS + u * 44 + 0xC, rng.randrange(20, 46))
        return s.image[IN_BATTLE - START] == 1
    scene = Scene(rng, s)
    if len(scene.armies) < 2:
        return False
    a, d = scene.armies[:2]
    other = rng.choice([n for n in range(16) if n != scene.nation])
    s.set(ARMY, d, 4, other)
    s.set(NATION, scene.nation, 0x490, 1)
    s.set(NATION, other, 0x490, kind == "two players")
    even = rng.random() < 0.5
    size = rng.choice((1, 3, 8, 14, 20))
    for army in (a, d):
        count = min(20, max(1, size + rng.randrange(-1, 2))) if even else rng.choice((1, 2, 4, 7, 12, 20))
        scene.fill(army, count)
        only = rng.randrange(5) if rng.random() < 0.15 else None    # many of a type
        for u in range(20):
            t = s.get(ARMY, army, 0x12 + u * 32) if only is None else only
            full = s.word(TYPES + t * 0x28 + 0x1A)
            s.set(ARMY, army, 0x12 + u * 32, t)
            if u < count:
                s.set(ARMY, army, 0x14 + u * 32, max(1, int(full * rng.choice((0.03, 0.3, 0.5, 0.8, 1, 1)))))
        s.set(ARMY, army, 0xE, rng.choice((0, 40, 55, 62, 75, 90)))
        if rng.random() < 0.15:                                     # so low that a few losses decide
            s.set(ARMY, army, 0xE, 0)
        for field, choices in ((0xA, (-3, 0, 60, 4000)), (0xC, (0, 77, 1000))):
            s.set(ARMY, army, field, rng.choice(choices))
    if rng.random() < 0.15:                                         # shots that hit hard
        for t in range(5):
            s.word(TYPES + t * 0x28 + 0x20, rng.choice((150, 400)))
    if rng.random() < 0.3:                                          # other units than archers can shoot, or nobody
        choices = rng.choice(((0,), (0, 6, 12)))
        for t in range(5):
            s.word(TYPES + t * 0x28 + 0x1C, rng.choice(choices))
    for n in (scene.nation, other):
        s.set(NATION, n, 0x48C, rng.choice((0, 5, 20)))
        s.set(NATION, n, 0x48E, rng.choice((0, 7, 30)))
        s.set(NATION, n, 0x440, rng.choice((300, 520, 700, 985)))
        s.set(NATION, n, 0x446, rng.choice((3, 8, 12, 30)))
        s.set(NATION, n, 0x44C, rng.choice((0, 7, 400, 3000)))
        s.set32(NATION, n, 0x430, rng.choice((900, 50000, 400000)))
    if rng.random() < 0.5:
        a, d = d, a
    if rng.random() < 0.3:                                          # a strong enemy elsewhere, who may still offer peace
        for i in range(2):
            if len(scene.armies) > 2 + i:
                s.set(ARMY, scene.armies[2 + i], 4, rng.choice((scene.nation, other)))
    for i, value in enumerate((a, d)):
        s.word(WORDS_AT + i * 2, value)
    s.image[IN_BATTLE - START] = s.image[FIGHTING - START] = 0
    return True


class Player:
    """Chooses orders from what it sees in the original's battle."""

    def __init__(self, rng, battle, kind):
        self.rng, self.b, self.kind, self.queue, self.left = rng, battle, kind, [], rng.choice((15, 40, 90))
        self.passive = rng.random() < 0.15                          # leaves it to the enemy to come

    def next(self):
        rng, b = self.rng, self.b
        if self.queue:
            return self.queue.pop(0)
        self.left -= 1
        if self.left < 0:
            return None
        if self.passive:
            return ["end"]
        roll = rng.random()
        if self.kind == "led" and roll < 0.5 or roll < 0.02:
            return ["lead"]
        if roll < 0.03:
            return ["start"]                                        # as if the battle had been saved and loaded
        if roll < 0.05:
            return [rng.choice(("own units", "enemy units", "moves"))]
        if roll < 0.06:
            changes = [["pauses change", rng.randrange(2), rng.randrange(2), rng.randrange(2)] for _ in range(rng.randrange(6))]
            self.queue = [*changes, [rng.choice(("pauses ok", "pauses ok", "cancel"))]]
            return ["pauses"]
        if roll < 0.064:
            return ["surrender"]
        if roll < 0.16:
            return ["end"]
        side, fighting = b.word(SIDE), b.o.u.mem_read(FIGHTING, 1)[0]
        own = [b.unit(u) for u in range(side * 20, side * 20 + 20) if b.unit(u)[4] > 0]
        foes = [b.unit(u) for u in range(20 - side * 20, 40 - side * 20) if b.unit(u)[4] > 0]
        if not own or not foes:
            return ["end"]
        u = rng.choice([x for x in own if x[7] > 0] or own)
        distance = lambda x: max(abs(x[0] - u[0]), abs(x[1] - u[1]))
        near = min(foes, key=distance)
        square = lambda: [rng.randrange(14), rng.randrange(12)]
        self.queue = []
        if not fighting:
            place = [rng.randrange(14), rng.randrange(4) + (0 if side == 0 else 8)]
            self.queue.append(["click", *place, 0])
            if rng.random() < 0.2:
                self.queue.append(["click", *near[:2], rng.randrange(2)])
        elif distance(near) == 1 and rng.random() < 0.6:
            self.queue += [["click", *near[:2], 1]] * rng.randrange(3) + [["click", *near[:2], 0]]
        elif distance(near) <= 4 and rng.random() < 0.6:
            self.queue += [["click", *near[:2], 1]] * rng.randrange(1, 4)
        elif rng.random() < 0.7:                                    # towards the enemy
            step = lambda i: max(0, min((13, 11)[i], near[i] + rng.randrange(-1, 2)))
            self.queue.append(["click", step(0), step(1), 0])
        else:
            self.queue.append(["click", *square(), 0])
        if rng.random() < 0.1:
            self.queue.append(["click", *rng.choice(own)[:2], 1])
        return ["click", *u[:2], 0]


def after(rng, battle):
    """The dialogs that follow a battle."""
    yield ["result"]
    yield ["result ok"]
    if battle.window is TERMS:
        for _ in range(rng.randrange(8)):
            yield ["terms change", rng.randrange(2), rng.randrange(2)]
    if battle.window:
        yield [rng.choice(("terms ok", "terms ok", "cancel"))]


def compare(original, port, data_path, path, case, kind):
    """Returns (orders given, battle ended, events, what went wrong or "")."""
    rng = random.Random(f"battle {case} {Path(path).stat().st_size}")
    original.reset(fill(-1))
    original.load_data(data_path.read_bytes())
    original.load_game(Path(path).read_bytes())
    s = State(original.state(), START)
    if rng.random() < 0.2 and kind != "saved":
        stress(rng, s)
    if not arrange(kind, rng, s):
        return None
    s.image[INTERRUPTED - START] = 0                                # as when the program starts
    seed = rng.getrandbits(32)
    before = original.state()
    words = [(START + i, struct.unpack_from("<h", s.image, i)[0]) for block in range(0, END - START, 256)
             if before[block:block + 256] != s.image[block:block + 256]
             for i in range(block, min(block + 256, END - START), 2) if before[i:i + 2] != s.image[i:i + 2]]
    original.poke(START, bytes(s.image))
    original.poke(SEED, struct.pack("<I", seed))
    original.events = []
    original.show_windows()
    # The original puts the information window next to the map; the port leaves windows to its caller.
    nations = [original.word(0x47C1F0 + original.word(WORDS_AT + i * 2) * 0x290) for i in (0, 1)]
    human = next((n for n in nations if original.u.mem_read(0x474B00 + n * 0x494, 1)[0]), nations[1])
    at = 0x474AEE + human * 0x494
    original.hidden[at] = bytes(original.u.mem_read(at, 4))
    original.hidden[at + 4] = bytes(original.u.mem_read(at + 4, 4))
    limit = 400 if rng.random() < 0.5 else 4000                     # for the computer playing by itself
    original.take_over = take_over = {*(rng.randrange(limit) for _ in range(6)), *range(limit, 60000)}
    battle, orders, seen, error = Battle(original), [], [], ""

    def give(order):
        orders.append(order)
        battle.do(order)
        seen.append(([*battle.view()], sha(original.state()), len(original.events)))

    ended = lambda: "battle ends" in original.events
    try:
        give(["start"])
        player = Player(rng, battle, kind)
        while not ended() and (order := player.next()):
            give(order)
        if ended():
            for order in after(rng, battle):
                give(order)
    except Exception as e:
        error = str(e) or type(e).__name__
    request = dict(op="battle", fill=-1, data=str(data_path), file=path, seed=seed, words=words)
    request["asked"] = original.peeks
    planned = sorted(t for t in take_over if t <= original.peeks)
    reply = port.ask(**request, orders=orders, **{"take over": planned})
    steps = reply["steps"]
    outcome = lambda text: (len(seen), ended(), original.events, text)
    for i, (view, state, events) in enumerate(seen):
        where = f"{kind} {case}, order {i} {orders[i]}"
        if i >= len(steps):
            return outcome(f"{where}: the port stopped, {reply.get('stopped')}")
        if reply["events"][:steps[i][2]] != original.events[:events]:
            k = next(k for k, (a, b) in enumerate(zip([*original.events, None], [*reply["events"], None])) if a != b)
            return outcome(f"{where}: event {k} differs, {original.events[k:k + 3]} and {reply['events'][k:k + 3]}")
        if "battle ends" in original.events[:events]:                # the map closes, whatever its title says
            view[0] = steps[i][0][0]
        if steps[i][0] != view:
            return outcome(f"{where}: on show {view} and {steps[i][0]}")
        if steps[i][1] != state:
            with tempfile.TemporaryDirectory() as d:
                port.ask(**request, orders=orders[:i + 1], dump=f"{d}/state", **{"take over": planned})
                other = Path(d, "state").read_bytes()
            return outcome(f"{where}: state differs" + (f", {differences(original.state(), other)}" if i == len(seen) - 1 else ""))
    if error:
        same = len(steps) == len(seen) and "stopped" in reply
        return outcome("" if same else f"{kind} {case}, order {len(seen)} {orders[-1]}: the original stopped, {error}; port {reply.get('stopped')}")
    return outcome("")


def work(job):
    dll, cases, coverage, fail_fast = job
    original, port, results, requests = Original(), Port(dll), {}, Counter()
    data_path = private_file("Imperial Conquest 2.dat", DATA_SHA256)
    if coverage:
        original.watch()
    for path, case, kind in cases:
        outcome = compare(original, port, data_path, path, case, kind)
        if outcome is None:
            continue
        orders, ended, events, wrong = outcome
        row = results.setdefault(kind, [0, 0, 0, 0, ""])
        for i, value in enumerate((1, orders, ended, bool(wrong))):
            row[i] += value
        row[4] = row[4] or wrong
        requests.update(events)
        if wrong and fail_fast:
            break
    port.close()
    return results, requests, original.blocks if coverage else {}


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--saves", nargs="+", required=True)
    parser.add_argument("--probe", default=PROBE)
    parser.add_argument("--limit", type=int, default=100, help="use at most this many saves")
    parser.add_argument("--games", type=int, default=600)
    parser.add_argument("--only", choices=KINDS)
    parser.add_argument("--first", type=int, default=0, help="number of the first game")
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
    in_battle = find_battles(find_saves(a.saves), 20) if "saved" in kinds else []
    if not in_battle:
        kinds = [k for k in kinds if k != "saved"]
    cases = []
    for i in range(a.first, a.first + a.games):
        kind = kinds[i % len(kinds)]
        pool = in_battle if kind == "saved" else saves
        cases.append((pool[i // len(kinds) % len(pool)], i, kind))
    random.Random(3).shuffle(cases)
    parts = a.jobs * (1 if a.fail_fast else 4)
    jobs = [(str(a.probe), cases[i::parts], a.coverage, a.fail_fast) for i in range(parts) if cases[i::parts]]
    total, requests, blocks = {}, Counter(), {}
    with ProcessPoolExecutor(a.jobs) as pool:
        for results, heard, ran in pool.map(work, jobs):
            requests += heard
            blocks.update(ran)
            for kind, row in results.items():
                sums = total.setdefault(kind, [0, 0, 0, 0, ""])
                for i in range(4):
                    sums[i] += row[i]
                sums[4] = sums[4] or row[4]
    for kind in kinds:
        games, orders, ended, failures, example = total.get(kind, [0, 0, 0, 0, ""])
        print(f"{'FAIL' if failures else 'ok  '} battle {kind}: {games - failures}/{games} battles, {orders} orders, {ended} fought to the end"
              f"{'  ' + example if example else ''}")
    sounds = {"sound 1": "steps", "sound 3": "volleys of archers", "sound 4": "of others", "sound 5": "attacks and targets"}
    print(", ".join(f"{requests[k]} {v}" for k, v in sounds.items()))
    if a.coverage:
        m2.FUNCTIONS = FUNCTIONS
        count, missing = m2.unreached(blocks)
        print(f"instructions reached: {count - len(missing)}/{count}")
        for function in FUNCTIONS:
            gap = [f"{at:x}" for f, at in missing if f == function]
            if gap:
                print(f"  {function:#x}: {' '.join(gap)}")
    return any(row[3] for row in total.values())


def find_battles(saves, enough):
    """Some saves made during a battle, tried in the original's own loader."""
    original, found = Original(), []
    for path in random.Random(2).sample(saves, len(saves)):
        if len(found) == enough:
            break
        original.reset(fill(0))
        try:
            original.load_game(Path(path).read_bytes())
        except Exception:
            continue
        if original.u.mem_read(IN_BATTLE, 1)[0] == 1:
            found.append(path)
    return found


if __name__ == "__main__":
    sys.exit(main())
