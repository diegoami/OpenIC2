"""Builds deliberately wrong copies of OpenIC2 and checks that the comparisons or unit tests catch them.

  python3 harness/mutants.py --saves DIR ...
  python3 harness/mutants.py --milestone 7

The folders must include saves made during a battle, or mistakes in the battle block go unnoticed.

Build the solution in Release first. The working tree is not changed; copies are built in a temporary folder.
"""
import argparse
import os
import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

os.environ.setdefault("DOTNET_CLI_TELEMETRY_OPTOUT", "1")
ROOT = Path(__file__).resolve().parent.parent
PROBE = ROOT / "src/OpenIC2.Probe/bin/Release/net10.0"
TESTS = ROOT / "tests/OpenIC2.Tests/bin/Release/net10.0"
M1 = [  # description, file, original text, wrong text
    ("random: multiplier", "DelphiRandom.cs", "0x08088405u", "0x08088404u"),
    ("random: signed limit", "DelphiRandom.cs", "(ulong)(uint)limit * seed) >> 32", "(ulong)((long)limit * seed)) >> 32"),
    ("data: forgotten copy", "GameFiles.cs", "            m.Copy(n + 0x446, n + 0x448, 2);\n", ""),
    ("save: news line lost", "GameFiles.cs", "I16(LastNews) + 1", "I16(LastNews)"),
    ("save: battle words swapped", "GameFiles.cs", "f.Block(BattleFlag, 1);\n        f.Block(BattleWords + 6, 2);",
     "f.Block(BattleWords + 6, 2);\n        f.Block(BattleFlag, 1);"),
    ("save: window size swapped", "GameFiles.cs", "m.SetI16(WindowHeight, window.Height);", "m.SetI16(WindowHeight, window.Width);"),
    ("save: selection kept", "GameFiles.cs", "        m.SetI16(SelectedFleet, -1);\n    }", "    }"),
    ("mercenaries: rounding", "Game.New.cs", "* 3 / 2", "* 3 / 2 + 1"),
    ("mercenaries: empty slot chance", "Game.New.cs", "Random(6) < 5", "Random(6) < 4"),
    ("mercenaries: quality ceiling", "Game.New.cs", "(short)9", "(short)10"),
    ("storms: week boundary", "Game.New.cs", "week <= 5", "week < 5"),
    ("storms: coast ignored", "Game.New.cs", "is >= 20 and <= 99) return", "is >= 21 and <= 99) return"),
    ("storms: fleets missed", "Game.New.cs", "Fleet.At(FindFleet(x, y)) + Fleet.Cell, 1);", "Fleet.At(FindFleet(x, y)) + Fleet.Cell, 0);"),
    ("storms: first code past the coast", "Game.New.cs", "is >= 20 and <= 99) return", "is >= 20 and <= 100) return"),
    ("storms: fleet at last code", "Game.New.cs", "here is >= 300 and <= 347", "here is >= 300 and <= 346"),
    ("storms: lost fleet", "Game.Units.cs", " && m.I16(Fleet.At(f) + Fleet.Owner) > -1) return f;", ") return f;"),
    ("new game: small screen", "Game.New.cs", "screenHeight < 600", "screenHeight <= 600"),
]
M2 = [
    ("week: length of the season", "Game.Week.cs", "+ 2) % 12", "+ 2) % 14"),
    ("week: year changes in spring", "Game.Week.cs", "if (m.I16(Season) == 0) Add16(Year, -1);", "if (m.I16(Season) == 1) Add16(Year, -1);"),
    ("week: recruits wait", "Game.Week.cs", "(short)24, ", "(short)26, "),
    ("city: harvest", "Game.Week.cs", "Forage - 40", "Forage - 41"),
    ("city: harvest under siege", "Game.Week.cs", "harvest = Math.Min(harvest, (short)0);", "harvest = 0;"),
    ("city: siege of building work", "Game.Week.cs", "m.SetI16(fort, m.I16(fort) % 100);", "m.SetI16(fort, m.I16(fort) / 100);"),
    ("city: building order", "Game.Week.cs", "if (m.I16(fort) <= 100) return;", "if (m.I16(fort) < 100) return;"),
    ("army: food aboard", "Game.Week.cs", "troops / 200)", "troops / 201)"),
    ("army: hunger limit", "Game.Week.cs", "if (fed < 10)", "if (fed <= 10)"),
    ("army: morale floor", "Game.Week.cs", "(short)51", "(short)50"),
    ("fleet: winter", "Game.Week.cs", "Math.Min((short)5, (short)(wear * 2))", "Math.Min((short)6, (short)(wear * 2))"),
    ("fleet: shelter", "Game.Week.cs", "> -1) wear /= 2;", "> 0) wear /= 2;"),
    ("fleet: draws", "Game.Week.cs", "&& Random(20) == 0) wear = 30", "&& Random(21) == 0) wear = 30"),
    ("fleet: moves when worn", "Game.Week.cs", ") / 4));", ") / 5));"),
    ("fleet: launch in closed sea", "Game.Units.cs", "x > 213 && y > 98", "x > 213 && y > 99"),
    ("fleet: army lost with it", "Game.Units.cs", "i <= lost", "i < lost"),
    ("army: small units", "Game.Units.cs", "label == 0 ? 10 : 5", "label == 0 ? 10 : 6"),
    ("season: mercenary pay", "Game.Season.cs", "else if (m.I16(army + Army.Money) > 0)", "else if (m.I16(army + Army.Money) >= 0)"),
    ("season: original relations bug fixed", "Game.Season.cs", "NationCount : 8)", "NationCount : NationCount)"),
    ("season: taxes", "Game.Season.cs", "taxBase / 4", "taxBase / 5"),
    ("season: trade", "Game.Season.cs", "Relation.Trade or Relation.Alliance", "Relation.Trade"),
    ("season: leader deposed", "Game.Season.cs", "< 400 ||", "<= 400 ||"),
    ("unrest: distance", "Game.Cities.cs", "< 10\n", "<= 10\n"),
    ("unrest: neighbours", "Game.Cities.cs", ">> owner & 1) == 0 || ", ">> owner & 1) != 0 || "),
    ("defection: loyalty", "Game.Cities.cs", "(short)65", "(short)66"),
    ("defection: list order", "Game.Cities.cs", "))) < 0) position = i;", "))) > 0) position = i;"),
    ("defection: fleets of a fallen nation", "Game.Cities.cs", "if (m.I16(fleet + Fleet.Countdown) == -1) RemoveFleet(f);", "if (m.I16(fleet + Fleet.Countdown) < 100) RemoveFleet(f);"),
    ("revival: number of cities", "Game.Cities.cs", "rising <= 7", "rising <= 6"),
    ("revival: capital", "Game.Cities.cs", "strength > best", "strength >= best"),
    ("relations: ally's wars", "Game.Nations.cs", "relation == Relation.Alliance ? Relation.War : Relation.Alliance", "Relation.Alliance"),
    ("relations: capitals", "Game.Nations.cs", "relation == Relation.War && human", "human"),
    ("leader: same name again", "Game.Nations.cs", "while (CompareStrings(name, n + Nation.Leader) == 0);", "while (false);"),
    ("news: full page", "Game.cs", "m.I16(LastNews) == NewsCapacity - 1", "m.I16(LastNews) == NewsCapacity"),
]
M3 = [
    ("walk: detours", "Game.Moves.cs", "second >= first ? one : two", "second > first ? one : two"),
    ("walk: steep lines", "Game.Moves.cs", "if (line.Steep) (one, two) = (two, one);", ""),
    ("walk: first row", "Game.Moves.cs", "y is <= 0 or", "y is < 0 or"),
    ("walk: computer's last moves", "Game.Moves.cs", "> m.I16(army + Army.Moves)) m.SetI16(army + Army.Moves, 0);", "> m.I16(army + Army.Moves)) { }"),
    ("sail: army aboard", "Game.Moves.cs", "            m.SetI16(army + Army.Y, y);\n        }", "        }"),
    ("supply: price", "Game.Moves.cs", "int price = amount / 5;", "int price = (amount + 1) / 5;"),
    ("supply: purse", "Game.Moves.cs", "> 1000)", "> 1001)"),
    ("embark: room", "Game.Moves.cs", "Fleet.Ships) * 500;", "Fleet.Ships) * 501;"),
    ("embark: a third stays", "Game.Moves.cs", "Add16(army + goods, -(m.I16(army + goods) / 3));", ""),
    ("land: free place", "Game.Moves.cs", "(x, y) = FindNear(x, y, land: true);", "(x, y) = FindNear(x, y, land: false);"),
    ("siege: archers", "Game.Attacks.cs", "UnitType.Archers ? 3 : 1", "UnitType.Archers ? 2 : 1"),
    ("siege: own people", "Game.Attacks.cs", "defence = defence * 9 / 10;", "defence = defence * 8 / 10;"),
    ("siege: least damage", "Game.Attacks.cs", "value * 19 / 20 + 1", "value * 19 / 20"),
    ("siege: losses", "Game.Attacks.cs", "Math.Min((short)15,", "Math.Min((short)16,"),
    ("capture: neighbours", "Game.Attacks.cs", ">= 10) continue;", ">= 9) continue;"),
    ("capture: neighbours' unity", "Game.Attacks.cs", "< 650 &&", "< 600 &&"),
    ("capture: capital moves", "Game.Attacks.cs", "Nation.Cities) > 6 &&", "Nation.Cities) > 5 &&"),
    ("capture: last cities", "Game.Attacks.cs", "Nation.Cities) < 6)", "Nation.Cities) < 5)"),
    ("capital: distance", "Game.Attacks.cs", "distance <= 10", "distance < 10"),
    ("conquest: treasury", "Game.Attacks.cs", "if (m.I32(loser + Nation.Treasury) > 0) Add32", "Add32"),
    ("conquest: neighbours", "Game.Attacks.cs", "            SetNeighbour(n, conqueror);\n", ""),
    ("conquest: old capital's sign", "Game.Attacks.cs", "        DrawCity(capital);\n", ""),
    ("battle: loser's supplies", "Game.Attacks.cs", "Math.Min(m.I16(attacker + Army.Supplies), (short)(troops / 100))", "m.I16(attacker + Army.Supplies)"),
    ("battle: experience", "Game.Attacks.cs", "Math.Max((short)6,", "Math.Max((short)5,"),
    ("battle: peace afterwards", "Game.Attacks.cs", "Nation.Cities) > 7)", "Nation.Cities) > 8)"),
    ("peace: random restart", "Game.Attacks.cs", "m.SetI32(RandomSeed, winner + loser);", ""),
    ("peace: allies", "Game.Attacks.cs", "if (AreNeighbours(ally, enemy) ||", "if (AreNeighbours(enemy, ally) ||"),
    ("sea fight: tie", "Game.Attacks.cs", "= defence < attack ? (a, d, attack", "= defence <= attack ? (a, d, attack"),
    ("click: right button", "Game.Orders.cs", "        if (rightButton)\n", "        if (!rightButton)\n"),
    ("click: boarding limit", "Game.Orders.cs", "/ 500 > m.I16", "/ 500 >= m.I16"),
    ("click: docked fleet", "Game.Orders.cs", "CityOfNationNextTo(owner, x, y) >= 0", "CityOfNationNextTo(owner, x, y) > 400"),
    ("join: troops", "Game.Orders.cs", "> 100000)", "> 90000)"),
    ("disband: goods", "Game.Orders.cs", "Add16(City.At(city) + City.Supplies, m.I16(army + Army.Supplies));", ""),
]

DIALOGS = [  # the first word or two name the dialog to try
    ("fortify: siege", "Dialogs/Works.cs", "if (IsBesieged(s.City))", "if (IsBesieged(s.City) && fort > 101)"),
    ("fortify: limit", "Dialogs/Works.cs", "(short)(100 - m.I16(Record + City.Fort))", "(short)(101 - m.I16(Record + City.Fort))"),
    ("fortify: takes time", "Dialogs/Works.cs", "points * 100);", "points);"),
    ("repair: price", "Dialogs/Works.cs", "* points / 5;", "/ 5 * points;"),
    ("repair: moves", "Dialogs/Works.cs", "                m.SetI16(Record + Fleet.Moves, 0);\n", ""),
    ("repair: army aboard", "Dialogs/Works.cs", "Fleet.Army) >= 0) events.Refuse(\"A fleet", "Fleet.Army) > 0) events.Refuse(\"A fleet"),
    ("tax: income on show", "Dialogs/Works.cs", "* rate / 100", "/ 100 * rate"),
    ("build: city in use", "Dialogs/Works.cs", "distance = 2000;", "distance = 900;"),
    ("build: nearest", "Dialogs/Works.cs", "if (distance < nearest)", "if (distance <= nearest)"),
    ("build: least size", "Dialogs/Works.cs", "Math.Max((short)10,", "Math.Max((short)9,"),
    ("build: time", "Dialogs/Works.cs", "Fleet.Countdown, 24)", "Fleet.Countdown, 23)"),
    ("recruits: weak city", "Dialogs/Recruits.cs", "fort % 100 : fort) <= 74", "fort % 100 : fort) <= 75"),
    ("recruits: capital first", "Dialogs/Recruits.cs", "+ (c == capital ? 1 : 0)", ""),
    ("recruits: all cities", "Dialogs/Recruits.cs", "if (withRecruits > 1)", "if (withRecruits > 2)"),
    ("recruits: mobilisation", "Dialogs/Recruits.cs", "Nation.Mobilization) + 1);", "Nation.Mobilization));"),
    ("recruits: price", "Dialogs/Recruits.cs", "troops / 200 * m.I16(UnitType.At(type) + UnitType.RecruitPrice)));", "troops * m.I16(UnitType.At(type) + UnitType.RecruitPrice) / 200));"),
    ("recruits: stale line", "Dialogs/Recruits.cs", "                unitLines.Add(Line(type,", "                slots[unitLines.Count] = (short)slot;\n                unitLines.Add(Line(type,"),
    ("recruits: too early", "Dialogs/Recruits.cs", "Recruit.State) > 15", "Recruit.State) > 14"),
    ("recruits: last army only", "Dialogs/Recruits.cs", "distance < 6)) found = a;", "distance < 6)) { found = a; break; }"),
    ("recruits: computer's reach", "Dialogs/Recruits.cs", "distance < 6", "distance < 5"),
    ("recruits: names run out", "Dialogs/Recruits.cs", "number < 99", "number < 100"),
    ("recruits: numbers in names", "Dialogs/Recruits.cs", "return minus ? -(int)value : (int)value;", "return (int)value;"),
    ("recruits: 11th to 13th", "Dialogs/Dialog.cs", "is >= 11 and <= 13", "is >= 11 and <= 12"),
    ("mercenaries: wages", "Dialogs/Mercenaries.cs", "(short)((short)(troops * m.I16(UnitType.At(Offer(offer, 6)) + UnitType.Price) / 1000) * Offer(offer, 10))",
     "(short)(troops * m.I16(UnitType.At(Offer(offer, 6)) + UnitType.Price) * Offer(offer, 10) / 1000)"),
    ("mercenaries: supplies", "Dialogs/Mercenaries.cs", "/ troops < 15", "/ troops < 16"),
    ("mercenaries: fleet", "Dialogs/Mercenaries.cs", "+ troops) / 500 >", "+ troops) / 500 >="),
    ("mercenaries: next in line", "Dialogs/Mercenaries.cs", "for (int i = chosen; i < 9; i++)", "for (int i = chosen; i < 8; i++)"),
    ("mercenaries: last place", "Dialogs/Mercenaries.cs", "u == Army.UnitCount - 1 || ", ""),
    ("politics: offered trade", "Dialogs/Politics.cs", "partners == 3 && !offered", "partners == 3"),
    ("politics: former partner", "Dialogs/Politics.cs", "wanted[nation] != Relation.Trade) partners--;", "wanted[nation] != Relation.Trade) { }"),
    ("politics: ally at war", "Dialogs/Politics.cs", "Relation.Alliance && game.IsAtWar(n))", "Relation.Alliance && n > 99)"),
    ("politics: poorest partner", "Dialogs/Politics.cs", "taxBase < least", "taxBase <= least"),
    ("politics: old grudges", "Dialogs/Politics.cs", "(Current(n) > -1 || wanted[n] == Relation.War)", "true"),
    ("units: split limit", "Dialogs/Units.cs", "* 2 / 5)", "* 2 / 5 + 1)"),
    ("units: split sizes", "Dialogs/Units.cs", "UnitType.StandardSize) / 5);", "UnitType.StandardSize) / 6);"),
    ("units: new name", "Dialogs/Units.cs", "Ordinal(count + 1)", "Ordinal(count)"),
    ("units: joined quality", "Dialogs/Units.cs", "quality / units.Count);", "(quality + 1) / units.Count);"),
    ("units: joined size", "Dialogs/Units.cs", "UnitType.StandardSize))\n                game.events.Refuse(\"These", "UnitType.StandardSize) + 999)\n                game.events.Refuse(\"These"),
    ("units: disband far from home", "Dialogs/Units.cs", "if (city == -1 && regular)", "if (city == -1)"),
    ("units: mobilisation", "Dialogs/Dialog.cs", "(short)(mobilization - 1 -", "(short)(mobilization -"),
    ("armies: supplies", "Dialogs/Transfers.cs", "army[Army.Supplies] + 1)", "army[Army.Supplies])"),
    ("armies: purse", "Dialogs/Transfers.cs", "(short)(1000 - second[Army.Money])", "(short)(1001 - second[Army.Money])"),
    ("armies: moves", "Dialogs/Transfers.cs", "                    to[Army.Moves] = 0;\n", ""),
    ("armies: fleet's room", "Dialogs/Transfers.cs", "(to.Troops + troops) / 500 >", "(to.Troops + troops) / 501 >"),
    ("armies: leftover supplies", "Dialogs/Transfers.cs", "            PassOnSupplies(secondNumber, firstNumber);\n", ""),
    ("armies: selection", "Dialogs/Transfers.cs", "                map.Army = secondNumber;\n", ""),
    ("split army: cancel", "Dialogs/Transfers.cs", "if (splitting) game.RemoveArmy(secondNumber);", ""),
    ("split army: new one first", "Dialogs/Transfers.cs", "Army.UnitAt(a, 0) + Unit.Troops) == 0;", "Army.UnitAt(a, 0) + Unit.Troops) < 0;"),
    ("fleets: supplies", "Dialogs/Transfers.cs", "(short)(second[Fleet.Ships / 2] * 8)", "(short)(second[Fleet.Ships / 2] * 8 - second[Fleet.Supplies / 2])"),
    ("fleets: emptied", "Dialogs/Transfers.cs", "            if (m.I16(Fleet.At(secondNumber) + Fleet.Ships) == 0) Empty(secondNumber, firstNumber);\n", ""),
    ("split fleet: least size", "Dialogs/Transfers.cs", "< 20)", "< 19)"),
    ("split fleet: condition", "Dialogs/Transfers.cs", "Fleet.Condition, m.I16(fleet + Fleet.Condition)", "Fleet.Condition, 100"),
    ("supply army: fleet's room", "Dialogs/Supply.cs", "if (forArmy && fleet > -1) moved = Math.Max(", "if (self > 999) moved = Math.Max("),
    ("supply army: price", "Dialogs/Supply.cs", "int price = buying / 5;", "int price = (buying + 4) / 5;"),
    ("supply army: money", "Dialogs/Supply.cs", "(short)(m.I16(OurMoney) * 5)", "(short)(m.I16(OurMoney) * 5 + 5)"),
    ("supply fleet: wrong fleet", "Dialogs/Supply.cs", "line == 3 ? (first == 2 ? 2 : 1)", "line == 3 ? (first == 2 ? 1 : 2)"),
    ("supply fleet: better city first", "Dialogs/Supply.cs", "City.Supplies) < m.I16(City.At(cities[1])", "City.Supplies) > m.I16(City.At(cities[1])"),
    ("supply fleet: treasury", "Dialogs/Supply.cs", "bool fromFleet = forArmy && fleet > -1;", "bool fromFleet = fleet > -1;"),
]

BATTLES = [
    ("placing: attacker's rows", "Battles/Battle.cs", "at.Y < 3", "at.Y < 4"),
    ("placing: thirteen in a row", "Battles/Battle.cs", "i % 13", "i % 14"),
    ("placing: morale", "Battles/Battle.cs", "Math.Min((short)90, morale)", "Math.Min((short)91, morale)"),
    ("placing: computer's morale", "Battles/Battle.cs", "Army.Morale, 3);", "Army.Morale, 2);"),
    ("placing: line-up", "Battles/Battle.cs", "if (Value(j) > Value(best))", "if (Value(j) >= Value(best))"),
    ("placing: formations", "Battles/BattleComputer.cs", "(9, 1)", "(9, -1)"),
    ("placing: third row", "Battles/BattleComputer.cs", "if (y + back != front + back * 3) y += back;", "y += back;"),
    ("turn: slow advance", "Battles/Battle.cs", "nearest > 2 &&", "nearest > 3 &&"),
    ("turn: ten turns", "Battles/Battle.cs", "m.I16(BattleTurn) < 10) Set", "m.I16(BattleTurn) < 11) Set"),
    ("turn: who starts", "Battles/Battle.cs", "else m.SetU8(BattleFlag, 1);", "else { m.SetU8(BattleFlag, 1); m.SetI16(BattleSide, 1); }"),
    ("click: range", "Battles/Battle.cs", "Distance(at, Place(selected)) <= TypeOf", "Distance(at, Place(selected)) < TypeOf"),
    ("click: attack without moves", "Battles/Battle.cs", "Get(selected, BattleUnit.Moves) < 1 ||", ""),
    ("click: second try", "Battles/Battle.cs", "if (Distance(Place(u), at) > 0 && Get(u, BattleUnit.Moves) > 0) Move(u, at);", ""),
    ("walk: diagonal lines", "Battles/Battle.cs", "bool steep = dx < dy;", "bool steep = dx <= dy;"),
    ("walk: detours", "Battles/Battle.cs", "next = second < first ? other : one;", "next = second <= first ? other : one;"),
    ("walk: caution", "Battles/Battle.cs", "Strength(u, enemy) <= Strength(enemy, u)", "Strength(u, enemy) < Strength(enemy, u) / 2"),
    ("walk: archers stop", "Battles/Battle.cs", "&& (!archers || !shots))", ")"),
    ("shot: double when close", "Battles/Battle.cs", "< TypeOf(u, UnitType.Range)) strength += strength;", "<= TypeOf(u, UnitType.Range)) strength += strength;"),
    ("shot: limit", "Battles/Battle.cs", "(short)(troops / 3)", "(short)(troops / 4)"),
    ("shot: morale", "Battles/Battle.cs", "losses * 35 /", "losses * 40 /"),
    ("attack: helpers", "Battles/Battle.cs", "Math.Min((short)4, (short)Attackers(target))", "Math.Min((short)3, (short)Attackers(target))"),
    ("attack: attacker's losses", "Battles/Battle.cs", "defence / attack / 12 + 1", "defence / attack / 11 + 1"),
    ("attack: most losses", "Battles/Battle.cs", "(short)(targetTroops * 4 / 10)", "(short)(targetTroops * 4 / 9)"),
    ("attack: morale", "Battles/Battle.cs", "targetTroops / targetLosses < troops / losses", "targetTroops / targetLosses <= troops / losses"),
    ("rout: smallest unit", "Battles/Battle.cs", "/ 25 <= Get", "/ 24 <= Get"),
    ("rout: test", "Battles/Battle.cs", "Random(morale) > 29", "Random(morale) > 30"),
    ("rout: friends", "Battles/Battle.cs", "BattleUnit.Morale) < 30) Remove", "BattleUnit.Morale) < 29) Remove"),
    ("rout: enemies' targets", "Battles/Battle.cs", "                if (Get(i, BattleUnit.Target) == u) Set(i, BattleUnit.Target, -1);\n", ""),
    ("computer: favourite enemies", "Battles/BattleComputer.cs", "ChooseTarget(type, 2, 0, -1)", "ChooseTarget(type, 0, 2, -1)"),
    ("computer: crowded target", "Battles/BattleComputer.cs", "others < 4 ?", "others < 5 ?"),
    ("computer: archers' distance", "Battles/BattleComputer.cs", "Place(target)) < 3) ShootAll", "Place(target)) < 2) ShootAll"),
    ("computer: last move", "Battles/BattleComputer.cs", "Get(u, BattleUnit.Moves) != 1 &&", "Get(u, BattleUnit.Moves) != 0 &&"),
    ("computer: clear line", "Battles/BattleComputer.cs", "while (++count < dx);", "while (++count <= dx);"),
    ("computer: shots run out", "Battles/BattleComputer.cs", "|| !game.Fixed(Fixes.Shots)", "|| false"),
    ("computer: brave attacks", "Battles/BattleComputer.cs", "strength * 2 / 3 <", "strength * 3 / 4 <"),
    ("computer: archers as targets", "Battles/BattleComputer.cs", "strength += (short)(strength / 4);", "strength += (short)(strength / 400);"),
    ("computer: idle order", "Battles/BattleComputer.cs", "if (values[j] < values[least])", "if (values[j] <= values[least])"),
    ("computer: way round", "Battles/BattleComputer.cs", "roomOnRight ? -1 : 1", "roomOnRight ? 1 : -1"),
    ("computer: rows", "Battles/BattleComputer.cs", "below < 1 ? -1 : 1", "below < 0 ? -1 : 1"),
    ("computer: taking over", "Battles/BattleComputer.cs", "            m.SetU8(BattleInterrupted, 1);\n", ""),
    ("information: enemy's morale", "Battles/BattleInfo.cs", "if (nation == m.I16(BattleNation))", "if (nation >= 0)"),
    ("information: morale's name", "Battles/BattleInfo.cs", "BattleUnit.Morale) - 27)", "BattleUnit.Morale) - 28)"),
    ("information: two-digit shots", "Battles/BattleInfo.cs", "if (shots > 9)", "if (shots > 99)"),
    ("result: experience", "Battles/AfterBattle.cs", "Math.Max((short)6,", "Math.Max((short)5,"),
    ("result: supplies", "Battles/AfterBattle.cs", "(short)(troops / 100)));", "(short)(troops / 99)));"),
    ("result: peace offers", "Battles/AfterBattle.cs", "Nation.Cities) > 7", "Nation.Cities) > 8"),
    ("terms: limit", "Battles/AfterBattle.cs", "Nation.Cities) * 20 +", "Nation.Cities) * 21 +"),
    ("terms: who pays", "Battles/AfterBattle.cs", "Nation.Treasury, -sum);", "Nation.Treasury, sum);"),
    ("pauses: limit", "Battles/AfterBattle.cs", "Math.Min((short)30,", "Math.Min((short)31,"),
    ("pauses: computer's", "Battles/AfterBattle.cs", "Nation.Human) == 0) Set(", "Nation.Human) > 1) Set("),
]

COMPUTER = [
    ("turns: seat order", "Computer/Turns.cs", "m.I16(SeatOrder + m.I16(CurrentSeat) * 2)", "m.I16(CurrentSeat)"),
    ("turns: army that moves up", "Computer/Turns.cs", "== last) m.SetI16(Fleet.At(f) + Fleet.Army, a);", "== last) { }"),
    ("turns: offers of trade", "Computer/Turns.cs", "poorest < TaxBase(other)", "poorest <= TaxBase(other) + 200"),
    ("turns: offers of alliances", "Computer/Turns.cs", "AreNeighbours(nation, other) && !IsAtWar(nation)", "!IsAtWar(nation)"),
    ("turns: overthrown", "Computer/Turns.cs", "Nation.Unity) < 400", "Nation.Unity) < 300"),
    ("turns: debts", "Computer/Turns.cs", "Nation.Wealth) / -500 || treasury", "Nation.Wealth) / -5 || treasury"),
    ("turns: warning about supplies", "Computer/Turns.cs", "SupplyRate(a) < 20", "SupplyRate(a) < 5"),
    ("turns: warning about wages", "Computer/Turns.cs", "* m.I16(unit + Unit.Quality) / 5);", "* m.I16(unit + Unit.Quality) / 50);"),
    ("turns: five warnings", "Computer/Turns.cs", "warnings.Take(5)", "warnings.Take(3)"),
    ("turns: fallen player's nation", "Computer/Turns.cs", "if (AnyHuman && !humansTurn) Play();", ""),
    ("roads: line's last square", "Computer/Roads.cs", ".Take(length - 1)", ".Take(length)"),
    ("roads: shore", "Computer/Roads.cs", "SetRoute(nearest, beyond);", "SetRoute(nearest, shore);"),
    ("roads: closed seas", "Computer/Roads.cs", "&& (water || !IsClosedSea(at.X, at.Y))", ""),
    ("roads: fleets in any water", "Computer/Roads.cs", " || (IsWater(Ahead(i)) && (m.U8(FleetsMove) & 1) != 0)", ""),
    ("roads: islands", "Computer/Roads.cs", "m.I16(r) < at.X && at.X", "m.I16(r) <= at.X && at.X"),
    ("roads: north and south", "Computer/Roads.cs", "at.Y < m.I16(NorthernShores + i * 4 + 2)) south", "at.Y <= m.I16(NorthernShores + i * 4 + 2)) south"),
    ("roads: nearest junction", "Computer/Roads.cs", "distance < commonDistance", "distance <= commonDistance"),
    ("roads: towards the goal", "Computer/Roads.cs", "return toGoal > -1 ? toGoal : toHub;", "return toHub > -1 ? toHub : toGoal;"),
    ("roads: sea hub", "Computer/Roads.cs", "0 => (1, 25, 9)", "0 => (1, 25, 14)"),
    ("roads: stuck", "Computer/Roads.cs", "            if (way is { } next) MoveArmy(a, next.X, next.Y);\n            Add16(army + Army.Moves, -1);", "            Add16(army + Army.Moves, -1);"),
    ("roads: old way", "Computer/Roads.cs", "bool hasWay = oldWay;", "bool hasWay = false;"),
    ("roads: sailing on", "Computer/Roads.cs", "way is not null && to.X > -1) Sail(f, to);", "way is not null && to.X > -1) { }"),
    ("roads: supplies for a fleet", "Computer/Roads.cs", "Fleet.Ships) * 8 -", "Fleet.Ships) * 9 -"),
    ("roads: repairs", "Computer/Roads.cs", "condition < 95", "condition < 90"),
    ("armies: siege or battle", "Computer/Armies.cs", "enemyDistance <= moves * 2)) March", "enemyDistance <= moves * 3)) March"),
    ("armies: hungry", "Computer/Armies.cs", "ArmyTroops(a) / 500 >= supplies", "ArmyTroops(a) / 400 >= supplies"),
    ("armies: second thoughts", "Computer/Armies.cs", "cityValue > 85)", "cityValue > 95)"),
    ("armies: threats at home", "Computer/Armies.cs", "war ? 20 : 10", "war ? 15 : 10"),
    ("armies: how many turn back", "Computer/Armies.cs", "threats.Count + 2", "threats.Count + 1"),
    ("armies: mercenaries", "Computer/Armies.cs", "money <= 50 ||", "money <= 200 ||"),
    ("armies: supplies at the capital", "Computer/Armies.cs", "IsCapital(c) ? -20 : 0", "IsCapital(c) ? -10 : 0"),
    ("armies: value of a capital", "Computer/Armies.cs", "if (IsCapital(c) && defence * 2 / 3 < strength) value *= 2;", ""),
    ("armies: overseas", "Computer/Armies.cs", "if (IsOverseas(CityPlace(c), ArmyPlace(a))) value -= value / 2;", ""),
    ("armies: weak enemy", "Computer/Armies.cs", "value += 1000;", "value += 100;"),
    ("armies: guarded capital", "Computer/Armies.cs", "ArmyPlace(other)) < 10);", "ArmyPlace(other)) < 5);"),
    ("fleets: harbour", "Computer/Armies.cs", "distance += 50;", "distance += 5;"),
    ("fleets: in port", "Computer/Armies.cs", "Fleet.Supplies) > 0) distance = -1;", "Fleet.Supplies) > 0) distance = 40;"),
    ("fleets: enemy in port", "Computer/Armies.cs", "            if (CityOfNationNextTo(owner, m.I16(fleet + Fleet.X), m.I16(fleet + Fleet.Y)) != -1) continue;\n", ""),
    ("state: no war in winter", "Computer/Statecraft.cs", " || m.I16(Season) == Winter", ""),
    ("state: strongest pretext", "Computer/Statecraft.cs", "advantage > best)", "advantage >= best)"),
    ("state: strong allies", "Computer/Statecraft.cs", "&& !strongAlly &&", "&&"),
    ("state: title of 48 letters", "Computer/Statecraft.cs", "TurnTitle.Length != 48", "true"),
    ("state: richer partners", "Computer/Statecraft.cs", "Nation.TaxBase) >= m.I16(Nation.At(n) + Nation.TaxBase)", "Nation.TaxBase) > m.I16(Nation.At(n) + Nation.TaxBase)"),
    ("state: danger near the capital", "Computer/Statecraft.cs", "danger += strength / 4;", "danger += strength / 3;"),
    ("state: taxes", "Computer/Statecraft.cs", "Nation.Wealth) / 2000)", "Nation.Wealth) / 1000)"),
    ("state: hard times", "Computer/Statecraft.cs", "m.I16(tax) + 9)", "m.I16(tax) + 8)"),
    ("state: waiting recruits", "Computer/Statecraft.cs", "ready > 3)", "ready > 2)"),
    ("state: eight recruits", "Computer/Statecraft.cs", "hired < 8;", "hired < 9;"),
    ("state: kinds of recruits", "Computer/Statecraft.cs", "< 75 => 2, < 90 => 3", "< 76 => 2, < 90 => 3"),
    ("state: recruiting near the enemy", "Computer/Statecraft.cs", "all / 3 >= atCapital", "all / 2 >= atCapital"),
    ("state: second fleet", "Computer/Statecraft.cs", "fleets == 1 && cities > 50", "fleets == 1 && cities > 30"),
    ("state: small units", "Computer/Statecraft.cs", "StandardSize(unit) * 2 / 3)", "StandardSize(unit) / 2)"),
    ("state: weak mercenaries", "Computer/Statecraft.cs", "StandardSize(unit) / 6) RemoveUnit", "StandardSize(unit) / 8) RemoveUnit"),
    ("state: small armies", "Computer/Statecraft.cs", "ArmyPlace(b)) >= 18", "ArmyPlace(b)) >= 12"),
    ("state: small fleets", "Computer/Statecraft.cs", "FleetPlace(g)) >= 34", "FleetPlace(g)) >= 24"),
]

WINDOWS = [
    ("lines: padded number", "Windows/Information.cs", ".PadRight(10)", ".PadRight(9)"),
    ("lines: line forgotten", "Windows/Information.cs", "        SetLine(9, Text(\" \"));\n", ""),
    ("lines: relations", "Windows/Information.cs", "relation > 0 ? StringAt", "relation >= 0 ? StringAt"),
    ("lines: works in progress", "Windows/Information.cs", "Number(fort > 100 ? fort % 100 : fort)", "Number(fort)"),
    ("lines: a city's recruits", "Windows/Information.cs", "recruits > 0 ? [", "recruits > 1000 ? ["),
    ("lines: moderate tribute", "Windows/Information.cs", "< 31 => Text", "< 32 => Text"),
    ("lines: morale", "Windows/Information.cs", "Army.Morale) - 51) / 4", "Army.Morale) - 50) / 4"),
    ("lines: pay of mercenaries", "Windows/Information.cs", "pay * m.I16(unit + Unit.Quality) / 5", "pay / 5 * m.I16(unit + Unit.Quality)"),
    ("lines: army aboard", "Windows/Information.cs", "line > 9; line--", "line > 10; line--"),
    ("lines: rough sea", "Windows/Information.cs", 'Fleet.Cell) == 0 ? "calm"', 'Fleet.Cell) >= 0 ? "calm"'),
    ("lines: mercenaries elsewhere", "Windows/Information.cs", " || m.I16(unit + 2) != y", ""),
    ("lines: own units only", "Windows/Information.cs", "        if (m.I16(Army.At(a) + Army.Owner) != m.I16(CurrentNation)) return;\n", ""),
    ("maps: size of a city", "Windows/Maps.cs", "(code - MapCode.FirstCity) / 16, ", "(code - MapCode.FirstCity) / 20, "),
    ("maps: fleet's picture", "Windows/Maps.cs", "TileSet.Fleets, (code - MapCode.FirstFleet) / 16", "TileSet.Fleets, (code - MapCode.FirstFleet) % 16"),
    ("maps: right edge", "Windows/Maps.cs", "MapWidth - 1 - Whole(width - 15))));", "MapWidth - Whole(width - 15))));"),
    ("maps: centre", "Windows/Maps.cs", "(short)(height / 64) - 30", "(short)(height / 64)"),
    ("maps: dead nations' capitals", "Windows/Maps.cs", "Nation.Unity) > 0 && IsShown(n)", "Nation.Unity) >= 0 && IsShown(n)"),
    ("maps: fleets being built", "Windows/Maps.cs", "m.I16(Fleet.At(f) + Fleet.Countdown) == -1 && ", ""),
    ("maps: order of all marks", "Windows/Maps.cs", ".. Show(3), .. Show(2)]", ".. Show(2), .. Show(3)]"),
    ("maps: nation of old marks", "Windows/Maps.cs", "            if (kind < 5) game.ShownNation = subject;\n", ""),
    ("maps: fifty marks", "Windows/Maps.cs", "Remembered = 50", "Remembered = 49"),
    ("maps: a city found", "Windows/Maps.cs", "if (kind == 10) white = true;", ""),
    ("leaders: unity", "Windows/Leaders.cs", "human ? 500 : 450", "human ? 450 : 500"),
    ("leaders: long names", "Windows/Leaders.cs", "LongestLeaderName = 25", "LongestLeaderName = 24"),
    ("reports: tribute", "Windows/Reports.cs", "Nation.TaxBase) >> 2", "Nation.TaxBase) >> 2 << 1"),
    ("reports: limit of debts", "Windows/Reports.cs", "<= 10000 => limit % 500", "<= 10000 => limit % 1000"),
    ("reports: reason", "Windows/Reports.cs", "Nation.Unity) < 400 ?", "Nation.Unity) <= 400 ?"),
    ("reports: years", "Windows/Reports.cs", "year < 269 ?", "year < 270 ?"),
]


UNIT_TESTS = {
    ("conquest news: a last town's defection is silent", "Game.Cities.cs",
     "            if (!duringCapture && Fixed(Fixes.ConquestNews)) AnnounceConqueredNation(from, to);\n", ""):
        ("OpenIC2.Engine", "WeekTests.The_news_reports_a_conquest_when_the_last_town_falls"),
    ("joint alliance: a declaration fails to include the partner", "Game.Nations.cs",
     "            ShareWar(nation, other);\n            ShareWar(other, nation);", ""):
        ("OpenIC2.Engine", "JointAllianceTests.New_wars_are_shared_even_when_the_enemy_declares_them"),
    ("joint alliance: an outside alliance takes precedence", "Game.Nations.cs",
     " || JointAllies(nation, third)", ""):
        ("OpenIC2.Engine", "JointAllianceTests.A_third_party_alliance_cannot_turn_the_pair_against_each_other"),
    ("joint alliance: a peace settlement can dissolve the pact", "Game.Nations.cs",
     "        if (!conquest && JointAllies(nation, other)) return;\n", ""):
        ("OpenIC2.Engine", "JointAllianceTests.A_separate_peace_keeps_the_pact_but_does_not_end_the_partners_war"),
    ("cargo: clear the fleet on the army's square", "Game.Units.cs", "else if (Fixed(Fixes.Cargo))", "else if (Fixed(Fixes.None))"):
        ("OpenIC2.Engine", "FixesTests.AnArmyLostAtSeaLeavesItsOwnFleet"),
    ("cargo: keep removing units after cargo is gone", "Game.Units.cs", "i <= lost && (Aboard() > -1 || !Fixed(Fixes.Cargo))", "i <= lost"):
        ("OpenIC2.Engine", "FixesTests.FleetDamageStopsAfterTheLastEmbarkedUnit"),
    ("council: never pay mercenaries ahead", "Council.cs", "            if (gain <= cost)\n", "            if (gain <= cost + 1)\n"):
        ("OpenIC2.Strategist", "StrategistTests.TheCouncilWeighsPayAheadAgainstAvailableCredit"),
    ("council: pay mercenaries ahead regardless of cost", "Council.cs", "            if (gain <= cost)\n", "            if (gain <= 0)\n"):
        ("OpenIC2.Strategist", "StrategistTests.TheCouncilWeighsPayAheadAgainstAvailableCredit"),
}


def run(mutant, saves):
    name, file, old, new = mutant
    assembly, test = UNIT_TESTS.get(mutant, ("OpenIC2.Engine", ""))
    with tempfile.TemporaryDirectory() as d:
        work = Path(d)
        shutil.copy(ROOT / "Directory.Build.props", work)
        ignored = shutil.ignore_patterns("bin", "obj")
        shutil.copytree(ROOT / "src/OpenIC2.Engine", work / "OpenIC2.Engine", ignore=ignored)
        if assembly == "OpenIC2.Strategist":
            shutil.copytree(ROOT / "src/OpenIC2.Strategist", work / assembly, ignore=ignored)
        source = work / assembly / file
        text = source.read_text(encoding="utf-8")
        if text.count(old) != 1:
            return name, f"STALE: text found {text.count(old)} times"
        source.write_text(text.replace(old, new), encoding="utf-8")
        build = subprocess.run(["dotnet", "build", f"{assembly}/{assembly}.csproj", "-c", "Release", "--nologo", "-v", "q",
                                "-o", str(work / "out")], cwd=work, capture_output=True, text=True)
        if build.returncode:
            return name, "DOES NOT BUILD"
        if test:
            shutil.copytree(TESTS, work / "tests")
            shutil.copy(work / f"out/{assembly}.dll", work / "tests")
            check = subprocess.run(["dotnet", "vstest", "OpenIC2.Tests.dll", f"--TestCaseFilter:FullyQualifiedName=OpenIC2.Tests.{test}"],
                                   cwd=work / "tests", capture_output=True, text=True)
            if check.returncode:
                return name, f"caught by: {test}" if f"Failed OpenIC2.Tests.{test}" in check.stdout else "TEST RUN FAILED"
            return name, "MISSED"
        shutil.copytree(PROBE, work / "probe")
        shutil.copy(work / "out/OpenIC2.Engine.dll", work / "probe")
        script = "m1.py" if mutant in M1 else "m2.py" if mutant in M2 else "m3.py" if mutant in M3 else "m4.py" if mutant in BATTLES else "m5.py" if mutant in COMPUTER else "m6.py" if mutant in WINDOWS else "m3_dialogs.py"
        options = ["--fail-fast", "--games", "400"] if mutant in BATTLES else ["--fail-fast", "--games", "360"] if mutant in COMPUTER else ["--games", "100"] if mutant in WINDOWS else ["--fail-fast", "--games", "400", "--only", name.split(":")[0]] if mutant in DIALOGS else ["--fail-fast", "--games", "440"] if mutant in M3 else ["--quick", "--limit", "20"] if mutant in M1 else [
            "--fail-fast", "--limit", "20", "--turns", "2", "--stress", "400"]
        check = subprocess.run([sys.executable, str(ROOT / "harness" / script), "--jobs", "1",
                                *options, "--probe", str(work / "probe/OpenIC2.Probe.dll"), "--saves", *saves],
                               capture_output=True, text=True)
        failed = [line[5:].split(":")[0] for line in check.stdout.splitlines() if line.startswith("FAIL")]
        if check.returncode and not failed:
            return name, "CRASHED: " + (check.stderr.strip().splitlines() or ["?"])[-1]
        return name, "caught by: " + ", ".join(failed) if failed else "MISSED"


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--saves", nargs="+", default=[], help="required for mutants checked against the original")
    parser.add_argument("--milestone", type=int, choices=range(1, 8), help="only the mistakes in one milestone's rules")
    parser.add_argument("--only", default="", help="run mutants whose description contains this")
    parser.add_argument("--part", default="1/1", help="run a share of them, such as 2/3")
    a = parser.parse_args()
    part, parts = map(int, a.part.split("/"))
    milestones = [M1, M2, M3 + DIALOGS, BATTLES, COMPUTER, WINDOWS, list(UNIT_TESTS)]
    mutants = milestones[a.milestone - 1] if a.milestone else [m for group in milestones for m in group]
    chosen = [m for m in mutants if a.only in m[0]][part - 1::parts]
    if not a.saves and any(m not in UNIT_TESTS for m in chosen):
        parser.error("--saves is required for mutants checked against the original")
    with ThreadPoolExecutor(4) as pool:
        results = list(pool.map(lambda m: run(m, a.saves), chosen))
    for name, outcome in results:
        print(f"{name}: {outcome}")
    caught = sum(outcome.startswith("caught") for _, outcome in results)
    print(f"{caught}/{len(results)} caught")
    return caught != len(results)


if __name__ == "__main__":
    sys.exit(main())
