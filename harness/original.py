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
MAP_WINDOW = 0x700400    # stands in for the unit map window; only its selection fields are used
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


class Original:
    def __init__(self):
        exe = private_file("Imperial Conquest 2.exe", SHA256).read_bytes()
        self.u = u = Uc(UC_ARCH_X86, UC_MODE_32)
        u.mem_map(0, 0x1000)               # fs:[0], the exception chain
        u.mem_map(0x400000, 0x170000)
        u.mem_map(RETURN, 0x1000)
        u.mem_map(0x700000, 0x1000)
        u.mem_map(0x800000, 0x10000)
        pe = struct.unpack_from("<I", exe, 0x3C)[0]
        count, optional = struct.unpack_from("<H", exe, pe + 6)[0], struct.unpack_from("<H", exe, pe + 20)[0]
        for i in range(count):
            _, va, size, offset = struct.unpack_from("<4I", exe, pe + 24 + optional + 40 * i + 8)
            if size:
                u.mem_write(0x400000 + va, exe[offset:offset + size])
        self.input, self.position, self.output = b"", 0, bytearray()
        self.window, self.screen, self.top, self.asked = (0, 0, 0, 0), 600, 0, {}
        self.fault, self.events, self.answer = None, [], True
        # Library and Windows calls: address -> (Python answer, bytes of stack arguments).
        for address, answer, args in (
            (0x403458, None, 0),            # string from buffer
            (0x4032FC, None, 0),            # release string
            (0x402744, None, 0),            # Randomize: the caller has set the seed
            (0x40A75C, lambda: FILE, 4),    # open file
            (0x423290, lambda: self.screen, 0),
            (0x4127A0, lambda: self._ask("left"), 0),
            (0x4127C0, lambda: self._ask("top"), 0),
            (0x420C84, lambda: self._ask("height"), 0),
            (0x420C58, lambda: self._ask("width"), 0),
            (0x4128C4, lambda: self.window[2], 0),
            (0x412880, lambda: self.window[3], 0),
            (0x45BF28, lambda: self._event("sound"), 0),
            (0x45BE94, lambda: self._event("enabled"), 0),
            (0x45BED4, lambda: self._event("disabled"), 0),
            (0x45BA6C, lambda: self.events.append("refresh"), 0),
            (0x45C178, lambda: self.events.append("battle"), 0),
            (0x42D750, self._message, 4),
            # Drawing, buttons and the information window.
            *((address, None, 0) for address in (0x445B38, 0x445D38, 0x4465A8, 0x4460A8, 0x446128, 0x446188, 0x446268,
                                                 0x43B940, 0x43B9F4, 0x43BE5C, 0x43C33C, 0x43C890, 0x43CC40, 0x43CDD8, 0x43CF0C)),
            (0x45C238, lambda: self.events.append(f"falls {self.word(0x4A032C)}"), 0),
        ):
            self._answer(address, answer, args)
        for i, (slot, answer) in enumerate((
            (FILE_METHODS, self._read), (FILE_METHODS + 4, self._write), (FILE_METHODS - 4, None),
            (FORM_METHODS + 0x28, self._origin),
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

    def watch(self):
        """Starts recording which of the game's instructions run, as {block start: length}."""
        self.blocks = {}
        self.u.hook_add(UC_HOOK_BLOCK, lambda u, address, size, _: self.blocks.__setitem__(address, size),
                        None, 0x4367E0, 0x45C300)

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
        self.events = []
        self.u.mem_write(MAP_WINDOW + 0x21A, struct.pack("<6h", -1, -1, 0, -1, -1, -1))
        self.u.mem_write(0x4A0BD0, struct.pack("<I", FORM))

    def poke(self, address, data):
        self.u.mem_write(address, data)

    def poke_words(self, words):
        for address, value in words:
            self.poke(address, struct.pack("<H", value & 0xFFFF))

    def state(self):
        return bytes(self.u.mem_read(START, END - START))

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
        u.emu_start(address, RETURN, timeout=20_000_000)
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
