"""Compares the port with the original program for milestone M3, the player's and computer's orders.

  python3 harness/m3.py --saves DIR ... [--games N] [--coverage]

Each game gets a series of random but plausible orders, run by the original's own code and by the port. After every order the
whole state, the unit map's selection, and all questions, refusals and other requests are compared. Prints no save names.
Exit 1 on any difference.
"""
import argparse
import random
import struct
import sys
from collections import Counter
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import m2
from m1 import PROBE, Port, find_saves, sha
from m2 import ARMY, CITY, FLEET, NATION, State, cell, stress
from original import DATA_SHA256, END, MAP_WINDOW, SEED, START, Original, fill, private_file

RULES = {"walk": 0x44D734, "sail": 0x44E094, "storm": 0x44B27C, "fight": 0x44AEE4, "sink": 0x44B5D0, "embark": 0x44B79C,
         "land": 0x44B840, "peace": 0x450C68}
CLICK = 0x446420
MAP = {"join armies": 0x4472FC, "join fleets": 0x447A48, "disband": 0x4476AC,
       "scuttle": 0x447E34}
FUNCTIONS = (*RULES.values(), CLICK, 0x4466CC, 0x446CA4, *MAP.values(), 0x44D420, 0x44D31C, 0x44DD70, 0x44DCAC, 0x44B230, 0x44BB18, 0x44BA1C, 0x44BD2C,
             0x44C528, 0x44A930, 0x44AA54, 0x44A8CC, 0x44F6D8, 0x44F8FC, 0x44ACB4, 0x449F08, 0x4492C0, 0x44939C, 0x449D64,
             0x449DD8, 0x4492A0, 0x448F3C, 0x448E74, 0x448F18, 0x446D9C, 0x446E24, 0x446EAC, 0x446EF4)


def units(s, table, owner=None):
    count = s.word(0x4A0324 if table is ARMY else 0x4A0326)
    at = 4 if table is ARMY else 8
    return [i for i in range(count) if s.get(table, i, at) >= 0 and (owner is None or s.get(table, i, at) == owner)
            and (table is ARMY or s.get(table, i, 0xA) == -1)]


def place(s, table, i):
    at = 0xE if table is CITY else 0
    return s.get(table, i, at), s.get(table, i, at + 2)


def put(rng, s, table, i, near, codes, reach=1):
    """Moves a unit to a free cell close to a place. Returns whether there was one."""
    x, y = near
    free = [(x + dx, y + dy) for dx in range(-reach, reach + 1) for dy in range(-reach, reach + 1)
            if 0 <= x + dx < 320 and 0 <= y + dy < 140 and s.word(cell(x + dx, y + dy)) in codes]
    if not free:
        return False
    covered = 8 if table is ARMY else 0x18
    if s.get(table, i, covered) < 0:
        return False
    old, new = place(s, table, i), rng.choice(free)
    sign = s.word(cell(*old))
    s.word(cell(*old), s.get(table, i, covered))
    s.set(table, i, covered, s.word(cell(*new)))
    s.word(cell(*new), sign)
    s.set(table, i, 0, new[0])
    s.set(table, i, 2, new[1])
    if table is FLEET and s.get(FLEET, i, 0x16) >= 0:
        s.set(ARMY, s.get(FLEET, i, 0x16), 0, new[0])
        s.set(ARMY, s.get(FLEET, i, 0x16), 2, new[1])
    return True


def share_out(rng, s, nation):
    """Now and then changes who owns what, so that nations are close to losing everything. Rewrites the city lists."""
    owner = [s.get(CITY, c, 0x12) for c in range(334)]
    victim = rng.choice([n for n in range(16) if n != nation and s.get(NATION, n, 0x444) >= 0] or [nation])
    heir = nation if rng.random() < 0.5 else rng.choice([n for n in range(16) if n != victim])
    keep, whole_map = rng.choice((3, 6, 7, 8, 12)), rng.random() < 0.1
    capital = s.get(NATION, victim, 0x444)
    held = [c for c in range(334) if owner[c] == victim and c != capital]
    rng.shuffle(held)
    for c in range(334):
        if c in held[keep - 1:] or (whole_map and owner[c] != victim):
            owner[c] = heir
    name = lambda c: bytes(s.image[CITY[0] + c * 0x22 - s.start:][:14]).split(b"\0")[0]
    for n in range(16):
        cities = sorted((c for c in range(334) if owner[c] == n), key=name)
        if len(cities) != s.get(NATION, n, 0x446) or n in (victim, heir):
            s.set(NATION, n, 0x446, len(cities))
            for i, c in enumerate([*cities, -1]):
                s.set(NATION, n, 0x48 + i * 2, c)
    for c in range(334):
        if owner[c] != s.get(CITY, c, 0x12):
            s.set(CITY, c, 0x12, owner[c])
    s.set(NATION, victim, 0x440, rng.choice((300, 401, 420, 600, 900)))
    for n in range(16):
        s.set(NATION, n, 0x46, rng.getrandbits(16))
    return victim


def prepare(rng, s):
    """Gives the current nation something to do: units with moves, enemies close by, sometimes a human player."""
    owners = Counter(s.get(ARMY, a, 4) for a in units(s, ARMY))
    if not owners:
        return
    nation = rng.choice(list(owners))
    s.word(0x4A0320, nation)
    for n in range(16):
        s.set(NATION, n, 0x490, rng.random() < (0.6 if n == nation else 0.08))
        if rng.random() < 0.5 and n != nation:
            relation = rng.choice((3, 3, 3, 2, 1, 0, -4))
            s.set(NATION, n, 0x26 + nation * 2, relation)
            s.set(NATION, nation, 0x26 + n * 2, relation)
    s.word(0x4A0328, -1)
    s.word(0x4A032A, -1)
    armies, fleets, land, sea = units(s, ARMY), units(s, FLEET), range(2, 12), (0, 1)
    rng.shuffle(armies)
    # A few cells on the very edge of the map, and on both sides of a coast.
    places = [place(s, CITY, rng.randrange(334)) for _ in range(6)] + [place(s, ARMY, a) for a in armies[:4]]
    places += [(rng.randrange(320), 1), (1, rng.randrange(140))]
    if rng.random() < 0.5:
        victim = share_out(rng, s, nation)
        relation = rng.choice((3, 3, 0))
        s.set(NATION, victim, 0x26 + nation * 2, relation)
        s.set(NATION, nation, 0x26 + victim * 2, relation)
        capital = s.get(NATION, victim, 0x444)
        targets = [c for c in range(334) if s.get(CITY, c, 0x12) == victim]
        if capital >= 0:
            places += [place(s, CITY, capital)] * 6
        for a in armies[:rng.randrange(6)]:             # besiegers
            c = capital if capital >= 0 and rng.random() < 0.5 else rng.choice(targets or [0])
            s.set(CITY, c, 0x16, rng.choice((20, 50)))
            s.set(CITY, c, 0x14, rng.choice((victim, victim, nation)))
            s.set(CITY, c, 0x1A, rng.choice((0, 30, 140)))
            if s.get(ARMY, a, 8) >= 0:
                s.set(ARMY, a, 4, nation)
                put(rng, s, ARMY, a, place(s, CITY, c), land)
                s.set(ARMY, a, 0xE, 95)
    if rng.random() < 0.5:
        for n in range(16):
            for other in range(n):
                relation = rng.choice((-3, 0, 1, 2, 2, 3, 3))
                s.set(NATION, n, 0x26 + other * 2, relation)
                s.set(NATION, other, 0x26 + n * 2, relation)
    big, small = rng.random() < 0.4, rng.random() < 0.3
    for a in armies:
        if rng.random() < 0.6:
            put(rng, s, ARMY, a, rng.choice(places), land, rng.choice((1, 2, 4)))
        s.set(ARMY, a, 6, rng.choice((0, 1, 3, 10, 40)))
        if rng.random() < 0.3 and s.get(ARMY, a, 8) >= 0:
            s.set(ARMY, a, 4, nation)
        for u in range(20):
            if s.get(ARMY, a, 0x14 + u * 32) > 0:
                s.set(ARMY, a, 0x14 + u * 32, rng.choice((100, 600) if small else (3000, 9000) if big else (100, 900, 3000, 9000)))
        s.set(ARMY, a, 0xC, rng.choice((0, 40, 499, 700, 1500)))
    for f in range(s.word(0x4A0326), rng.choice((0, 10))):      # more fleets than most saves have
        x, y = next((q for q in ((rng.randrange(20, 200), rng.randrange(20, 120)) for _ in range(500))
                     if s.word(cell(*q)) == 0), (0, 0))
        if s.word(cell(x, y)):
            break
        for field, value in zip(range(0, 26, 2), (x, y, -1, -1, rng.choice((nation, nation, rng.randrange(16))), -1, 9, 40, 20,
                                                 30, 90, -1, 0)):
            s.set(FLEET, f, field, value)
        s.word(cell(x, y), 316 + s.get(FLEET, f, 8))
        s.word(0x4A0326, f + 1)
        fleets.append(f)
    harbours = [p for p in places if any(s.word(cell(min(319, max(0, p[0] + i)), min(139, max(0, p[1] + j)))) in sea
                                         for i in (-2, 0, 2) for j in (-2, 0, 2))] or places
    own = [place(s, ARMY, a) for a in armies if s.get(ARMY, a, 4) == nation and s.get(ARMY, a, 8) >= 0]
    own += [place(s, CITY, c) for c in range(334) if s.get(CITY, c, 0x12) == nation][:10]
    rng.shuffle(own)
    beside = [f for f in fleets if own and rng.random() < 0.5
              and any(put(rng, s, FLEET, f, p, sea) for p in rng.sample(own, min(6, len(own))))]
    for f in beside:                                    # next to the player's own armies and cities
        if s.get(FLEET, f, 0x16) < 0:
            s.set(FLEET, f, 8, nation)
            s.word(cell(*place(s, FLEET, f)), 316 + nation)
    for f in fleets:
        if f not in beside and rng.random() < 0.8:
            put(rng, s, FLEET, f, rng.choice(harbours), sea, rng.choice((1, 2, 3, 6)))
        s.set(FLEET, f, 0xC, rng.choice((0, 2, 30, 60)))
        s.set(FLEET, f, 0x12, rng.choice((3, 25, 41, 60, 100)))
        if rng.random() < 0.5 and s.get(FLEET, f, 0x16) < 0:
            s.set(FLEET, f, 8, nation)
    for f in fleets:                                    # some already carry an army
        ashore = [a for a in armies if s.get(ARMY, a, 8) >= 0]
        if s.get(FLEET, f, 0x16) >= 0 or len(ashore) < 3 or rng.random() < 0.6:
            continue
        a = rng.choice(ashore)
        s.word(cell(*place(s, ARMY, a)), s.get(ARMY, a, 8))
        for field, value in zip((0, 2, 4, 8), (*place(s, FLEET, f), s.get(FLEET, f, 8), -1)):
            s.set(ARMY, a, field, value)
        s.set(FLEET, f, 0x16, a)
    s.set32(NATION, nation, 0x438, rng.choice((-400, 300, 9000)))
    for c in range(334):
        s.set(CITY, c, 0x1A, s.get(CITY, c, 0x1A) // rng.choice((1, 1, 4)))


def orders(rng, s, count):
    """Orders for both halves of the comparison. Units may be gone by the time an order runs; that is fine."""
    nation, armies, fleets = s.word(0x4A0320), units(s, ARMY), units(s, FLEET)
    mine = units(s, ARMY, nation) or armies
    ships = units(s, FLEET, nation)

    everything = ([place(s, ARMY, a) for a in armies] + [place(s, FLEET, f) for f in fleets]
                  + [place(s, CITY, c) for c in range(334)])

    def near(where, reach):
        return [min(319, max(0, where[0] + rng.randrange(-reach, reach + 1))),
                min(139, max(0, where[1] + rng.randrange(-reach, reach + 1)))]

    def target(where):
        """A unit or city close to a place, or just a cell."""
        close = [p for p in everything if 0 < max(abs(p[0] - where[0]), abs(p[1] - where[1])) <= 6]
        return list(rng.choice(close)) if close and rng.random() < 0.6 else near(where, rng.choice((1, 3, 12)))

    result = []
    while len(result) < count:
        yes = rng.randrange(4) > 0
        a = rng.choice(mine)
        aboard = s.get(ARMY, a, 8) < 0
        kind = rng.choice(("walk", "storm", "fight", "sail", "sink", "embark", "land", "peace", *["map"] * 8))
        if kind == "walk" and not aboard:
            result.append([kind, yes, a, *target(place(s, ARMY, a))])
        elif kind == "storm" and not aboard:
            enemy = [c for c in range(334) if s.get(CITY, c, 0x12) != s.get(ARMY, a, 4)]
            close = [c for c in enemy if max(abs(p - q) for p, q in zip(place(s, CITY, c), place(s, ARMY, a))) < 12]
            capitals = [c for c in close if any(s.get(NATION, n, 0x444) == c for n in range(16))]
            result.append([kind, yes, a, rng.choice(capitals if capitals and rng.random() < 0.6 else close or enemy)])
        elif kind == "fight" and not aboard:
            enemy = [b for b in armies if s.get(ARMY, b, 4) != s.get(ARMY, a, 4) and s.get(ARMY, b, 8) >= 0]
            if enemy:
                result.append([kind, yes, a, rng.choice(enemy)])
        elif kind == "sail" and ships:
            f = rng.choice(ships)
            result.append([kind, yes, f, *target(place(s, FLEET, f))])
        elif kind == "sink" and ships:
            enemy = [g for g in fleets if s.get(FLEET, g, 8) != nation]
            if enemy:
                result.append([kind, yes, rng.choice(ships), rng.choice(enemy)])
        elif kind == "embark" and ships and not aboard:
            free = [f for f in ships if s.get(FLEET, f, 0x16) < 0]
            if free:
                result.append([kind, yes, a, rng.choice(free)])
        elif kind == "land" and ships:
            full = [f for f in ships if s.get(FLEET, f, 0x16) >= 0]
            if full:
                f = rng.choice(full)
                result.append([kind, yes, f, *place(s, FLEET, f)])
        elif kind == "peace":
            result.append([kind, yes, *rng.sample(range(16), 2)])
        elif kind == "map":
            table, unit = (FLEET, rng.choice(ships)) if ships and rng.random() < 0.5 else (ARMY, a)
            button = lambda: int(rng.random() < 0.15)
            pairs = [(p, q) for p in [place(s, ARMY, i) for i in mine] + [place(s, FLEET, i) for i in ships]
                     for q in everything if max(abs(p[0] - q[0]), abs(p[1] - q[1])) == 1]
            where = place(s, table, unit)
            shores = [(p, [p[0] + i, p[1] + j]) for f in ships if s.get(FLEET, f, 0x16) >= 0 for p in [place(s, FLEET, f)]
                      for i in (-1, 0, 1) for j in (-1, 0, 1) if s.word(cell(p[0] + i, p[1] + j)) in range(2, 12)]
            if shores and rng.random() < 0.15:          # an army aboard is told to land, or to join another
                where, beside = rng.choice(shores)
                result += [["click", yes, *where, 0], ["join armies", yes] if rng.random() < 0.2 else ["click", yes, *beside, 0]]
                continue
            if pairs and rng.random() < 0.6:            # a unit and something right next to it
                where, beside = rng.choice(pairs)
                result.append(["click", yes, *where, button()])
                what = rng.choice(("click", "click", "join armies", "join fleets"))
                result.append([what, yes, *([*beside, button()] if what == "click" else ())])
                continue
            result.append(["click", yes, *where, button()])
            for _ in range(rng.randrange(1, 4)):
                what = rng.choice(("click", "click", "click", "click", "join armies", "join fleets", "disband", "scuttle"))
                result.append([what, rng.randrange(4) > 0, *([*target(where), button()] if what == "click" else ())])
    return result[:count]


FOCUS = ("board", "join", "disband", "capital", "conquest", "world", "supply", "dock", "scuttle", "edge", "allies", "load", "battle", "march")


def focus(rng, s, kind):
    """Sets up one particular situation after prepare(), and returns the orders that lead into it."""
    nation, yes = s.word(0x4A0320), rng.random() < 0.85
    armies = [a for a in units(s, ARMY) if s.get(ARMY, a, 8) >= 0]
    if len(armies) < 3:
        return []
    rng.shuffle(armies)
    a, b, land, sea = armies[0], armies[1], range(2, 12), (0, 1)

    def give(table, i, owner):
        first = 200 if table is ARMY else 316
        s.set(table, i, 4 if table is ARMY else 8, owner)
        s.word(cell(*place(s, table, i)), first + owner)

    def troops(army, sizes):
        for u in range(20):
            s.set(ARMY, army, 0x14 + u * 32, 0)
        for u, size in enumerate(sizes):
            s.set(ARMY, army, 0x14 + u * 32, size)
            s.set(ARMY, army, 0x12 + u * 32, rng.randrange(5))

    def city_by(codes):
        """A city with a free cell of some kind next to it."""
        near = lambda c: any(s.word(cell(place(s, CITY, c)[0] + i, place(s, CITY, c)[1] + j)) in codes
                             for i in (-1, 0, 1) for j in (-1, 0, 1))
        return rng.choice([c for c in range(334) if near(c)])

    def fleet_by(near, owner):
        """A fleet on the water next to a place, new if need be."""
        free = [(near[0] + i, near[1] + j) for i in (-1, 0, 1) for j in (-1, 0, 1)
                if s.word(cell(near[0] + i, near[1] + j)) in sea]
        f = s.word(0x4A0326)
        if not free or f > 98:
            return -1
        x, y = rng.choice(free)
        s.word(0x4A0326, f + 1)
        for field, value in zip(range(0, 26, 2), (x, y, -1, -1, owner, -1, 9, 40, 20, rng.choice((3, 40, 51, 100)), 90, -1,
                                                 s.word(cell(x, y)))):
            s.set(FLEET, f, field, value)
        s.word(cell(x, y), 316 + owner)
        return f

    def beside(what, c):
        return put(rng, s, ARMY, what, place(s, CITY, c), land)

    def click(table, i):
        return ["click", yes, *place(s, table, i), 0]

    s.set(NATION, nation, 0x490, kind != "supply" or rng.random() < 0.5)
    give(ARMY, a, nation)
    s.set(ARMY, a, 6, 40)
    s.set(ARMY, a, 0xE, 95)
    if kind in ("board", "scuttle", "dock"):
        c = city_by(sea)
        if not beside(a, c):
            return []
        f = fleet_by(place(s, ARMY, a), nation)
        if f < 0:
            return []
        s.set(FLEET, f, 0x12, 40)
        troops(a, [rng.choice((9900, 10499, 10500, 3000)), 10000 - rng.choice((0, 1, 500))])
        orders = [click(ARMY, a), click(FLEET, f)]
        if kind == "scuttle":
            s.give(c, nation)
            s.word(cell(*place(s, CITY, c)), 20 + nation)
            return [click(FLEET, f), ["scuttle", yes]]
        if kind == "dock":
            enemy = (nation + 1 + rng.randrange(15)) % 16
            if rng.random() < 0.6:
                s.give(c, enemy)
                s.word(cell(*place(s, CITY, c)), 20 + enemy)
            g = fleet_by(place(s, FLEET, f), enemy)
            if g >= 0 and rng.random() < 0.4:           # too small for luck to matter: an exact tie
                for fleet in (f, g):
                    s.set(FLEET, fleet, 0x12, 3)
                    s.set(FLEET, fleet, 0x14, 30)
                s.set(CITY, c, 0x12, nation)
            return [click(FLEET, f), click(FLEET, g)] if g >= 0 else []
        return orders + [["click", yes, *place(s, ARMY, a), 0], ["join armies", yes]]
    if kind == "join":
        give(ARMY, b, nation)
        if not put(rng, s, ARMY, b, place(s, ARMY, a), land):
            return []
        many = rng.random() < 0.3
        troops(a, [2000] * 11 if many else [9500] * rng.choice((4, 5)))
        troops(b, [1500] * rng.choice((9, 10)) if many else [9500] * 5 + [rng.choice((2500, 5000, 5001))])
        return [click(ARMY, a), ["join armies", yes], click(ARMY, a)]
    if kind in ("disband", "supply"):
        c = city_by(land)
        if not beside(a, c):
            return []
        other = nation if kind == "disband" or rng.random() < 0.6 else (nation + 3) % 16
        s.give(c, other)
        s.word(cell(*place(s, CITY, c)), 20 + other)
        if other != nation:
            s.set(NATION, nation, 0x26 + other * 2, rng.choice((0, 1, 2)))
        s.set(CITY, c, 0x18, rng.choice((0, 77, 800)))
        s.set(ARMY, a, 0xA, rng.choice((0, 13, 300)))
        s.set(ARMY, a, 0xC, rng.choice((0, 33, 499, 500, 1000, 1001, 1600)))
        return [click(ARMY, a), ["disband", yes]] if kind == "disband" else [["walk", yes, a, *place(s, CITY, c)]]
    if kind == "edge":
        top = [(x, 0) for x in range(1, 319) if s.word(cell(x, 0)) in land and s.word(cell(x, 1)) in land]
        left = [(0, y) for y in range(1, 139) if s.word(cell(0, y)) in land and s.word(cell(1, y)) in land]
        x, y = rng.choice(top + left)
        return [["walk", yes, a, x, y]] if put(rng, s, ARMY, a, (max(x, 1), max(y, 1)), land, rng.choice((0, 3))) else []
    if kind == "march":                                 # a computer nation's army runs out of moves
        s.set(NATION, nation, 0x490, 0)
        s.set(ARMY, a, 6, rng.randrange(1, 9))
        x, y = place(s, ARMY, a)
        return [["walk", yes, a, min(318, max(1, x + rng.choice((-14, 0, 14)))), min(138, max(1, y + rng.choice((-14, 5, 14))))]]
    if kind == "load":                                  # a computer nation boards with more than the ships can take
        s.set(NATION, nation, 0x490, 0)
        f = fleet_by(place(s, CITY, city_by(sea)), nation)
        if f < 0:
            return []
        ships = s.get(FLEET, f, 0x12)
        troops(a, [ships * 250, ships * 250 + rng.choice((0, 1, ships)), 900])
        if rng.random() < 0.5:
            s.set(ARMY, a, 0x14 + 2 * 32, 0)
        return [["embark", yes, a, f]]
    if kind == "battle":                                # computer nations fight
        other = rng.choice([n for n in range(16) if n != nation and s.get(NATION, n, 0x444) >= 0] or [(nation + 1) % 16])
        for n in (nation, other):
            s.set(NATION, n, 0x490, 0)
            s.set(NATION, n, 0x440, rng.choice((525, 526, 800)))
            for c in s.cities(n)[rng.choice((7, 8, 9)):]:
                s.give(c, next(i for i in range(16) if i not in (nation, other)))
        give(ARMY, b, other)
        s.set(ARMY, b, 0xE, 80)
        for army in (a, b):
            troops(army, [rng.randrange(2000, 9000) for _ in range(rng.randrange(3, 12))])
            s.set(ARMY, army, 0xA, rng.choice((0, 300, 2000)))
        return [["fight", yes, a, b]]
    if kind == "allies":
        winner, loser = rng.sample(range(16), 2)
        for n in range(16):
            for one in (winner, loser):
                if n != one:
                    relation = rng.choice((1, 2, 2, 3, 3))
                    s.set(NATION, n, 0x26 + one * 2, relation)
                    s.set(NATION, one, 0x26 + n * 2, relation)
            s.set(NATION, n, 0x46, rng.getrandbits(16))
        s.set(NATION, loser, 0x44C, rng.choice((40, 900, 9000)))
        return [["peace", yes, winner, loser]]
    # What is left is about taking cities.
    victims = [n for n in range(16) if n != nation and s.get(NATION, n, 0x444) >= 0 and s.get(NATION, n, 0x446) > 8]
    if not victims:
        return []
    victim = rng.choice(victims)
    capital = s.get(NATION, victim, 0x444)
    held = [c for c in s.cities(victim) if c != capital]
    rng.shuffle(held)
    if kind == "world":
        name = lambda c: bytes(s.image[CITY[0] + c * 0x22 - s.start:][:14]).split(b"\0")[0]
        held = held[:3]
        for n in range(16):
            cities = sorted({nation: set(range(334)) - {capital, *held}, victim: {capital, *held}}.get(n, ()), key=name)
            s.set(NATION, n, 0x446, len(cities))
            for i, c in enumerate([*cities, -1]):
                s.set(NATION, n, 0x48 + i * 2, c)
            for c in cities:
                s.set(CITY, c, 0x12, n)
    else:
        keep = rng.choice((6, 7, 8, 11)) if kind == "capital" else rng.choice((4, 5, 6))
        for c in held[keep - 1:]:
            s.give(c, (victim + 5) % 16 if (victim + 5) % 16 != nation else nation)
        held = held[:keep - 1]
    if held and kind == "conquest" and rng.random() < 0.5:
        c = held[0]
    else:
        c = capital
    s.set(NATION, victim, 0x440, rng.choice((300, 415, 416, 640, 640, 900)))
    s.set(NATION, victim, 0x490, rng.random() < 0.3)
    s.set32(NATION, victim, 0x438, rng.choice((-700, 0, 5000)))
    for near in held:
        s.set(CITY, near, 0x16, rng.choice((30, 64, 65, 80)))
        s.set(CITY, near, 0x14, rng.choice((victim, nation)))
    s.set(CITY, c, 0x14, rng.choice((victim, nation)))
    s.set(CITY, c, 0x16, 20)
    s.set(CITY, c, 0x1A, rng.choice((0, 130)))
    if kind == "capital" and rng.random() < 0.5:        # the best new capital lies exactly at the least distance
        x, y = place(s, CITY, capital)
        best = rng.choice(held)
        s.set(CITY, best, 0xE, x + rng.choice((10, 11)) * (1 if x < 160 else -1))
        s.set(CITY, best, 0x10, y)
        for at, value in ((0x14, victim), (0x16, 90), (0x1A, 99), (0x1C, 150)):
            s.set(CITY, best, at, value)
        s.set(NATION, victim, 0x440, 900)
    if not beside(a, c):
        return []
    troops(a, [9000] * 8)
    give(ARMY, b, victim)
    fleet_by(place(s, CITY, city_by(sea)), victim)
    return [["storm", yes, a, c]]


def run(original, order):
    """Gives one order to the original."""
    name, original.answer, *a = order
    point = lambda x, y: (x & 0xFFFF) | (y & 0xFFFF) << 16
    if name in ("walk", "sail", "land"):
        original.call(RULES[name], eax=a[0], edx=point(*a[1:]))
    elif name in RULES:
        original.call(RULES[name], eax=a[0], edx=a[1])
    elif name == "click":
        # The window works out the cell from the pixel clicked and the corner of the map it shows.
        nation = original.word(0x4A0320)
        top, left = (original.word(NATION[0] + nation * NATION[1] + at) for at in (0x486, 0x488))
        x, y, button = a
        original.call(CLICK, eax=MAP_WINDOW, ecx=button, stack=((y - top) * 32 + 30, (x - left) * 32, 0))
    else:
        original.call(MAP[name], eax=MAP_WINDOW)


def differences(state, other):
    names = [(0x474670, 0x494, 16, "nation"), (0x479590, 0x22, 334, "city"), (0x47C1EC, 0x290, 200, "army"),
             (0x49C26C, 0x1A, 100, "fleet"), (0x45E870, 0x118, 320, "map column"), (0x49F994, 0x3D, 40, "news")]
    found = []
    for i in range(0, END - START, 2):
        if state[i:i + 2] != other[i:i + 2]:
            at = START + i
            for base, size, count, name in names:
                if base <= at < base + size * count:
                    found.append(f"{name} {(at - base) // size} +{(at - base) % size:x}")
                    break
            else:
                found.append(f"{at:#x}")
    return ", ".join(found[:6]) + (f" and {len(found) - 6} more" if len(found) > 6 else "")


def work(job):
    dll, cases, coverage, fail_fast = job
    original, port = Original(), Port(dll)
    result = dict(games=0, orders=Counter(), requests=Counter(), failures=0, example="", stopped=0, edge=0, hung=0, blocks={})
    data_path = private_file("Imperial Conquest 2.dat", DATA_SHA256)
    if coverage:
        original.watch()
    for path, case, count in cases:
        rng = random.Random(f"m3 {case} {Path(path).stat().st_size}")
        original.reset(fill(-1))
        original.load_data(data_path.read_bytes())
        original.load_game(Path(path).read_bytes())
        s = State(original.state(), START)
        if case % 2:
            stress(rng, s)
        prepare(rng, s)
        seed = rng.getrandbits(32)
        # Three games in four look at one situation; the others are a jumble.
        series = focus(rng, s, FOCUS[case // 4 % len(FOCUS)]) if case % 4 else []
        series = series or orders(rng, s, count)
        before = original.state()
        words = [(START + i, struct.unpack_from("<h", s.image, i)[0]) for block in range(0, END - START, 256)
                 if before[block:block + 256] != s.image[block:block + 256]
                 for i in range(block, min(block + 256, END - START), 2) if before[i:i + 2] != s.image[i:i + 2]]
        original.poke(START, bytes(s.image))
        original.poke(SEED, struct.pack("<I", seed))
        original.events = []
        request = dict(op="orders", fill=-1, data=str(data_path), file=path, seed=seed, words=words)
        reply = port.ask(**request, orders=series)
        result["games"] += 1
        for i, order in enumerate(series):
            stopped, still = "", False
            if order[0] == "walk":
                at = ARMY[0] + order[2] * ARMY[1]
                still = [original.word(at), original.word(at + 2)] == order[3:]
            try:
                run(original, order)
            except Exception as e:
                stopped = str(e)
            result["orders"][order[0]] += 1
            done = len(reply["steps"]) > i
            if stopped and not done:
                result["stopped"] += 1      # both give up, on a division by zero or outside the memory
                break
            same = done and reply["steps"][i] == [sha(original.state()), *original.selection()]
            if "WRITE_UNMAPPED" in stopped and same and order[0] in ("walk", "click") and 0 in order[-3:]:
                result["edge"] += 1         # an army sent to the first row or column: the original fills its stack
                break
            if still and "cleanly" in stopped and same:
                result["hung"] += 1         # an army sent where it stands
                break
            got = reply["steps"][i] if done else [reply.get("stopped")]
            # The original's selection has the y of the last cell even when nothing is selected.
            if stopped or got != [sha(original.state()), *original.selection()]:
                result["failures"] += 1
                if not result["example"]:
                    import tempfile
                    with tempfile.TemporaryDirectory() as d:
                        port.ask(**request, orders=series[:i + 1], dump=f"{d}/state")
                        other = Path(d, "state").read_bytes() if Path(d, "state").exists() else original.state()
                    result["example"] = (f"game {case}, order {i} {order}: {stopped or differences(original.state(), other)}; "
                                         f"selection {original.selection()} and {got[1:]}")
                break
        else:
            if reply["events"] != original.events:
                result["failures"] += 1
                pair = next(((a, b) for a, b in zip(original.events + [None], reply["events"] + [None]) if a != b), "")
                result["example"] = result["example"] or f"game {case}: requests differ, {pair}"
        result["requests"].update(e if e.startswith(("refuse", "confirm")) else e.split()[0] for e in original.events)
        if fail_fast and result["failures"]:
            break
    port.close()
    result["blocks"] = original.blocks if coverage else {}
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--saves", nargs="+", required=True)
    parser.add_argument("--probe", default=PROBE)
    parser.add_argument("--limit", type=int, default=100, help="use at most this many saves")
    parser.add_argument("--games", type=int, default=1200)
    parser.add_argument("--orders", type=int, default=12)
    parser.add_argument("--coverage", action="store_true")
    parser.add_argument("--fail-fast", action="store_true", help="each worker stops at its first difference")
    parser.add_argument("--jobs", type=int, default=4)
    a = parser.parse_args()
    saves = find_saves(a.saves)
    if not saves:
        raise SystemExit("no saved games found")
    if len(saves) > a.limit:
        saves = random.Random(1).sample(saves, a.limit)
    cases = [(saves[i % len(saves)], i, a.orders) for i in range(a.games)]
    parts = a.jobs * (1 if a.fail_fast else 4)
    jobs = [(str(a.probe), cases[i::parts], a.coverage, a.fail_fast) for i in range(parts) if cases[i::parts]]
    total, blocks = None, {}
    with ProcessPoolExecutor(a.jobs) as pool:
        for r in pool.map(work, jobs):
            blocks.update(r["blocks"])
            if total is None:
                total = r
                continue
            for key in ("games", "failures", "stopped", "edge", "hung"):
                total[key] += r[key]
            total["orders"] += r["orders"]
            total["requests"] += r["requests"]
            total["example"] = total["example"] or r["example"]
    print(f"{'FAIL' if total['failures'] else 'ok  '} orders: {total['games'] - total['failures']}/{total['games']} games, "
          f"{sum(total['orders'].values())} orders; both sides stopped in {total['stopped']}, "
          f"the original crashed at the map's edge in {total['edge']} "
          f"and hung on a walk to nowhere in {total['hung']}")
    if total["example"]:
        print("     " + total["example"])
    print("orders: " + ", ".join(f"{k} {v}" for k, v in sorted(total["orders"].items())))
    print("requests: " + "; ".join(f"{k} {v}" for k, v in sorted(total["requests"].items())))
    if a.coverage:
        m2.FUNCTIONS = FUNCTIONS
        count, missing = m2.unreached(blocks)
        print(f"instructions reached: {count - len(missing)}/{count}")
        for function in FUNCTIONS:
            gap = [f"{at:x}" for f, at in missing if f == function]
            if gap:
                print(f"  {function:#x}: {' '.join(gap)}")
    return bool(total["failures"])


if __name__ == "__main__":
    sys.exit(main())
