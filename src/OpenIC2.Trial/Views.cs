// The shapes in which the strategist of diegoami/imperial_conquest_2 reads its game, as far as it uses them. The names are that project's.
using System.Text.Json.Nodes;
using IC2.Host.Abstractions;
using IC2.Host.Observation;
using IC2.Host.Orders;

namespace IC2.Host.Orders
{
    public sealed record OrderOutcome(bool Accepted, string? Code, string? Message);
}

namespace IC2.Host.Observation
{
    public sealed record CalendarView(int TurnIndex);
    public sealed record SeatSummaryView(int Treasury, int Unity, int Cities);
    public sealed record DecisionView(string Kind, string Id, string Text);
    public sealed record CampaignStatusView(CalendarView Calendar, SeatSummaryView You, IReadOnlyList<DecisionView> Decisions);
    public sealed record MapView(int X, int Y, int Width, int Height, int WorldWidth, int WorldHeight, IReadOnlyList<string> Rows, IReadOnlyList<string> Legend);
    public sealed record NationRow(string Id, bool Eliminated, int Cities, int Treasury, int Unity, string? RelationToYou);
    public sealed record UnitView(string UnitTypeId, int Troops, int Quality, bool Mercenary);
    public sealed record ArmyRow(string Id, string Nation, int X, int Y, int Moves, int Morale, int Troops, int Units, int SupplyTons, int Money, bool Aboard, int FieldStrength, int? SiegeStrength);
    public sealed record FleetRow(string Id, string Nation, int X, int Y, int Moves, int Ships, int ConditionPercent, int SupplyTons, int Money, bool UnderConstruction, string? CarriedArmyId);
    public sealed record CityQuery(bool Compact = false, int? ChangedSinceSeq = null);
    public sealed record CityTable(int Seq, IReadOnlyList<string>? Rows);
    public sealed record TrainingView(int SlotIndex, string UnitTypeId, int Troops, int StateCode, string CityId, int ReadyAtStateCode, bool Ready);
    public sealed record MercenaryView(int SlotIndex, int X, int Y, string UnitTypeId, int Troops, int Quality);
    public sealed record NationView(NationRow Nation, int TaxRatePercent, string? CapitalCityId, int TaxIncome, int TaxBaseQuarterShare, int TradeIncome, int CityAndWealthUpkeep,
        int ShipUpkeep, int RecruitmentSlotUpkeep, int RegularsUpkeep, int MercenariesPay, int DebtLimit, IReadOnlyList<TrainingView> Training, IReadOnlyList<MercenaryView> Mercenaries);
    public sealed record ForceView(IReadOnlyList<UnitView> Units);
    public sealed record MoveOption(int X, int Y, int Cost);
    public sealed record MovesView(IReadOnlyList<MoveOption> Tiles);
    public sealed record PlanResult<T>(T? Value);
}

namespace IC2.Host.Abstractions
{
    public interface ICampaignSeatApi
    {
        CampaignStatusView Status(string token);
        MapView Map(string token, int x, int y, int width, int height);
        IReadOnlyList<NationRow> Nations(string token);
        NationView? Nation(string token, string nationId);
        IReadOnlyList<ArmyRow> Armies(string token, string? nationId);
        IReadOnlyList<FleetRow> Fleets(string token, string? nationId);
        CityTable CityTable(string token, CityQuery query);
        ForceView? Force(string token, string unitId);
        PlanResult<MovesView> Moves(string token, string unitId);
    }
}

namespace IC2.Experiments
{
    public sealed record PlayerInfo(string Name, string Version, string Settings);

    public sealed class Seat(ICampaignSeatApi api, string token, string nationId, Func<string, JsonObject?, OrderOutcome> order)
    {
        public string NationId { get; } = nationId;
        public string Token { get; } = token;
        public ICampaignSeatApi Reads { get; } = api;
        public OrderOutcome Order(string verb, JsonObject? arguments = null) => order(verb, arguments);
    }

    public interface IPlayer
    {
        PlayerInfo Info { get; }
        void Turn(Seat seat);
    }
}
