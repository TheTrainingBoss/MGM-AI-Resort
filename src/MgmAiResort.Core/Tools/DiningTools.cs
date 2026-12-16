using System.ComponentModel;
using MgmAiResort.Core.Domain;
using MgmAiResort.Core.Knowledge;
using Microsoft.Extensions.AI;
using static MgmAiResort.Core.Tools.ToolHelpers;

namespace MgmAiResort.Core.Tools;

/// <summary>Restaurant reservation system plus vector search over every restaurant's menu PDF.</summary>
public sealed class DiningTools(ResortState state, GuestContext guest, MenuKnowledgeBase knowledge)
{
    public IList<AITool> AsTools() =>
    [
        AIFunctionFactory.Create(ListRestaurants, "list_restaurants"),
        AIFunctionFactory.Create(SearchRestaurantDocumentsAsync, "search_menus_and_hours"),
        AIFunctionFactory.Create(CheckAvailability, "check_table_availability"),
        AIFunctionFactory.Create(BookTable, "book_table"),
        AIFunctionFactory.Create(GetMyReservations, "get_my_dining_reservations"),
        AIFunctionFactory.Create(CancelReservation, "cancel_dining_reservation"),
    ];

    [Description("Lists every restaurant in the resort with id, cuisine, location, price range, dress code and seating hours. Also flags the signed-in guest's favorite.")]
    public object ListRestaurants() => state.Restaurants.Select(r => new
    {
        r.Id,
        r.Name,
        r.Cuisine,
        r.Location,
        r.PriceRange,
        r.DressCode,
        Seating = $"{Fmt(r.Opens)} to {Fmt(r.LastSeating)} (last seating)",
        r.Tagline,
        IsGuestFavorite = guest.Current?.FavoriteRestaurantId == r.Id,
    });

    [Description("Semantic search over the restaurants' PDF documents (menus, dishes, prices, happy hour, hours of operation, dietary options). " +
                 "Use it for any question about food, drinks, prices, happy hour or opening hours.")]
    public async Task<object> SearchRestaurantDocumentsAsync(
        [Description("Natural language search, e.g. 'vegetarian pasta', 'happy hour drink specials', 'Sunday brunch hours'")] string query,
        [Description("Optional restaurant id or name to restrict the search to one restaurant")] string? restaurant = null,
        CancellationToken cancellationToken = default)
    {
        var restaurantId = string.IsNullOrWhiteSpace(restaurant) ? null : state.FindRestaurant(restaurant)?.Id;
        var hits = await knowledge.SearchAsync(query, restaurantId, top: restaurantId is null ? 6 : 4, cancellationToken);
        if (hits.Count == 0) return "No matching content found in the restaurant documents.";
        return hits.Select(h => new { h.RestaurantName, Source = $"{h.FileName}, page {h.Page}", Score = Math.Round(h.Score, 3), h.Text });
    }

    [Description("Checks open tables at a restaurant for a party size on a date, between an earliest and latest time.")]
    public object CheckAvailability(
        [Description("Restaurant id or name")] string restaurant,
        [Description("Number of guests")] int partySize,
        [Description("Date: 'today', 'tonight', 'tomorrow', a weekday or yyyy-MM-dd")] string date = "today",
        [Description("Earliest time, e.g. '6 PM'")] string? earliest = null,
        [Description("Latest time, e.g. '9:30 PM'")] string? latest = null)
    {
        if (state.FindRestaurant(restaurant) is not { } r) return $"Unknown restaurant '{restaurant}'. Call list_restaurants for valid ids.";
        var d = ParseDate(date, state.Clock);
        var from = ParseTime(earliest) ?? r.Opens;
        var to = ParseTime(latest) ?? r.LastSeating;
        if (from < r.Opens) from = r.Opens;
        if (to > r.LastSeating) to = r.LastSeating;
        if (d == state.Clock.Today && from < state.Clock.TimeOfDay) from = state.Clock.TimeOfDay;

        var open = new List<string>();
        for (var t = Align(from); t <= to && t >= from; t = t.AddMinutes(30))
        {
            if (state.TablesLeft(r, d, t) > 0) open.Add(Fmt(t));
            if (t.AddMinutes(30) < t) break; // wrapped past midnight
        }

        return new
        {
            Restaurant = r.Name,
            RestaurantId = r.Id,
            Date = Fmt(d),
            PartySize = partySize,
            OpenTimes = open,
            Note = partySize > 8 ? "Parties over 8 are handled by the private dining team." : null,
        };
    }

    [Description("Books a table for the signed-in guest. Always check availability first.")]
    public object BookTable(
        [Description("Restaurant id or name")] string restaurant,
        [Description("Number of guests")] int partySize,
        [Description("Date: 'today', 'tonight', 'tomorrow', a weekday or yyyy-MM-dd")] string date,
        [Description("Time, e.g. '7:30 PM'")] string time,
        [Description("Optional special requests, e.g. allergies, celebrations, seating")] string? specialRequests = null)
    {
        if (guest.Current is not { } g) return NotSignedIn;
        if (state.FindRestaurant(restaurant) is not { } r) return $"Unknown restaurant '{restaurant}'.";
        var d = ParseDate(date, state.Clock);
        if (ParseTime(time) is not { } t) return $"Could not understand the time '{time}'.";
        if (state.TablesLeft(r, d, t) <= 0) return new { Booked = false, Reason = $"No tables left at {r.Name} at {Fmt(t)} on {Fmt(d)}." };

        var requests = specialRequests;
        var allergy = g.Preferences.FirstOrDefault(p => p.Contains("allergy", StringComparison.OrdinalIgnoreCase));
        if (allergy is not null) requests = string.IsNullOrWhiteSpace(requests) ? allergy : $"{requests}; {allergy}";

        var reservation = state.AddReservation(g.GuestId, r, d, t, partySize, requests);
        return new
        {
            Booked = true,
            reservation.ReservationId,
            Restaurant = r.Name,
            Date = Fmt(d),
            Time = Fmt(t),
            reservation.PartySize,
            SpecialRequests = requests,
            r.DressCode,
            BlocksGuestTime = $"{Fmt(t)} to {Fmt(t.Add(reservation.EstimatedDuration))}",
        };
    }

    [Description("Gets the signed-in guest's dining reservations, including the time window each dinner blocks on their schedule.")]
    public object GetMyReservations()
    {
        if (guest.Current is not { } g) return NotSignedIn;
        var list = state.GetReservations(g.GuestId);
        if (list.Count == 0) return "The guest has no dining reservations.";
        return list.Select(r => new
        {
            r.ReservationId,
            Restaurant = state.FindRestaurant(r.RestaurantId)?.Name ?? r.RestaurantId,
            Date = Fmt(r.Date),
            IsToday = r.Date == state.Clock.Today,
            Time = Fmt(r.Time),
            r.PartySize,
            BlocksGuestTime = $"{Fmt(r.Time)} to {Fmt(r.Time.Add(r.EstimatedDuration))}",
            r.SpecialRequests,
            Comped = r.CompVoucherId is not null ? $"Yes, voucher {r.CompVoucherId}" : "No",
        });
    }

    [Description("Cancels one of the signed-in guest's dining reservations.")]
    public object CancelReservation([Description("Reservation id, e.g. DR-3101")] string reservationId)
    {
        if (guest.Current is not { } g) return NotSignedIn;
        return state.CancelReservation(g.GuestId, reservationId)
            ? new { Cancelled = true, reservationId }
            : new { Cancelled = false, Reason = $"Reservation {reservationId} was not found for this guest." };
    }

    private static TimeOnly Align(TimeOnly t) => t.Minute switch
    {
        0 or 30 => new TimeOnly(t.Hour, t.Minute),
        < 30 => new TimeOnly(t.Hour, 30),
        _ => t.Hour == 23 ? new TimeOnly(23, 59) : new TimeOnly(t.Hour + 1, 0),
    };
}
