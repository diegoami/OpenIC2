using OpenIC2.Engine;

namespace OpenIC2.App;

public sealed partial class MainView
{
    private void AdvanceFromPlayerTurn()
    {
        if (settings.ShowOpponentActivity && mapWindow.IsVisible)
        {
            StorePlaces();
            ClearTurnSelection();
            (int x, int y) = UnitMap.Origin;
            UnitMap.OpponentView = (Current, x, y);
            UnitMap.IsHitTestVisible = Area.IsHitTestVisible = false;
            ShowOpponentWindows();
        }
        else CloseWindows();

        game.EndTurn();
    }

    private void EndOpponentView()
    {
        if (UnitMap.OpponentView is null) return;
        UnitMap.OpponentView = null;
        UnitMap.Framed = [];
        UnitMap.IsHitTestVisible = Area.IsHitTestVisible = true;
    }

    private void ShowOpponentWindows()
    {
        areaWindow.IsVisible = mapWindow.IsVisible = infoWindow.IsVisible = true;
        UnitMap.Paint();
        Area.Paint();
        if (Watching && UnitMap.OpponentView is { } view) ShowNation(view.Nation);
        else ShowNews();
    }

    private void ContinueAfterBattle()
    {
        if (m.U8(Record + Nation.Human) == 0)
        {
            if (UnitMap.OpponentView is not null) ShowOpponentWindows();
            game.Play();
        }
        else
        {
            EndOpponentView();
            OpenWindows();
            if (Watching) ShowNation(Current);
            else ShowNews();
        }
    }

    public void ComputerMoved((int X, int Y) from, (int X, int Y) to)
    {
        if (!ShowingOpponentActivity || (!UnitMap.ContainsSquare(from) && !UnitMap.ContainsSquare(to))) return;
        UnitMap.Framed = UnitMap.ContainsSquare(to) ? [to] : [];
        UnitMap.Paint();
        Wait(ShortestStep);
        UnitMap.Framed = [];
    }

    public void ComputerAttackedTown(int city, int defender)
    {
        if (!ShowingOpponentActivity || UnitMap.OpponentView is not { } view) return;
        int record = City.At(city);
        (int X, int Y) town = (m.I16(record + City.X), m.I16(record + City.Y));
        bool inView = UnitMap.ContainsSquare(town);
        if (!inView && defender != view.Nation) return;

        if (!inView)
            UnitMap.OpponentView = (view.Nation,
                Math.Clamp(town.X - UnitMap.Columns / 2, 0, Math.Max(0, Addresses.MapWidth - UnitMap.Columns)),
                Math.Clamp(town.Y - UnitMap.Rows / 2, 0, Math.Max(0, Addresses.MapHeight - UnitMap.Rows)));
        UnitMap.Framed = [town];
        UnitMap.Paint();
        ShowNews();
        Wait(TimeSpan.FromMilliseconds(500));
        UnitMap.Framed = [];
        UnitMap.OpponentView = view;
        UnitMap.Paint();
    }

    private bool ShowingOpponentActivity => UnitMap.OpponentView is not null && mapWindow.IsVisible && battle is null && !Hidden;
}
