"""Runs functions of the original program in a CPU emulator.

Only the game's own code runs. Calls into Windows and the Delphi library (files, strings, the main window, the clock)
are answered here. The executable is read from a private folder and never modified; patches touch emulated memory only.
"""
import hashlib
import os
import struct
from pathlib import Path

from unicorn import UC_ARCH_X86, UC_HOOK_BLOCK, UC_HOOK_CODE, UC_MODE_32, Uc
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EDX, UC_X86_REG_EIP, UC_X86_REG_ESP,
                               UC_X86_REG_EBX, UC_X86_REG_ESI, UC_X86_REG_EDI, UC_X86_REG_EBP)

SHA256 = "9d753d5de78801f2368d06125cc87f296b92f671b686c39fd6ac149838ebba31"
DATA_SHA256 = "94d0ccfc67148d727de4c4e60aefc3c53ba9e67775bd689f0fcb2e23c12e5fbd"
START, END = 0x45E000, 0x4A0BD0   # must equal GameMemory.Start and GameMemory.End
SEED = 0x45E030
RETURN, STACK = 0x600000, 0x80F000
FILE, FILE_METHODS, FORM, FORM_METHODS, STUBS = 0x700000, 0x700110, 0x700200, 0x700300, 0x700800
LIST_METHODS = 0x700380           # room for its methods up to MAP_WINDOW
MAP_WINDOW = 0x700400    # stands in for the unit map window; only its selection fields are used
# Two dialogs, one on top of the other. Their controls are stand-ins at fixed distances, found from the slot in the window.
DIALOG, CHILD, STRINGS = 0x710000, 0x711000, 0x712000
CONTROLS, CONTROL, FORM_CONTROLS = 0x720000, 0x200, 0x20000
BATTLE_WINDOW = 0x700C00
# The original's own references to its windows.
MAP_POINTER, DIALOG_POINTER, BATTLE_POINTER = 0x45E740, 0x45E73C, 0x45E6A0
END_TURN_DIALOG = 0x4595D8
CALLEE_SAVED = (UC_X86_REG_EBX, UC_X86_REG_ESI, UC_X86_REG_EDI, UC_X86_REG_EBP)


def inputs():
    return Path(os.environ.get("IC2_ORIGINAL", Path.home() / "ic2-original"))


def private_file(name, digest):
    path = inputs() / name
    if not path.is_file():
        raise SystemExit(f"missing private input: {name}. See docs/m1.md, 'Private inputs'.")
    if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
        raise SystemExit(f"{name} is not the pinned original")
    return path


def fill(seed):
    """The same background pattern as the probe's; -1 is cleared memory, as when the program starts."""
    if seed < 0:
        return bytes(END - START)
    unit = bytes((seed + i * 7) & 255 for i in range(256))
    return (unit * ((END - START) // 256 + 1))[:END - START]


class Control:
    """A list box, label or input field."""

    def __init__(self):
        self.text, self.items, self.index, self.chosen = "", [], -1, set()

    def clear(self):
        self.items, self.index = [], -1


class Original:
    def __init__(self):
        exe = private_file("Imperial Conquest 2.exe", SHA256).read_bytes()
        self.u = u = Uc(UC_ARCH_X86, UC_MODE_32)
        u.mem_map(0, 0x1000)               # fs:[0], the exception chain
        u.mem_map(0x400000, 0x170000)
        u.mem_map(RETURN, 0x1000)
        u.mem_map(0x700000, 0x1000)
        u.mem_map(DIALOG, 0x10000)
        u.mem_map(CONTROLS, 2 * FORM_CONTROLS)
        u.mem_map(0x800000, 0x10000)
        self.sections = []
        pe = struct.unpack_from("<I", exe, 0x3C)[0]
        count, optional = struct.unpack_from("<H", exe, pe + 6)[0], struct.unpack_from("<H", exe, pe + 20)[0]
        for i in range(count):
            _, va, size, offset = struct.unpack_from("<4I", exe, pe + 24 + optional + 40 * i + 8)
            if size:
                u.mem_write(0x400000 + va, exe[offset:offset + size])
                self.sections.append((0x400000 + va, exe[offset:offset + size]))
        self.input, self.position, self.output = b"", 0, bytearray()
        self.window, self.screen, self.top, self.asked = (0, 0, 0, 0), 600, 0, {}
        self.fault, self.events, self.answer = None, [], True
        self.peeks, self.take_over, self.outside = 0, set(), False
        self.controls, self.opened, self.next_string, self.hidden = {}, [], STRINGS, {}
        # Library and Windows calls: address -> (Python answer, bytes of stack arguments).
        for address, answer, args in (
            (0x403458, self._string, 0),    # string from buffer
            (0x4032FC, None, 0),            # release string
            (0x402744, None, 0),            # Randomize: the caller has set the seed
            (0x40A75C, lambda: FILE, 4),    # open file
            (0x423290, lambda: self.screen, 0),
            (0x4127A0, lambda: self._ask("left"), 0),
            (0x4127C0, lambda: self._ask("top"), 0),
            (0x420C84, lambda: self._ask("height"), 0),
            (0x420C58, lambda: self._ask("width"), 0),
            (0x4128C4, lambda: self.size(2), 0),
            (0x412880, lambda: self.size(3), 0),
            (0x45BF28, lambda: self._event("sound"), 0),
            (0x45BE94, lambda: self._event("enabled"), 0),
            (0x45BED4, lambda: self._event("disabled"), 0),
            (0x45BA6C, lambda: self.events.append("refresh"), 0),
            (0x45C178, lambda: self.events.append("battle"), 0),
            (0x42D750, self._message, 4),
            # Drawing, buttons and the information window.
            *((address, None, 0) for address in (0x445B38, 0x445D38, 0x4465A8, 0x4460A8, 0x446128, 0x446188, 0x446268,
                                                 0x43B940, 0x43B9F4, 0x43BE5C, 0x43C33C, 0x43C890, 0x43CC40, 0x43CDD8, 0x43CF0C)),
            # What dialogs ask of their lists, labels and buttons; see Window.
            (0x429E14, lambda: self._control().clear(), 0),
            (0x429E9C, lambda: self._control().index, 0),
            (0x429EB8, lambda: len(self._control().chosen), 0),
            (0x429FB4, lambda: int(self._registers()[0] in self._control().chosen), 0),
            (0x429ED4, lambda: setattr(self._control(), "index", self._registers()[0]), 0),
            (0x412CDC, lambda: setattr(self._control(), "text", self.text(self._registers()[0])), 0),
            (0x412CAC, self._get_text, 0),
            (0x40E09C, lambda: (self.u.reg_read(UC_X86_REG_EAX) - CONTROLS) % FORM_CONTROLS // CONTROL, 0),
            (0x40E0B8, lambda: CONTROLS + self._registers()[0] * CONTROL, 0),
            (0x424608, lambda: self.opened.append(self._registers()[0]), 0),
            *((address, None, 0) for address in (0x412C08, 0x412C44, 0x4298C0, 0x4127E0, 0x42313C, 0x4338BC, 0x433904, 0x4339A8,
                                                 0x422F40, 0x4330DC)),
            # The battle map: drawing, windows, waiting, and a click that takes over from the computer.
            *((address, None, 0) for address in (0x4371E4, 0x437294, 0x4376E4, 0x422EF4, 0x422EEC, 0x412800, 0x4174D0,
                                                 0x417200, 0x417194, 0x44A6C8)),
            (0x41CDD8, lambda: 0, 0), (0x416360, lambda: 0, 0), (0x404E6C, self._peek, 20),
            (0x448FFC, lambda: self.events.append(f"pause {self.u.reg_read(UC_X86_REG_EAX) & 0xFFFF}"), 0),
            (0x45C1C8, lambda: self.events.append("battle ends"), 0),
            (0x45C238, lambda: self.events.append(f"falls {self.word(0x4A032C)}"), 0),
        ):
            self._answer(address, answer, args)
        # The original goes on from here; this only takes note.
        u.hook_add(UC_HOOK_CODE, lambda *_: self.events.append("turn ends"), None, 0x439C20, 0x439C20)
        for i, (slot, answer) in enumerate((
            (FILE_METHODS, self._read), (FILE_METHODS + 4, self._write), (FILE_METHODS - 4, None),
            (FORM_METHODS + 0x28, self._origin), (LIST_METHODS + 0x10, lambda: len(self._items().items)),
            (LIST_METHODS + 0x2C, lambda: self._items().items.append(self.text(self._registers()[0]))),
            (LIST_METHODS + 0x3C, self._delete_item), (LIST_METHODS + 0x4C, self._insert_item),
        )):
            u.mem_write(slot, struct.pack("<I", STUBS + i * 16))
            self._answer(STUBS + i * 16, answer, 0)
        u.mem_write(FILE, struct.pack("<I", FILE_METHODS))
        u.mem_write(FORM, struct.pack("<I", FORM_METHODS))

    def _answer(self, address, answer, args):
        self.u.mem_write(address, b"\xC2" + struct.pack("<H", args))
        if answer:
            def hook(u, *_):
                try:
                    value = answer()
                    if value is not None:
                        u.reg_write(UC_X86_REG_EAX, value & 0xFFFFFFFF)
                except Exception as e:      # Unicorn would swallow it
                    self.fault = e
                    u.emu_stop()
            self.u.hook_add(UC_HOOK_CODE, hook, None, address, address)

    def size(self, which):
        """Height (2) or width (3) of a window's inside; the window is in EAX."""
        return self.window[which]

    def _peek(self):
        """Windows' PeekMessage: finds a click if the harness has planned one for this time."""
        self.peeks += 1
        if self.peeks - 1 not in self.take_over:
            return 0
        message = struct.unpack("<I", self.u.mem_read(self.u.reg_read(UC_X86_REG_ESP) + 4, 4))[0]
        self.u.mem_write(message + 4, struct.pack("<I", 0x201))
        return 1

    def _string(self):
        """A Delphi string from a zero-terminated buffer; an empty one is a null pointer."""
        source, length = self._registers()
        data = bytes(self.u.mem_read(source, length)).split(b"\0")[0]
        at = 0
        if data:
            at = self.next_string + 8
            if at + length + 8 > CONTROLS:
                self.next_string, at = STRINGS, STRINGS + 8
            self.u.mem_write(at - 4, struct.pack("<I", len(data)) + data + b"\0")
            self.next_string = (at + len(data) + 8) & ~3
        self.u.mem_write(self.u.reg_read(UC_X86_REG_EAX), struct.pack("<I", at))

    def text(self, address):
        return bytes(self.u.mem_read(address, 200)).split(b"\0")[0].decode("latin1") if address else ""

    def control(self, form, slot):
        return self.controls.setdefault(CONTROLS + (form == CHILD) * FORM_CONTROLS + slot // 4 * CONTROL, Control())

    def _control(self):
        return self.controls.setdefault(self.u.reg_read(UC_X86_REG_EAX), Control())

    def _items(self):
        return self.controls.setdefault(self.u.reg_read(UC_X86_REG_EAX) - CONTROL // 2, Control())

    def _get_text(self):
        data = self._control().text.encode("latin1")
        self.u.mem_write(STRINGS + 0xD000, struct.pack("<I", len(data)) + data + b"\0")
        self.u.mem_write(self._registers()[0], struct.pack("<I", STRINGS + 0xD004))

    def _delete_item(self):
        items, index = self._items().items, self._registers()[0]
        if index < len(items):
            del items[index]

    def _insert_item(self):
        index, text = self._registers()
        self._items().items.insert(index, self.text(text))

    def open_window(self, form, controls_end):
        """Clears a window's memory and gives it controls in the slots before its own data."""
        first = CONTROLS + (form == CHILD) * FORM_CONTROLS
        self.controls = {k: v for k, v in self.controls.items() if not first <= k < first + FORM_CONTROLS}
        memory = bytearray(0x1000)
        for slot in range(0x1B0, controls_end, 4):
            struct.pack_into("<I", memory, slot, first + slot // 4 * CONTROL)
        self.u.mem_write(form, bytes(memory))
        for i in range(FORM_CONTROLS // CONTROL):
            self.u.mem_write(first + i * CONTROL + 0xFC, struct.pack("<I", first + i * CONTROL + CONTROL // 2))
            self.u.mem_write(first + i * CONTROL + CONTROL // 2, struct.pack("<I", LIST_METHODS))

    def show_windows(self):
        """Fills in the original's references to its windows. They lie among the game state, so state() hides them."""
        for address, window in ((MAP_POINTER, MAP_WINDOW), (DIALOG_POINTER, DIALOG), (BATTLE_POINTER, BATTLE_WINDOW)):
            self.hidden.setdefault(address, bytes(self.u.mem_read(address, 4)))
            self.u.mem_write(address, struct.pack("<I", window))

    def _no_city(self):
        """Stops at supplies from city -1, which happens on impossible maps: the original would write outside its tables."""
        if self.u.reg_read(UC_X86_REG_EAX) & 0x8000:
            self.outside = True
            self.fault = RuntimeError("outside its tables")
            self.u.emu_stop()

    def why_stopped(self):
        """After a call that failed: "stack" for a recursion without end, "division" by zero, "outside" its memory, or "hang"."""
        if self.outside:
            return "outside"
        eip, esp = self.u.reg_read(UC_X86_REG_EIP), self.u.reg_read(UC_X86_REG_ESP)
        if esp < STACK - 0x2000:
            return "stack"
        code = self.u.mem_read(eip, 2)
        if code[0] == 0xF7 and code[1] >> 3 & 7 == 7:
            return "division"
        return "hang"

    def exe_bytes(self, address, length):
        """The program as it is on disk."""
        start, data = next((start, data) for start, data in self.sections if start <= address < start + len(data))
        return data[address - start:address - start + length]

    def play_for_real(self, state_hash):
        """From here on battles open, leaders fall and turns end through the original's own code, windows aside."""
        self.state_hash = state_hash
        whole = {0x45C178: "battle", 0x45C238: "falls"}
        for address, name in whole.items():
            self.u.mem_write(address, self.exe_bytes(address, 3))
        for address in (0x43ba7c, 0x45BAE0, 0x45BA8C, 0x40FAC0, 0x412E34, 0x40FB64, 0x40FA38, 0x41439C, 0x42F474, 0x424950, 0x4211BC, 0x419524,
                        0x419584):
            self._answer(address, None, 0)
        self._answer(0x412CDC, self._caption, 0)
        for address in (0x44F6D8, 0x44F7E4):
            self.u.hook_add(UC_HOOK_CODE, lambda *_: self._no_city(), None, address, address)
        # Diplomacy can use a variable it never set. It holds a letter of the title made just before, or for a title of less than
        # 48 letters something left from earlier calls; only then the harness settles on a value.
        self.u.hook_add(UC_HOOK_CODE, lambda u, *_: self.title_length < 48 and u.mem_write(u.reg_read(UC_X86_REG_ESP) + 1, b"\1"),
                        None, 0x44FB83, 0x44FB83)
        self._answer(0x424608, self._dialog, 0)

    def _caption(self):
        text = self.text(self._registers()[0])
        self._control().text = text
        if text.endswith(")"):                                  # the main window's title tells whose turn it is
            self.title_length = len(text)
            self.events.append(f"title {text} {self.state_hash()}")

    def _dialog(self):
        if self._registers()[0] == END_TURN_DIALOG:             # the player goes on in spite of the warnings
            self.u.mem_write(FORM + 0x434, b"\1")

    def watch(self):
        """Starts recording which of the game's instructions run, as {block start: length}."""
        self.blocks = {}
        for first, last in ((0x4367E0, 0x45C300), (0x4028D0, 0x402980)):        # the game, and the library's Val
            self.u.hook_add(UC_HOOK_BLOCK, lambda u, address, size, _: self.blocks.__setitem__(address, size), None, first, last)

    def _registers(self):
        return self.u.reg_read(UC_X86_REG_EDX), self.u.reg_read(UC_X86_REG_ECX)

    def word(self, address):
        return struct.unpack("<h", self.u.mem_read(address, 2))[0]

    def _event(self, name):
        self.events.append(f"{name} {self._registers()[0] & 0xFFFF}")

    def _message(self):
        start = self.u.reg_read(UC_X86_REG_EAX)
        text = bytes(self.u.mem_read(start, 200)).split(b"\0")[0].decode("ascii")
        question = not self._registers()[1] & 4            # a notice has only an OK button
        self.events.append(("confirm " if question else "refuse ") + text)
        return 6 if question and self.answer else 7        # Yes, No

    def _ask(self, name):
        value = self._registers()[0]
        self.asked[name] = value - (1 << 32) if value >> 31 else value

    def _read(self):
        address, length = self._registers()
        data = self.input[self.position:self.position + length]
        self.position += len(data)
        self.u.mem_write(address, data)
        return len(data)

    def _write(self):
        address, length = self._registers()
        self.output += self.u.mem_read(address, length)
        return length

    def _origin(self):
        self.u.mem_write(self._registers()[0], struct.pack("<2i", 0, self.top))

    def reset(self, state, seed=0):
        self.u.mem_write(START, bytes(state))
        self.u.mem_write(SEED, struct.pack("<I", seed))
        self.events, self.opened, self.hidden = [], [], {}
        self.peeks, self.take_over, self.outside = 0, set(), False
        self.u.mem_write(MAP_WINDOW + 0x21A, struct.pack("<6h", -1, -1, 0, -1, -1, -1))
        self.u.mem_write(0x4A0BD0, struct.pack("<I", FORM))

    def poke(self, address, data):
        self.u.mem_write(address, data)

    def poke_words(self, words):
        for address, value in words:
            self.poke(address, struct.pack("<H", value & 0xFFFF))

    def state(self):
        image = bytearray(self.u.mem_read(START, END - START))
        for address, value in self.hidden.items():
            image[address - START:address - START + 4] = value
        return bytes(image)

    def call(self, address, eax=0, edx=0, ecx=0, stack=()):
        """Calls a function with arguments in registers and, last pushed first, on the stack."""
        u = self.u
        u.mem_write(STACK, struct.pack(f"<I{len(stack)}i", RETURN, *stack))
        for register, value in ((UC_X86_REG_EAX, eax), (UC_X86_REG_EDX, edx), (UC_X86_REG_ECX, ecx),
                                (UC_X86_REG_ESP, STACK)):
            u.reg_write(register, value & 0xFFFFFFFF)
        for i, register in enumerate(CALLEE_SAVED):
            u.reg_write(register, 0x11110000 + i)
        self.fault = None
        u.emu_start(address, RETURN, timeout=int(os.environ.get("IC2_CALL_SECONDS", "20")) * 1_000_000)
        if self.fault:
            raise self.fault
        if u.reg_read(UC_X86_REG_EIP) != RETURN or u.reg_read(UC_X86_REG_ESP) != STACK + 4 + 4 * len(stack):
            raise RuntimeError(f"{address:#x} did not return cleanly")
        if any(u.reg_read(r) != 0x11110000 + i for i, r in enumerate(CALLEE_SAVED)):
            raise RuntimeError(f"{address:#x} did not restore its registers")
        value = u.reg_read(UC_X86_REG_EAX)
        return value - (1 << 32) if value >> 31 else value

    def selection(self):
        """The unit map's selection: x, y, map code, city, army, fleet."""
        x, y, code, army, city, fleet = struct.unpack("<6h", self.u.mem_read(MAP_WINDOW + 0x21A, 12))
        return [x, y, code, city, army, fleet]

    def load_data(self, data):
        self.input, self.position = data, 0
        self.call(0x4481A0)

    def load_game(self, data):
        self.input, self.position, self.asked = data, 0, {}
        self.call(0x4487C4)
        return [self.asked[k] for k in ("left", "top", "height", "width")]

    def save_game(self, window):
        self.window, self.output = window, bytearray()
        self.u.mem_write(FORM + 0x24, struct.pack("<2i", window[0], window[1]))
        self.call(0x4484D0)
        return bytes(self.output)
