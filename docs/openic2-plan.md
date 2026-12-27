# OpenIC2: plan

**Goal.** An open engine that plays *Imperial Conquest 2* (1996) as the original does, in the way OpenRCT2 does for
RollerCoaster Tycoon 2: the logic is ported from the original program function by function, and the player supplies
their own copy of the game's data, help, sounds and saves. No original file is shipped.

**Status (2026-12-24):** the owner approved the change of scope. [M1](m1.md) and [M2](m2.md) are complete.
[M3](m3.md) is done: all orders on the map and in dialogs. [M4](m4.md) is done too: battles, checked against recordings of the
running original. [M5](m5.md) is done: the computer nations, checked against recorded games of up to 150 rounds.
[M6](m6.md), a game to play, is built and being tried by the owner.
[M7](m7.md) has begun with corrections of the original's faults, all off unless chosen.

## How it differs from the remake

| | Open Imperial Conquest (`imperial_conquest_2`) | OpenIC2 |
|---|---|---|
| Aim | A modern, moddable game with new campaigns, browser play and AI players | The original game, behaving the same, on modern systems |
| Rules come from | Written specifications, plus designed additions | The original's functions, one by one |
| Data | Ships its own | Reads the player's original DAT, HLP and WAVS |
| Saves | Its own format; imports SAV | The original SAV, read and written |
| Original bugs | A ruleset choice | Kept; any fix is a named option, off by default |

The remake's audit of original AI behaviour shows why a direct port has value: of 229 rows, 120 match, 14 differ, 2 are
missing, 49 are ambiguous and 15 unaudited; the other 29 are approved differences or additions
([inventory](https://github.com/diegoami/openOIC2-re/blob/2ff2c645716f0545ee00681f19c85194af842ec7/docs/reports/2026-11-04-ai-audit195-inventory.md),
summary at its stated revision). OpenIC2 would also be a reference to test the remake against.

## Size

Counted on 2026-12-24 from the saved Ghidra project of the pinned original
(SHA-256 `9d753d5d…38ebba31`):

| Address range | Contents | Functions |
|---|---|---|
| `0x401000`–`0x4367df` | Delphi runtime and visual library (inferred) | about 1,440: replaced by a modern library, not ported |
| `0x4367e0`–`0x45c2ff` | The game | **444**, about 19,700 non-blank lines of decompiled text |

Of the 444, 258 are named window and button handlers (about half the lines) and 186 are unnamed, mostly rules and AI.
The boundary is the first named game class, so a few functions may fall on the wrong side of it. The lines are
decompiler output: a guide to scale, not an effort estimate.

## Method

1. **Port, then tidy.** First a literal port that keeps the original's integer widths, signedness, rounding, order of
   operations and random draws. Names and structure improve only after its tests pass.
2. **Prove each function against the original.** Run the original's function in a CPU emulator (Unicorn) and the port on the
   same input state, then compare memory, return value and random draws. This needs no Windows, Wine or game window, so it
   works in the cloud. Existing research scripts already use Unicorn on this executable.
3. **Then prove whole turns.** Load an original save, end the turn in both, compare the resulting SAV byte for byte. Known
   uninitialised or leftover bytes are listed explicitly, never skipped silently.
4. **Keep a ledger.** One row per function: address, purpose, state (unported, ported, matched), test and known
   differences. "Matched" always names the inputs tried; it does not mean proven for all inputs.

Unlike OpenRCT2's early versions, there is no hybrid stage that patches ported code into the original program. The game is
small enough for the emulator to do that job without modifying an executable.

## Technology (recommended)

**C# on .NET 10**, with the engine as a library that has no window or graphics code.

- It is what the remake uses, so its SAV and DAT parsers, Godot knowledge and test tools can be reused with little change.
- C# can match the original's fixed-width integers exactly. Floating-point code would need care,
  as the original's 80-bit arithmetic is not available in .NET, but M1 found it only around the windows.
- C++, OpenRCT2's present language, would mean rewriting those parts for no clear gain in a turn-based game.

## Milestones

Each ends in something that runs and a stated result.

| | Deliverable | Done when |
|---|---|---|
| **M0 Ground rules** | Owner decisions below; project skeleton; CI that needs no original files | An empty engine builds and tests |
| **M1 Trial** | Function ledger; emulator harness; random generator; DAT loader (`0x4481a0`) and SAV load and save | Every reference save loads and writes back identically, exceptions listed; the harness catches a deliberately wrong port |
| **M2 End of turn** | Calendar, economy, supply, unrest, billing | Turns without AI or battles match the original's SAV |
| **M3 Orders** | Movement, recruitment, transfers, fleets, sieges, diplomacy | Each order from the same save gives the same result and the same refusals |
| **M4 Battles** | Instant and tactical battles, Computer general | The recorded battle corpus replays exactly |
| **M5 Computer nations** | The strategic AI and full seat order | Multi-turn runs with all 16 nations match, same seed |
| **M6 Playable** | Map, windows, sounds and help from the player's own files | A full human game can be played on Windows and Linux |
| **M7 Beyond the original** | Optional fixes, larger windows, faster play, later mods or multiplayer | Each is an option; the engine's defaults still match (since 2026-12-27 the program itself corrects faults by default) |

**M1 is the decision point.** It tests the riskiest assumptions (state layout, random draws, emulator comparison) on code
that is already well understood. Continue only if it works. Its measured pace then gives the first honest estimate for M2–M5.

## Risks

- **Copyright.** A port written from decompiled code may count as a derived work, even with no original files in the
  repository. Similar projects exist, but that is not legal clearance. Decompiler output itself must never be committed.
- **Unspecified state.** Leftover memory, uninitialised bytes and dependence on window events can affect results.
- **Hidden dependence on the interface.** Half the game code sits in window handlers, so rules must be separated from drawing.
- **Split effort.** The remake has open release work. OpenIC2 should not also become a second modern game.
- **Names.** The remake's product name is "Open Imperial Conquest", and "OpenIC2" abbreviates almost the same words. The
  README of each should say plainly which is which.

## Owner decisions

1. **Public or private?** The repository is public. The owner may change that at any time.
2. **Scope of this repository.** Decided: porting is allowed. Recommended for the evidence plan: keep R0–R3 (inventory, repeatability,
   comparator) as OpenIC2's evidence layer, and fold R4–R6 into M2–M5.
3. **Licence.** Decided on 2026-12-25: GPL, version 3 or later, for OpenIC2's own code.
4. **Language.** C#, as recommended, used for M1. Changing it later means redoing M1.
