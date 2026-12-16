using System.ComponentModel;
using MgmAiResort.Core.Domain;
using Microsoft.Extensions.AI;
using static MgmAiResort.Core.Tools.ToolHelpers;

namespace MgmAiResort.Core.Tools;

/// <summary>Casino player tracking and Lion Rewards: tier, theoretical win, comp budgets and comp issuing.</summary>
public sealed class CasinoTools(ResortState state, GuestContext guest)
{
    public IList<AITool> AsTools() =>
    [
        AIFunctionFactory.Create(GetPlayerProfile, "get_player_profile"),
        AIFunctionFactory.Create(EvaluateComp, "evaluate_comp"),
        AIFunctionFactory.Create(IssueComp, "issue_comp"),
        AIFunctionFactory.Create(GetCasinoInfo, "get_casino_info"),
    ];

    [Description("Gets the signed-in guest's Lion Rewards and casino profile: tier, tier credits, average daily theoretical (ADT), " +
                 "trip theoretical to date, comp dollar balance, favorite games, assigned casino host and recent play.")]
    public object GetPlayerProfile()
    {
        if (guest.Current is not { } g) return NotSignedIn;
        if (state.FindPlayerByGuest(g.GuestId) is not { } p) return "No casino play on record for this guest.";
        return new
        {
            Guest = g.FullName,
            p.LoyaltyId,
            p.Tier,
            p.TierCredits,
            AverageDailyTheo = Money(p.AverageDailyTheo),
            TripTheoToDate = Money(p.TripTheoToDate),
            CompDollarBalance = Money(p.CompDollarBalance),
            CompsAlreadyIssuedThisTrip = Money(state.CompsIssuedThisTrip(g.GuestId)),
            p.FavoriteGames,
            CasinoHost = p.CasinoHost ?? "None assigned",
            FavoriteRestaurant = g.FavoriteRestaurantId is { } fav ? state.FindRestaurant(fav)?.Name : null,
            RecentPlay = p.RecentSessions.Select(s => new { Date = Fmt(s.Date), s.Game, s.Hours, AverageBet = Money(s.AverageBet), Theo = Money(s.TheoreticalWin) }),
        };
    }

    [Description("Evaluates whether a comp (complimentary charge) can be granted to the signed-in guest based on casino play and the Lion Rewards comp policy. " +
                 "Use for dining, spa, show tickets or cabanas. Does not issue anything.")]
    public object EvaluateComp(
        [Description("Category: Dining, Spa, Entertainment or Cabana")] string category,
        [Description("Venue name, e.g. a restaurant name or event title")] string venue,
        [Description("Party size or number of tickets")] int partySize = 2,
        [Description("Estimated total in USD. For restaurants it can be omitted and is estimated from the average check.")] decimal? estimatedTotal = null)
    {
        if (guest.Current is not { } g) return NotSignedIn;
        if (state.FindPlayerByGuest(g.GuestId) is not { } p) return new { Decision = "Declined", Reason = "No rated casino play on record." };

        var restaurant = category.Equals("Dining", StringComparison.OrdinalIgnoreCase) ? state.FindRestaurant(venue) : null;
        var estimate = estimatedTotal ?? (restaurant is not null ? restaurant.AverageCheckPerPerson * partySize * 1.2m : 0m);
        var issued = state.CompsIssuedThisTrip(g.GuestId);

        switch (p.Tier)
        {
            case "Black Lion" or "Diamond":
            {
                var rate = p.Tier == "Black Lion" ? 0.30m : 0.20m;
                var budget = Math.Round(p.TripTheoToDate * rate - issued, 0);
                var isFavorite = restaurant is not null && restaurant.Id == g.FavoriteRestaurantId;
                if (p.TripTheoToDate >= 2_500m && budget >= estimate)
                {
                    return new
                    {
                        Decision = "Approved",
                        ApprovedAmount = Money(estimate),
                        Coverage = "Full food and beverage, tax and gratuity",
                        FundedBy = $"Host discretionary comp ({rate:P0} of {Money(p.TripTheoToDate)} trip theoretical)",
                        RemainingCompBudgetAfter = Money(budget - estimate),
                        ApprovedBy = p.CasinoHost,
                        Extras = isFavorite ? "Host adds a welcome bottle of wine and the chef's off-menu tasting for a favorite-restaurant visit." : null,
                        Reason = $"{p.Tier} player with {Money(p.TripTheoToDate)} theoretical win this trip.",
                    };
                }

                return budget > 0
                    ? new { Decision = "Partial", ApprovedAmount = Money(budget), Coverage = "Partial", FundedBy = "Host discretionary comp", RemainingCompBudgetAfter = Money(0), ApprovedBy = p.CasinoHost, Extras = (string?)null, Reason = "Estimate exceeds the remaining comp budget for this trip." }
                    : new { Decision = "Declined", ApprovedAmount = Money(0), Coverage = "None", FundedBy = "n/a", RemainingCompBudgetAfter = Money(0), ApprovedBy = p.CasinoHost, Extras = (string?)null, Reason = "Comp budget for this trip is used up." };
            }

            case "Platinum":
            {
                var amount = Math.Min(Math.Min(p.CompDollarBalance, 750m), estimate);
                return new { Decision = amount >= estimate ? "Approved" : "Partial", ApprovedAmount = Money(amount), FundedBy = "Comp dollars balance", Reason = "Platinum members may redeem comp dollars up to $750 per visit." };
            }

            case "Gold":
            {
                var amount = Math.Min(p.CompDollarBalance, estimate);
                return new { Decision = amount > 0 ? "Partial" : "Declined", ApprovedAmount = Money(amount), FundedBy = "Comp dollars balance (guest's own earned comp dollars)", Reason = $"Gold members can apply their {Money(p.CompDollarBalance)} comp dollar balance." };
            }

            default:
                return new { Decision = "Declined", ApprovedAmount = Money(0), FundedBy = "n/a", Reason = "Member tier has no comp privileges yet. Rated play earns comp dollars from the first hand." };
        }
    }

    [Description("Issues an approved comp voucher and attaches it to a booking. Only call after evaluate_comp approved it.")]
    public object IssueComp(
        [Description("Category: Dining, Spa, Entertainment or Cabana")] string category,
        [Description("Venue name")] string venue,
        [Description("Amount in USD to comp")] decimal amount,
        [Description("Booking reference to attach the comp to, e.g. reservation id DR-4001, spa appointment id or ticket order id")] string? bookingReference = null)
    {
        if (guest.Current is not { } g) return NotSignedIn;
        var player = state.FindPlayerByGuest(g.GuestId);
        var voucher = state.AddComp(g.GuestId, category, venue, bookingReference, amount,
            player?.Tier is "Black Lion" or "Diamond" ? "Host discretionary comp" : "Comp dollars",
            player?.CasinoHost ?? "Lion Rewards desk");
        return new { voucher.VoucherId, voucher.Category, voucher.Venue, Amount = Money(voucher.Amount), AttachedTo = bookingReference ?? "Not attached", voucher.ApprovedBy, Status = "Active" };
    }

    [Description("General casino information: table limits, poker room, high-limit salon, sportsbook and current promotions.")]
    public object GetCasinoInfo() => new
    {
        Floor = "150,000 sq ft casino, open 24 hours.",
        TableLimits = "Blackjack from $25, Baccarat from $100, Craps from $15, Roulette from $25. High-limit salon tables from $500.",
        HighLimitSalon = "Private salon next to Emerald Garden, open to Platinum and above or by host invitation.",
        PokerRoom = "24 tables, daily tournaments at 11 AM and 7 PM ($150 buy-in).",
        Sportsbook = "Race and Sportsbook beside The Lion's Den, fight night props available.",
        Promotions = new[]
        {
            "Fight Weekend Hot Seat: every hour a rated slot player wins ringside tickets.",
            "Double tier credits on table games Sunday to Thursday.",
            "Black Lion and Diamond members: complimentary airport limousine with a host request.",
        },
    };
}
