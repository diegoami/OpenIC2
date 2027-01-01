# Watching the strategist

The strategist is a program that leads one nation in the player's place. It plays in OpenIC2's own window, by the rules of a player and through the same clicks and dialogs. It sees only
what the original shows a player, see [the trial](strategist-trial.md#what-the-strategist-sees). Large nations it leads to victory now and then, small ones hardly ever.

## In the program

The menu **Watch** has two entries:

- **Watch the strategist play a new game** lets you choose a nation and shows its best recorded result first. Earlier wins come first,
  followed by deadline finishes by final town count and lost games by peak town count. Choose an entry and press **OK** to start a new
  campaign with its seed, strategist settings and rules. The same seed can appear more than once with different profiles.
  Choose **Custom game**, or edit the seed, to use your current Rules and Fixes.
  The program restores your own rules when it finishes watching or when you take over.
- **Let the strategist lead my nation from here** hands over the game you are playing. It has to be the only nation with a player.
  It can lose: only a listed game, played from its start, is known to end as the list says.

The strategist waits until you press **Go on**, so that you can look around and choose a speed first. A new game opens with a large unit map.

For example, Ptolemaic seed 116 has four winning entries. Standard won on turn 300, Mercenary recruiters on turn 352, Expansion on turn 370
and Careful on turn 459. Mercenary recruiters uses two recruiters and sets the cash runway to 12 quarters. Expansion uses a credit share
of 0.92, a unity threshold of 700 and a 14-unit marching stack. Macedonia seed 116 has a Standard win on turn 475 with fixes off. Its
original all-fixes entry reached 325 towns. Bithynia seed 108 won on turn 474 with Capital strikes, which permits three concurrent
strikes and considers a capital a prize from four towns.

These games reached the 20-year limit with the highest town counts recorded for their nations on the 0.1.7 rules:

| Nation | Seed | Profile | Fixes | Towns |
|---|---:|---|---|---:|
| Armenia | 109 | Small shores | All | 321 |
| Thracia | 135 | Capital strikes | All | 325 |
| Gaul | 114 | Standard | All | 267 |
| Celtiberia | 118 | Standard | All | 264 |
| Numidia | 128 | Careful, combined | Off | 248 |
| Illyria | 157 | Survival | All | 143 |

Illyria's Survival profile seeks an early alliance with a strong neighbour at peace, holds off on attacking neutral towns during the first year,
and budgets voluntary spending against cash on hand. Seed 157 allies with Greece on turn zero and peaks at 151 towns.
[Lab trials](https://github.com/diegoami/open_imperial_conquest_lab/pull/42)

While it plays, the main toolbar shows the nation, turn and city count. The Watch buttons have tooltips:

- **Wait** stops it, and **Go on** lets it continue. While it waits, you can move the maps, click on units and cities, and look at the news and the balance sheet.
- **One turn** plays up to the start of the next turn and waits there.
- **I take over** gives you the nation, also in the middle of a battle.

The **Bot log** is at the bottom left and **News** is at the bottom right. Each has its own horizontal and vertical scrollbars. Drag the divider between the two
logs to change their widths, or the divider above them to change their height. Scrolling up lets you read earlier entries while play continues.

When the strategist takes a town, the map stays there for one and a half seconds, at any speed. The town has a red frame, and so have those it brings with it. The Bot log names them.

The toolbar also has the choices of the menu **Speed**, which you can change at any time. A whole game takes hours at the speed of 1996, because of its battles. With *4 x* and *Fast battles* it goes by quickly enough to follow
the campaign, and without pauses it is over in about a minute.

## The record

If you tick **Keep every turn as a saved game**, the game is kept in *OpenIC2/Watched games* in your documents:

- `turn 000.sav` and so on: the game at the start of every turn, 134 KB each. They open in OpenIC2 and in the original. You can go on from any of them, or let the strategist do so.
  The game then takes another course, because the original's saved games do not contain the random numbers.
- `reasons.txt`: what the strategist did and why, with a line of accounts for every turn.

You can delete the folder at any time.

## Inside

- `src/OpenIC2.Strategist` has the strategist and its general. [Its README](../src/OpenIC2.Strategist/README.md) says where they come from.
- The whole watched game is one order of the player's (`src/OpenIC2.App/Watching.cs`). So nothing else can come between, and the window lives on in nested loops, as in all pauses.
- If the original would crash, the last order is taken back, and at the end of a turn chance decides differently, as when a person plays. If anything else goes wrong, the game goes back
  to the start of the turn and is the player's.

## Checks

```sh
src/OpenIC2.AppCheck/bin/Release/net10.0/OpenIC2.AppCheck ORIGINAL --watch
```

plays the listed games in the window without a screen. Each has to end in the turn and with the cities the program says, with every turn saved. Another game is watched at four times the
speed with the toolbar buttons and both logs.
