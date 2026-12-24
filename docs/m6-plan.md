# M6: a game to play – plan

**Status:** the owner chose Avalonia on 2026-12-24. This is the plan as proposed; [m6.md](m6.md) says what became of it.

M6 turns the engine into a game: the map, windows, sounds and help, all read from the player's own files. It is done when a person can
play a full game on Windows and Linux.

## What the original's files already give us

The program contains the design of all its windows in Delphi's form format, and all its pictures.
`src/OpenIC2.Original` reads both. It read all 29 windows of the original, with the place, size, text and font
of every part, plus the buttons' pictures, the map's squares and the five overview maps. Nothing has to be redrawn or measured
from screenshots, and nothing of it has to be in this repository. Sounds are ordinary WAV files beside the program, and `HLP` is
a known format.

The windows are almost entirely made of standard parts: labels, frames, buttons, arrows to raise and lower numbers, options, lists and
text boxes. Only four draw something themselves: the unit map, the area map, the battlefield and the information window.

## Toolkit

| | Avalonia 12 | SDL3 | Godot |
|---|---|---|---|
| Windows, Linux, macOS | yes | yes | yes |
| Buttons, lists, text boxes, menus | included | we write them all | included, in its own style |
| Pixel-exact map | yes, tried | yes | yes |
| Tests of windows without a screen, in CI | included, tried | with extra work | with extra work |
| Fits the plain .NET solution | yes, tried | yes | needs its own editor and project |
| Licence | MIT | zlib | MIT |

**Recommended: Avalonia.** This game is mostly dialogs, and Avalonia is made for those. In a trial it built four of the
original's windows straight from their designs and drew the map from the player's files. Around Rome, 94.8% of the map's points are the same
as in an old screenshot of the original. Most others lie in evenly spaced columns, probably because the screenshot was rescaled. A cleaner comparison, with a
picture taken under Wine, belongs to the first part.

What speaks against it:

- Its build tools send usage data to the maker, unless `AVALONIA_TELEMETRY_OPTOUT=1` is set. The finished game sends nothing. The variable works
  only in newly started build processes. CI and the README would set it. Its documentation says that a build without an Avalonia licence may
  always opt out; that could change.
- It is larger than SDL3, and its controls look like Avalonia's, not like Windows 95's, until we style them.

Godot is what the remake uses. For OpenIC2 it would add an editor and an engine for real-time games without a gain.

## Choices that follow from the original

- **Layout and texts** come from the player's program at every start. OpenIC2 asks for the original's folder once and says clearly if a file is missing
  or is a different version.
- **Windows** stay inside one main window, as in the original, and the player can move them.
- **Size.** The original is small on a modern screen, so whole-number enlargement is part of M6. Further changes belong to M7.
- **Font.** The original asks for Book Antiqua, which many computers do not have. A free font of the same design and widths is needed as a
  substitute, otherwise some labels are cut off, as the trial showed. TeX Gyre Pagella is the candidate; its licence and widths still have to be checked.

## Parts

Each part ends in something to see and try.

1. **Look around:** choose the folder, start a game or open a save, both maps with scrolling and selection, the information window.
2. **Play a turn:** the main menu and toolbar, movement, all dialogs for orders, end of turn, saving, sounds.
3. **Fight:** the battlefield, the dialogs around it, two players at one computer.
4. **Finish:** help, choice of leaders, end of the game, packages for Windows and Linux.

## How it is checked

- What the windows display is compared with the original where its code can run in the emulator, for instance the texts of the information window.
- A fixed set of screens is compared with the running original under Wine. These pictures stay private.
- Tests on an invented window and game run in CI, without a screen.
- One full game is played by a person on each system. That part needs the owner.
- The game must never stop with an error where the original crashed (the division by zero of M3 and M5). The player gets a message, and the
  state before that turn is kept.
