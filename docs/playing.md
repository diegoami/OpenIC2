# Playing OpenIC2

OpenIC2 plays *Imperial Conquest 2* (1996) on Windows and Linux. It needs **your own copy of the original**: the folder with `Imperial Conquest 2.exe` and
`Imperial Conquest 2.dat`, and for help and sounds also `Imperial Conquest 2.hlp` and the folder `WAVS`. The original program is only read, never started or changed.

**This is a test version.** Every ending was reached by a test program, but no person has played all 20 years yet. Please report what looks or behaves differently from the original at
<https://github.com/diegoami/OpenIC2/issues>, best with a saved game from just before.

## Starting

1. Unpack the archive.
2. Start `OpenIC2.exe` on Windows or `./OpenIC2` on Linux. Windows may warn that the program is not signed: *More info*, then *Run anyway*.
3. Choose the folder of the original. OpenIC2 remembers it.
4. *File, New*, tick the nations that people lead, and press OK. *File, Open* also opens saved games of the original, and the original opens those of OpenIC2.

A game ends after 20 years, in 250 BC, or before that if you take all 334 cities, are conquered, or are overthrown.

F1 opens the original's help for the window in front.

## What the original does not have

- **Size** enlarges everything, up to four times.
- **Speed** makes walks on the map and battles faster. The pauses of the original's own window, *Change pauses*, still count and are divided.
  **Fast battles**, in the same menu, lets the computer lead both sides at once, and you see only the result.
- **Rules** decides how computer nations settle battles among themselves: by comparing strengths, as in 1996, or on the battle map, by the same rules as
  yours. You do not see those battles. The map costs them more men.
- **Watch** lets a program, the *strategist*, lead a nation while you look on, see <https://github.com/diegoami/OpenIC2/blob/main/docs/watching.md>.
- **Fixes** corrects faults of the original. All are off at first, so that the game plays as in 1996.
- Where the original would crash, the game goes back to before your last order and says so.

On Linux sounds need `paplay`, `pw-play` or `aplay`.

OpenIC2 is free software under the GNU General Public License, version 3 or later. Its code: <https://github.com/diegoami/OpenIC2>.
