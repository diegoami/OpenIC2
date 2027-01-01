# Playing OpenIC2

OpenIC2 plays *Imperial Conquest 2* (1996) on Windows and Linux. It needs **your own copy of the original**: the folder with `Imperial Conquest 2.exe` and
`Imperial Conquest 2.dat`, and for help and sounds also `Imperial Conquest 2.hlp` and the folder `WAVS`. The original program is only read, never started or changed.

**This is a test version.** Every ending was reached by a test program, but no person has played all 20 years yet. Please report what looks or behaves differently from the original at
<https://github.com/diegoami/OpenIC2/issues>, best with a saved game from just before.

## Getting the original

If you still have the game, use its folder. Otherwise version 1.01 may be copied: its own window *About Imperial Conquest 2* says "This is the full/freeware version of Imperial Conquest 2,
feel free to copy and distribute it", copyright Serious Games 1997.

These sites list it. They have nothing to do with OpenIC2, and **there is no guarantee** for what they offer, now or later. Check what you download for viruses, and do not run any
installer or download manager: the game is a plain archive to unpack.

- <https://homeoftheunderdogs.net/game.php?id=1604>
- <https://goodolddays.net/en/game/Imperial-Conquest-2>

Unpack it into a folder of its own. There should be `Imperial Conquest 2.exe` and `Imperial Conquest 2.dat` in it, with these full names. OpenIC2 was compared with version 1.01, and
says so if yours is another one.

## Starting

1. Download OpenIC2 for Windows or Linux from <https://github.com/diegoami/OpenIC2/releases> and unpack it into another folder. Nothing has to be installed.
2. Start `OpenIC2.exe` on Windows or `./OpenIC2` on Linux. Windows may warn that the program is not signed: *More info*, then *Run anyway*.
3. Choose the folder of the original. OpenIC2 remembers it.
4. *File, New*, tick the nations that people lead, and press OK. *File, Open* also opens saved games of the original, and the original opens those of OpenIC2.

A game ends after 20 years, in 250 BC, or before that if you take all 334 cities, are conquered, or are overthrown.

F1 opens the original's help for the window in front.

## What the original does not have

- **Size** enlarges everything, up to four times.
- **Speed** makes walks on the map and battles faster. The pauses of the original's own window, *Change pauses*, still count and are divided.
  **Fast battles**, in the same menu, lets the computer lead both sides at once, and you see only the result.
- **Show opponent activity**, in **Speed**, keeps your campaign map and the news visible while the computer plays. It highlights army and fleet moves in view
  and briefly centres attacks on your towns, then restores your map position. **Without pauses** skips the animation.
- **Rules** decides how computer nations settle battles among themselves: by comparing strengths, as in 1996, or on the battle map, by the same rules as
  yours. You do not see those battles. The map costs them more men.
- **Watch** lets a program, the *strategist*, lead a nation while you look on, see <https://github.com/diegoami/OpenIC2/blob/main/docs/watching.md>.
- Some faults of the original are corrected, listed at <https://github.com/diegoami/OpenIC2/blob/main/docs/m7.md>. To play with them, start OpenIC2 with `--debug`
  and choose *None, as in 1996* in the menu **Fixes**, which then appears.
- Where the original would crash, the game goes back to before your last order and says so.

On Linux sounds need `paplay`, `pw-play` or `aplay`.

OpenIC2 is free software under the GNU General Public License, version 3 or later. Its code: <https://github.com/diegoami/OpenIC2>.
