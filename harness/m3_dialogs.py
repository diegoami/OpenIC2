"""Compares the port with the original program for the second part of milestone M3, the orders given in dialogs.

  python3 harness/m3_dialogs.py --saves DIR ... [--games N] [--only DIALOG] [--coverage]

Each case opens one of the original's dialogs in a prepared game and presses its buttons through the original's own window
code. After every button the state, the dialog's working numbers, the figures and lists it shows, and all messages are
compared with the port's. Prints no save names. Exit 1 on any difference.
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
from m3 import differences, place, put, units
from original import (CHILD, DATA_SHA256, DIALOG, END, MAP_WINDOW, SEED, START, Original, fill, private_file)

WORDS = lambda at, count: [(at + i * 2, "h") for i in range(count)]


class Window:
    """Where one of the original's dialogs keeps things, and what its buttons call."""

    def __init__(self, opener, init, controls_end, numbers, figures=(), lists=(), **buttons):
        self.opener, self.init, self.controls_end = opener, init, controls_end
        self.numbers, self.figures, self.lists, self.buttons = numbers, figures, lists, buttons


# Spin buttons name the slot of the one that changes by the small step; the other one is any other control.
ARMIES = dict(numbers=[*WORDS(0x76C, 6), (0x778, "b"), *WORDS(0x24C, 0x148), *WORDS(0x4DC, 0x148)],
              figures=(0x1DC, 0x1E4, 0x1E0, 0x1E8, 0x244, 0x248), lists=(0x1D4, 0x1D8), supplies=("spin", 0x44235C, 0x1C4),
              money=("spin", 0x442448, 0x1CC), transfer=("pick two", 0x442500, 0x4426F0), disband=("pick two", 0x4428E0, 0x442AFC),
              ok=("plain", 0x442EF8), cancel=("plain", 0x4430B0))
FLEETS = dict(numbers=[*WORDS(0x278, 2), (0x27C, "b"), *WORDS(0x244, 13), *WORDS(0x25E, 13)],
              figures=(0x1CC, 0x1D8, 0x1D0, 0x1D4, 0x1DC, 0x1E0), ships=("spin", 0x443924, 0x1B4), supplies=("spin", 0x4439DC, 0x1B8),
              money=("spin", 0x443A90, 0x1BC), ok=("plain", 0x443B48), cancel=("plain", 0x443C58))
SUPPLY = dict(numbers=[(0x27C, "b"), (0x27D, "b"), *WORDS(0x27E, 10)], figures=(0x1BC, 0x1C4, 0x1C8, 0x1CC, 0x1D4, 0x1D8), lists=(0x1F4,),
              provider=("line", 0x43FB10, 0x1F4), supplies=("spin", 0x43FC74, 0x26C), buying=("spin", 0x43FE4C, 0x1E4),
              buy=("plain", 0x43FF98), money=("spin", 0x44005C, 0x1EC), ok=("plain", 0x440234))
WINDOWS = {
    "fortify": Window(0x448004, 0x4404C0, 0x200, WORDS(0x200, 2), (0x1BC, 0x1C0, 0x1C4), change=("spin", 0x44076C, 0x1B4),
                      ok=("plain", 0x4407E4), cancel=("plain", 0x440838)),
    "repair": Window(0x4478C8, 0x440AC4, 0x204, WORDS(0x204, 2), (0x1F8, 0x1FC, 0x200), change=("spin", 0x440D28, 0x1F0),
                     ok=("plain", 0x440D9C), cancel=("plain", 0x440E04)),
    "tax": Window(None, 0x453E6C, 0x1F8, WORDS(0x1F8, 1), (0x1E4, 0x1E8, 0x1EC, 0x1F0), set=("slider", 0x45409C, 0x1F4),
                  ok=("plain", 0x4540B8), cancel=("plain", 0x4540F4)),
    "build": Window(0x45B3A8, 0x45583C, 0x1FC, WORDS(0x1FC, 2), (0x1EC, 0x1F0, 0x1F4, 0x1F8), change=("spin", 0x455A30, 0x1CC),
                    ok=("plain", 0x455A94), cancel=("plain", 0x455B90)),
    "recruits": Window(None, 0x45489C, 0x23C, None, (0x1CC, 0x1D0, 0x1E8, 0x1EC, 0x1F0), (0x228, 0x220),
                       city=("line", 0x454BDC, 0x228), type=("type", 0x454D5C, 0x1F8), change=("spin", 0x454DE0, 0x20C),
                       recruit=("plain", 0x454E78), mobilise=("pick", 0x4552A8, 0x220), disband=("pick", 0x4553B0, 0x220),
                       ok=("plain", 0x4555A0)),
    "mercenaries": Window(0x446FF4, 0x440FEC, 0x1D4, WORDS(0x1D4, 14), (0x1C4, 0x1C8), (0x1C0,), choose=("line", 0x441274, 0x1C0),
                          recruit=("plain", 0x441360), ok=("plain", 0x4416C8)),
    "politics": Window(None, 0x452B48, 0x384, WORDS(0x384, 16), propose=("radio", 0x452C9C, 0x284), ok=("plain", 0x453230),
                       cancel=("plain", 0x453388)),
    "units": Window(0x447644, 0x4449F4, 0x1D4, [*WORDS(0x1D4, 3), *WORDS(0x1DA, 0x148)], (), (0x1B8,), rename=("pick", 0x444BB0, 0x1B8),
                    split=("pick", 0x444CC4, 0x1B8), join=("pick", 0x444E8C, 0x1B8), disband=("pick", 0x4450C8, 0x1B8),
                    ok=("plain", 0x445378), cancel=("plain", 0x4453C8)),
    "armies": Window(0x447288, 0x441C24, 0x24C, **ARMIES),
    "split army": Window(0x44755C, 0x441C24, 0x24C, **ARMIES),
    "fleets": Window(0x4479F4, 0x44356C, 0x244, **FLEETS),
    "split fleet": Window(0x447CAC, 0x44356C, 0x244, **FLEETS),
    "supply army": Window(0x446F50, 0x43EDC0, 0x27C, **SUPPLY),
    "supply fleet": Window(0x4477FC, 0x43EDC0, 0x27C, **SUPPLY),
}
RENAME = Window(None, 0x443E38, 0x1D0, WORDS(0x1D0, 1), (0x1CC,), ok=("text", 0x443F50, 0x1B8), cancel=("plain", 0x443FCC))
SPLIT = Window(None, 0x444224, 0x1F0, WORDS(0x1F0, 3), (0x1E4, 0x1EC), change=("spin", 0x444418, 0x1D4), ok=("plain", 0x4444CC),
               cancel=("plain", 0x4447B4))
CHILDREN = {0x443CB8: RENAME, 0x444010: SPLIT}
CLOSED, REFRESH_UNITS = 0x128, 0x444AA8
HELPERS = (0x4544E0, 0x45495C, 0x454C10, 0x44A4E0, 0x44A120, 0x44A218, 0x4028D0, 0x4496E0, 0x44A004, 0x449D08, 0x452D94, 0x452E94, 0x4530D8,
           0x4499C0, 0x449CD8, 0x444AA8, 0x4452C4, 0x441B50, 0x441E94, 0x441EE0, 0x441FF8, 0x442310, 0x442D18, 0x442DD8, 0x442E88,
           0x442EC0, 0x443494, 0x443748, 0x447C04, 0x4495C8, 0x449E50, 0x43EFAC, 0x43F468, 0x43F838, 0x440658, 0x440C14, 0x453FB8,
           0x4558E8, 0x44437C, 0x449F08, 0x4492C0)


class Scene:
    """Arranges a loaded game so that a dialog has something to work on."""

    def __init__(self, rng, s):
        self.rng, self.s = rng, s
        ashore = [a for a in units(s, ARMY) if s.get(ARMY, a, 8) >= 0]
        rng.shuffle(ashore)
        self.armies = ashore
        self.nation = s.get(ARMY, ashore[0], 4) if ashore else 0
        s.word(0x4A0320, self.nation)
        for n in range(16):
            s.set(NATION, n, 0x490, n == self.nation or rng.random() < 0.1)
        s.set32(NATION, self.nation, 0x438, rng.choice((-300, 0, 77, 5000, 123456)))
        s.set(NATION, self.nation, 0x442, rng.choice((0, 1, 5, 40, 98, 99, 100)))

    def relate(self, other, relation):
        if other != self.nation:
            self.s.set(NATION, self.nation, 0x26 + other * 2, relation)
            self.s.set(NATION, other, 0x26 + self.nation * 2, relation)

    def own(self, table, i, owner=None):
        s, owner = self.s, self.nation if owner is None else owner
        if table is CITY:
            s.give(i, owner)
            s.word(cell(*place(s, CITY, i)), 20 + owner)
            return
        s.set(table, i, 4 if table is ARMY else 8, owner)
        if table is FLEET or s.get(ARMY, i, 8) >= 0:
            s.word(cell(*place(s, table, i)), (200 if table is ARMY else 316) + owner)

    def crowd(self, unit_type, last):
        """Fills whole armies with regulars of one type, numbered from 1 to the last."""
        numbers, armies = iter([*range(1, last), *[last] * 200]), (last + 19) // 20
        for a in [self.army(place(self.s, CITY, self.by(range(2, 12))), 20) for _ in range(armies)]:
            for u in range(20 if a >= 0 else 0):
                for at, value in ((0, 0), (2, unit_type), (4, 900)):
                    self.s.set(ARMY, a, 0x10 + u * 32 + at, value)
                data = f"{next(numbers)}th".encode().ljust(24, b"\0")
                for i in range(0, 24, 2):
                    self.s.set(ARMY, a, 0x18 + u * 32 + i, struct.unpack_from("<h", data, i)[0])

    def fill(self, army, count, small=False):
        """Gives an army units with the kinds of names a player's game has."""
        for u in range(20):
            troops = 0 if u >= count else self.rng.choice((150, 400, 1000) if small else (150, 900, 2000, 3500, 7000, 12000))
            t = self.rng.randrange(5)
            for at, value in ((0, self.rng.choice((0, 0, 0, 0, 7, 33))), (2, t), (4, troops), (6, self.rng.randrange(4, 10))):
                self.s.set(ARMY, army, 0x10 + u * 32 + at, value)
            number = self.rng.randrange(1, 14)
            name = self.rng.choice((f"{number}th {('Foot', 'Guards', 'Bowmen', 'Lancers', 'Dragoons')[t]} Battalion", f" {number} Old Boys",
                                    f"${number:X} Hex", f"$1{number:x}", f"-{number}", f"-{number} Minus", f"+{number}th", "The Buffs", "", f"{number}"))
            data = (name.encode() + bytes(24))[:24]
            for i in range(0, 24, 2):
                self.s.set(ARMY, army, 0x18 + u * 32 + i, struct.unpack_from("<h", data, i)[0])

    def by(self, codes, count=1):
        """A city with at least so many free cells of some kind next to it."""
        s = self.s
        free = lambda c: sum(s.word(cell(place(s, CITY, c)[0] + i, place(s, CITY, c)[1] + j)) in codes
                             for i in (-1, 0, 1) for j in (-1, 0, 1))
        return self.rng.choice([c for c in range(334) if free(c) >= count])

    def army(self, near, count=None, small=False):
        """One of the armies, now the player's, next to a place."""
        a = self.armies.pop()
        if not put(self.rng, self.s, ARMY, a, near, range(2, 12)):
            return -1
        self.own(ARMY, a)
        self.fill(a, self.rng.choice((1, 2, 5, 12, 19, 20)) if count is None else count, small)
        for at, choices in ((6, (0, 4, 10)), (0xA, (0, 7, 60, 400)), (0xC, (0, 30, 333, 995, 1000))):
            self.s.set(ARMY, a, at, self.rng.choice(choices))
        return a

    def fleet(self, near, owner=None):
        s, f = self.s, self.s.word(0x4A0326)
        free = [(near[0] + i, near[1] + j) for i in (-1, 0, 1) for j in (-1, 0, 1)
                if s.word(cell(near[0] + i, near[1] + j)) in (0, 1)]
        if not free or f > 97:
            return -1
        x, y = self.rng.choice(free)
        s.word(0x4A0326, f + 1)
        owner = self.nation if owner is None else owner
        for field, value in zip(range(0, 26, 2), (x, y, -1, -1, owner, -1, 9, self.rng.choice((0, 13, 90, 700)),
                                                 self.rng.choice((0, 25, 450, 1000)), self.rng.choice((5, 19, 20, 55, 100)),
                                                 self.rng.choice((42, 77, 95, 100)), -1, s.word(cell(x, y)))):
            s.set(FLEET, f, field, value)
        s.word(cell(x, y), 316 + owner)
        return f

    def aboard(self, a, f):
        s = self.s
        s.word(cell(*place(s, ARMY, a)), s.get(ARMY, a, 8))
        for field, value in zip((0, 2, 4, 8), (*place(s, FLEET, f), s.get(FLEET, f, 8), -1)):
            s.set(ARMY, a, field, value)
        s.set(FLEET, f, 0x16, a)


def arrange(kind, rng, s):
    """Returns the selection on the unit map (city, army, fleet), or None if this game cannot be arranged."""
    scene = Scene(rng, s)
    if len(scene.armies) < 6:
        return None
    nation, land, sea = scene.nation, range(2, 12), (0, 1)
    chance = lambda p: rng.random() < p
    if kind == "fortify":
        c = scene.by(land)
        scene.own(CITY, c, nation if chance(0.9) else (nation + 1) % 16)
        s.set(CITY, c, 0x1A, rng.choice((0, 35, 80, 91, 99, 100, 101, 250)))
        s.set(CITY, c, 0x1C, rng.choice((3, 40, 260)))
        if chance(0.2):
            other = (nation + 2) % 16
            a = scene.army(place(s, CITY, c))
            if a >= 0:
                scene.own(ARMY, a, other)
                scene.relate(other, rng.choice((0, 3)))
        return c if chance(0.95) else -1, -1, -1
    if kind == "repair":
        c = scene.by(sea)
        scene.own(CITY, c, nation if chance(0.8) else (nation + 1) % 16)
        f = scene.fleet(place(s, CITY, c), nation if chance(0.95) else (nation + 1) % 16)
        a = scene.army(place(s, CITY, scene.by(land)))
        if chance(0.2) and f >= 0 and a >= 0:
            scene.aboard(a, f)
        return -1, -1, f
    if kind == "tax":
        s.set(NATION, nation, 0x44C, rng.choice((0, 99, 2440, 31000)))
        return -1, -1, -1
    if kind == "build":
        for _ in range(rng.choice((0, 1, 3))):
            f = scene.fleet(place(s, CITY, scene.by(sea)))
            if f >= 0:
                s.word(cell(*place(s, FLEET, f)), 0)
                s.set(FLEET, f, 0xA, rng.choice((-1, 2, 24)))
                s.set(FLEET, f, 0x14, rng.choice([c for c in range(334) if s.get(CITY, c, 0x12) == nation] or [0]))
        if chance(0.15):
            s.word(0x4A0326, 99)
        return -1, -1, -1
    if kind == "recruits":
        cities = s.cities(nation)
        if not cities:
            return None
        for c in cities:
            s.set(CITY, c, 0x1A, rng.choice((20, 74, 75, 100, 101, 174, 175, 260)))
        used = rng.sample(cities, min(len(cities), rng.choice((1, 2, 6))))
        for i in range(40):
            full = i < rng.choice((0, 3, 12, 39, 40)) if i == 0 else full and (i < most)
            most = rng.choice((1, 3, 12, 39, 40)) if i == 0 else most
            for at, value in ((0, rng.choice((0, 10, 15, 16, 20, 24))), (2, rng.randrange(5)), (4, rng.choice((400, 2000, 9000)) if full else 0),
                              (6, rng.choice(used))):
                s.set(NATION, nation, 0x2E4 + i * 8 + at, value)
        for c in used[:3]:
            if chance(0.6) and len(scene.armies) > 6:
                scene.army(place(s, CITY, c))
        if chance(0.25):                                # the first numbers taken, up to all 99
            for i in range(40):
                s.set(NATION, nation, 0x2E4 + i * 8 + 2, 1)
            scene.crowd(1, rng.choice((10, 11, 12, 13, 99, 99)))
        elif chance(0.25):                              # as a computer nation, whose recruits walk further
            s.set(NATION, nation, 0x490, 0)
            for a in range(s.word(0x4A0324)):
                s.set(ARMY, a, 4, (nation + 1) % 16)
            for c in used:
                x, y = place(s, CITY, c)
                scene.army((max(1, min(318, x + rng.randrange(-6, 7))), max(1, min(138, y + rng.randrange(-6, 7)))), 1)
        if chance(0.1):
            count = s.word(0x4A0324)
            for a in range(count, 198):
                s.set(ARMY, a, 4, -1)
            s.word(0x4A0324, 198)
        return -1, -1, -1
    if kind == "mercenaries":
        c, elsewhere = scene.by(land, 2), scene.by(land)
        for i in range(50):
            x, y = place(s, CITY, c if i < rng.choice((3, 9, 14)) else elsewhere)
            for at, value in enumerate((x, y, rng.randrange(1, 52), rng.randrange(5), rng.choice((-1, 300, 2500, 9000)), rng.randrange(5, 10))):
                s.word(0x49DA10 + i * 12 + at * 2, value)
        other = nation if chance(0.4) else (nation + 1) % 16
        scene.own(CITY, c, other)
        scene.relate(other, rng.choice((0, 1, 3)))
        a = scene.army(place(s, CITY, c), rng.choice((1, 3, 17, 18, 19, 20)), small=chance(0.6))
        if a < 0:
            return None
        if chance(0.15):                                # hardly room for anyone
            for u in range(11):
                s.set(ARMY, a, 0x14 + u * 32, 9000)
            for u in range(11, 20):
                s.set(ARMY, a, 0x14 + u * 32, 0)
            s.set(ARMY, a, 0xC, 1000)
        s.set(ARMY, a, 0xA, rng.choice((0, 50, 900)))
        if chance(0.3):                                 # just enough supplies, or just too few
            troops = sum(s.get(ARMY, a, 0x14 + u * 32) for u in range(20))
            s.set(ARMY, a, 0xA, -(-troops * 15 // 10000) - rng.randrange(2))
        if chance(0.3):
            f = scene.fleet(place(s, CITY, c))
            if f >= 0:
                scene.aboard(a, f)
                troops = sum(s.get(ARMY, a, 0x14 + u * 32) for u in range(20))
                s.set(FLEET, f, 0x12, max(1, troops // 500 + rng.choice((-1, 0, 2, 9))))
                return -1, -1, f
        return -1, a, -1
    if kind == "politics":
        for n in range(16):
            for other in range(n):
                relation = rng.choice((-5, 0, 0, 0, 1, 1, 2, 3)) if chance(0.4) else 0
                s.set(NATION, n, 0x26 + other * 2, relation)
                s.set(NATION, other, 0x26 + n * 2, relation)
            s.set(NATION, n, 0x490, n == nation or chance(0.2))
            s.set(NATION, n, 0x44C, rng.choice((100, 100, 2000, 5000)))
        offers = rng.randrange(-1, 16)
        s.word(0x49F008, offers)
        s.word(0x49F00A, rng.choice((1, 1, 2)))
        if offers >= 0 and offers != nation:            # it has three partners, and the player is not one
            others = [n for n in range(16) if n not in (offers, nation)]
            partners = rng.sample(others, 3)
            for n in others:
                s.set(NATION, offers, 0x26 + n * 2, int(n in partners))
                s.set(NATION, n, 0x26 + offers * 2, int(n in partners))
            scene.relate(offers, 0)
        return -1, -1, -1
    if kind == "units":
        near = place(s, CITY, scene.by(land))
        if chance(0.7):
            scene.own(CITY, next(c for c in range(334) if place(s, CITY, c) == near))
        a = scene.army(near)
        if a >= 0 and chance(0.3):                      # pairs that just fit together, or just do not
            t = rng.randrange(5)
            size = s.word(0x478FCA + t * 0x28)
            for u in range(20):
                if s.get(ARMY, a, 0x14 + u * 32) > 0:
                    for at, value in ((0, 0), (2, t), (4, size // 2 + rng.randrange(2))):
                        s.set(ARMY, a, 0x10 + u * 32 + at, value)
        for u in range(20 if a >= 0 else 0):            # just large enough to split, or just too small
            if s.get(ARMY, a, 0x14 + u * 32) > 0 and chance(0.3):
                size = s.word(0x478FCA + s.get(ARMY, a, 0x12 + u * 32) * 0x28)
                s.set(ARMY, a, 0x14 + u * 32, size * 2 // 5 - rng.randrange(2))
        scene.army(place(s, CITY, scene.by(land)))
        if chance(0.2) and len(scene.armies) > 3:       # numbers past 20
            scene.crowd(rng.randrange(5), rng.choice((20, 40)))
        if a >= 0 and chance(0.2):
            f = scene.fleet(place(s, CITY, scene.by(sea)))
            if f >= 0:
                scene.aboard(a, f)
                return -1, -1, f
        return (-1, a, -1) if a >= 0 else None
    if kind in ("armies", "split army"):
        c = scene.by(land, 4)
        if chance(0.6):
            scene.own(CITY, c)
        a = scene.army(place(s, CITY, c), small=chance(0.3))
        if a < 0:
            return None
        if chance(0.3):                                 # the first army aboard, the second on the shore
            f = scene.fleet(place(s, CITY, scene.by(sea, 2)))
            if f >= 0:
                scene.aboard(a, f)
                if kind == "armies":
                    scene.army(place(s, FLEET, f), small=chance(0.5))
                return -1, -1, f
        b = scene.army(place(s, ARMY, a)) if kind == "armies" or chance(0.2) else -1
        for army in (a, b):
            f = scene.fleet(place(s, ARMY, a)) if army >= 0 and chance(0.25) else -1
            if f >= 0:
                scene.aboard(army, f)
                if army == a and chance(0.7):
                    return -1, -1, f
        return -1, a, -1
    c = scene.by(sea, 3)                                # what is left needs ships
    scene.own(CITY, c, nation if chance(0.5) else (nation + 1) % 16)
    scene.relate((nation + 1) % 16, rng.choice((0, 1, 3)))
    f = scene.fleet(place(s, CITY, c))
    if f < 0:
        return None
    for _ in range(rng.choice((0, 1, 1, 2, 3))):
        scene.fleet(place(s, FLEET, f), nation if chance(0.85) else (nation + 1) % 16)
    if chance(0.3):                                     # a second city in reach
        d = rng.randrange(334)
        x, y = place(s, FLEET, f)[0] + rng.randrange(-1, 2), place(s, FLEET, f)[1] + rng.randrange(-1, 2)
        if d != c and s.word(cell(x, y)) < 12:
            s.set(CITY, d, 0xE, x)
            s.set(CITY, d, 0x10, y)
            scene.own(CITY, d, rng.choice((nation, (nation + 1) % 16)))
    for d in range(334):
        s.set(CITY, d, 0x18, rng.choice((0, 45, 2000)))
    a = scene.army(place(s, CITY, c))
    if a >= 0 and chance(0.25):
        scene.aboard(a, f)
        if kind == "split fleet" or chance(0.7):
            return -1, -1, f
    if kind == "supply army":
        return (-1, a, -1) if a >= 0 else None
    return -1, -1, f


def buttons(kind, rng):
    """A series of buttons, the last of which usually closes the dialog."""
    window, result = WINDOWS[kind], []
    names = [b for b in window.buttons if b not in ("ok", "cancel")]
    weights = [3 if b in ("recruit", "propose", "supplies") else 2 for b in names]
    lines = lambda: rng.sample(range(20), rng.choice((0, 1, 1, 2, 2, 5, 20)))
    for _ in range(rng.randrange(1, 14)):
        b = rng.choices(names, weights)[0]
        way, yes = window.buttons[b][0], rng.random() < 0.8
        if way == "spin":
            spin = [rng.randrange(2), int(rng.random() < 0.4)]
            result += [[b, True, spin]] * rng.choice((1, 1, 3, 9))
        elif way in ("pick", "pick two"):
            result.append([b, yes, [lines()] if way == "pick" else [rng.randrange(2), lines()]])
            if b in ("rename", "split"):
                result += [["child change", True, [rng.randrange(2), rng.randrange(2)]]] * rng.randrange(5)
                name = rng.choice(("Rome's Own", "", "7", "A name as long as can be"[:23]))
                result.append([rng.choice(("child ok", "child ok", "child ok", "child cancel")), True, [0, 0, name]])
        elif way == "line":
            result.append([b, True, [rng.choice((-1, 0, 0, 1, 2, 3, 4))]])
        else:
            result.append([b, True, {"slider": [rng.randrange(101)], "type": [rng.randrange(5)], "plain": [],
                                     "radio": [rng.randrange(16), rng.choice((0, 1, 1, 2, 3))]}[way]])
    result.append([rng.choice(["ok"] * 4 + ["cancel"] * ("cancel" in window.buttons)), True, []])
    return result


class Session:
    """One of the original's dialogs, driven through its own code."""

    def __init__(self, original, kind, select):
        self.o, self.window, self.child = original, WINDOWS[kind], None
        o = original
        o.show_windows()
        city, army, fleet = select
        o.u.mem_write(MAP_WINDOW + 0x21A, struct.pack("<6h", -1, -1, 0, army, city, fleet))
        o.opened = []
        if self.window.opener:
            o.call(self.window.opener, eax=MAP_WINDOW)
        self.open = bool(o.opened) or not self.window.opener
        if self.open:
            self.start(DIALOG, self.window)

    def start(self, form, window):
        self.o.open_window(form, window.controls_end)
        self.o.call(window.init, eax=form)

    def press(self, order):
        o, (name, o.answer, args) = self.o, order
        if name.startswith("child "):
            if self.child:
                if name != "child change" or "change" in self.child.buttons:
                    self.button(CHILD, self.child, name[6:], args)
                if o.word(CHILD + CLOSED):
                    self.child = None
                    o.call(REFRESH_UNITS, eax=DIALOG)
            return
        if name in ("buying", "buy") and o.word(DIALOG + 0x288) < 0:
            return                                      # hidden unless the dialog deals with a city
        self.child, o.opened = None, []
        self.button(DIALOG, self.window, name, args)
        if o.opened:
            self.child = CHILDREN[o.opened[0]]
            self.start(CHILD, self.child)

    def button(self, form, window, name, args):
        o, (way, *target) = self.o, window.buttons[name]
        address, slot = target[0], target[-1]
        control = lambda at: struct.unpack("<I", o.u.mem_read(form + at, 4))[0]
        if way == "spin":
            large, down = args[:2]
            o.call(address, eax=form, edx=0x1234 if large else control(slot), ecx=down)
        elif way == "pick":
            self.choose(o.control(form, slot), args[0])
            o.call(address, eax=form)
        elif way == "pick two":
            self.choose(o.control(form, 0x1D4 if args[0] else 0x1D8), args[1])
            o.call(target[0 if args[0] else 1], eax=form)
        elif way == "line":
            o.control(form, slot).index = args[0] if args[0] < len(o.control(form, slot).items) else -1
            o.call(address, eax=form)
        elif way == "slider":
            o.u.mem_write(control(slot) + 0x114, struct.pack("<I", args[0]))
            o.call(address, eax=form)
        elif way == "type":
            o.call(address, eax=form, edx=control(slot + args[0] * 4))
        elif way == "radio":
            o.call(address, eax=form, edx=control(slot) + (args[0] * 5 + args[1]) * 0x200, stack=(0, 0, 0))      # a mouse event
        elif way == "text":
            o.control(form, slot).text = args[2]
            o.call(address, eax=form)
        else:
            o.call(address, eax=form)

    @staticmethod
    def choose(control, lines):
        """A player can only pick lines that are there."""
        control.chosen = {i for i in lines if i < len(control.items)}

    def view(self):
        """The same description as the port's DialogRunner.Describe gives."""
        o = self.o
        if not self.open:
            return [None]
        if o.word(DIALOG + CLOSED):
            return ["closed"]
        child = [None, None]
        if self.child:
            child = [self.numbers(CHILD, self.child), self.figures(CHILD, self.child)]
        lists = [o.control(DIALOG, slot).items for slot in self.window.lists]
        return [self.numbers(DIALOG, self.window), [f for f in self.figures(DIALOG, self.window) if f], lists, *child]

    def figures(self, form, window):
        return [self.o.control(form, slot).text for slot in window.figures]

    def numbers(self, form, window):
        o = self.o
        if window.numbers is not None:
            return [struct.unpack("<" + t, o.u.mem_read(form + at, struct.calcsize(t)))[0] for at, t in window.numbers]
        city, kind, troops = (o.word(form + at) for at in (0x23C, 0x23E, 0x240))
        count = len(o.control(form, 0x228).items)
        return [city, kind, troops if kind >= 0 else 0, o.u.mem_read(form + 0x52E, 1)[0], *(o.word(form + 0x242 + i * 2) for i in range(count))]

    def selection(self):
        army, city, fleet = struct.unpack("<3h", self.o.u.mem_read(MAP_WINDOW + 0x220, 6))
        return [city, army, fleet]


def compare(original, port, data_path, path, case, kind):
    """Returns (buttons pressed, events, what went wrong or "", whether both sides stopped)."""
    rng = random.Random(f"dialogs {case} {Path(path).stat().st_size}")
    original.reset(fill(-1))
    original.load_data(data_path.read_bytes())
    original.load_game(Path(path).read_bytes())
    s = State(original.state(), START)
    if rng.random() < 0.3:
        stress(rng, s)
    select = arrange(kind, rng, s)
    if select is None:
        return None
    seed, series = rng.getrandbits(32), buttons(kind, rng)
    before = original.state()
    words = [(START + i, struct.unpack_from("<h", s.image, i)[0]) for block in range(0, END - START, 256)
             if before[block:block + 256] != s.image[block:block + 256]
             for i in range(block, min(block + 256, END - START), 2) if before[i:i + 2] != s.image[i:i + 2]]
    original.poke(START, bytes(s.image))
    original.poke(SEED, struct.pack("<I", seed))
    original.events = []
    request = dict(op="dialog", fill=-1, data=str(data_path), file=path, seed=seed, words=words, select=select, open=kind)
    reply = port.ask(**request, orders=series)
    steps, session, pressed = reply["steps"], None, 0
    for i in range(-1, len(series)):
        error = ""
        try:
            if i < 0:
                session = Session(original, kind, select)
            else:
                if not session.open or original.word(DIALOG + CLOSED):
                    break
                session.press(series[i])
                pressed += 1
        except Exception as e:
            error = str(e) or type(e).__name__
        where = f"{kind} {case}, {'opening' if i < 0 else f'button {i} {series[i]}'}"
        if len(steps) <= i + 1:
            if error:
                return pressed, original.events, "", True
            return pressed, original.events, f"{where}: the port stopped, {reply.get('stopped')}", False
        if error:
            return pressed, original.events, f"{where}: the original stopped, {error}", False
        state, view, selection = steps[i + 1]
        if view != session.view():
            pair = next((n, a, b) for n, (a, b) in enumerate(zip([*session.view(), None], [*view, None])) if a != b)
            detail = pair
            if isinstance(pair[1], list) and isinstance(pair[2], list) and len(pair[1]) == len(pair[2]):
                detail = [pair[0], *[(k, a, b) for k, (a, b) in enumerate(zip(*pair[1:])) if a != b][:5]]
            return pressed, original.events, f"{where}: the dialog differs, {detail}", False
        if selection != session.selection():
            return pressed, original.events, f"{where}: selection {session.selection()} and {selection}", False
        if state != sha(original.state()):
            import tempfile
            with tempfile.TemporaryDirectory() as d:
                port.ask(**request, orders=series[:i + 1], dump=f"{d}/state")
                other = Path(d, "state").read_bytes()
            return pressed, original.events, f"{where}: {differences(original.state(), other)}", False
    if reply["events"] != original.events:
        pair = next((a, b) for a, b in zip([*original.events, None], [*reply["events"], None]) if a != b)
        return pressed, original.events, f"{kind} {case}: messages differ, {pair}", False
    return pressed, original.events, "", False


def work(job):
    dll, cases, coverage, fail_fast = job
    original, port, results = Original(), Port(dll), {}
    data_path = private_file("Imperial Conquest 2.dat", DATA_SHA256)
    if coverage:
        original.watch()
    messages = Counter()
    for path, case, kind in cases:
        outcome = compare(original, port, data_path, path, case, kind)
        if outcome is None:
            continue
        pressed, events, wrong, stopped = outcome
        row = results.setdefault(kind, [0, 0, 0, 0, ""])
        for i, value in enumerate((1, pressed, bool(wrong), stopped)):
            row[i] += value
        row[4] = row[4] or wrong
        messages.update(e for e in events if e.startswith(("refuse", "confirm")))
        if wrong and fail_fast:
            break
    port.close()
    return results, messages, original.blocks if coverage else {}


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--saves", nargs="+", required=True)
    parser.add_argument("--probe", default=PROBE)
    parser.add_argument("--limit", type=int, default=100, help="use at most this many saves")
    parser.add_argument("--games", type=int, default=1400)
    parser.add_argument("--only", choices=WINDOWS)
    parser.add_argument("--coverage", action="store_true")
    parser.add_argument("--fail-fast", action="store_true", help="each worker stops at its first difference")
    parser.add_argument("--jobs", type=int, default=4)
    a = parser.parse_args()
    saves = find_saves(a.saves)
    if not saves:
        raise SystemExit("no saved games found")
    if len(saves) > a.limit:
        saves = random.Random(1).sample(saves, a.limit)
    kinds = [a.only] if a.only else list(WINDOWS)
    cases = [(saves[i % len(saves)], i, kinds[i % len(kinds)]) for i in range(a.games)]
    random.Random(3).shuffle(cases)
    parts = a.jobs * (1 if a.fail_fast else 4)
    jobs = [(str(a.probe), cases[i::parts], a.coverage, a.fail_fast) for i in range(parts) if cases[i::parts]]
    total, messages, blocks = {}, Counter(), {}
    with ProcessPoolExecutor(a.jobs) as pool:
        for results, heard, ran in pool.map(work, jobs):
            messages += heard
            blocks.update(ran)
            for kind, row in results.items():
                sums = total.setdefault(kind, [0, 0, 0, 0, ""])
                for i in range(4):
                    sums[i] += row[i]
                sums[4] = sums[4] or row[4]
    for kind in kinds:
        cases, pressed, failures, stopped, example = total.get(kind, [0, 0, 0, 0, ""])
        print(f"{'FAIL' if failures else 'ok  '} dialog {kind}: {cases - failures}/{cases} cases, {pressed} buttons"
              f"{f', both sides stopped in {stopped}' if stopped else ''}{'  ' + example if example else ''}")
    print(f"{len(messages)} different messages, {sum(messages.values())} in all")
    if a.coverage:
        windows = [WINDOWS[k] for k in kinds] + [RENAME, SPLIT]
        m2.FUNCTIONS = tuple(dict.fromkeys(at for w in windows for at in (
            w.opener, w.init, *(t for b in w.buttons.values() for t in b[1:] if t > 0x4000)) if at)) + HELPERS
        count, missing = m2.unreached(blocks)
        print(f"instructions reached: {count - len(missing)}/{count}")
        for function in m2.FUNCTIONS:
            gap = [f"{at:x}" for f, at in missing if f == function]
            if gap:
                print(f"  {function:#x}: {' '.join(gap)}")
    return any(row[2] for row in total.values())


if __name__ == "__main__":
    sys.exit(main())
