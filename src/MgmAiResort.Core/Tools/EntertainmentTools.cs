using System.ComponentModel;
using MgmAiResort.Core.Domain;
using Microsoft.Extensions.AI;
using static MgmAiResort.Core.Tools.ToolHelpers;

namespace MgmAiResort.Core.Tools;

/// <summary>Box office for the arena (boxing), theater shows, nightclub and comedy club.</summary>
public sealed class EntertainmentTools(ResortState state, GuestContext guest)
{
    public IList<AITool> AsTools() =>
    [
        AIFunctionFactory.Create(ListEvents, "list_events"),
        AIFunctionFactory.Create(GetSeatAvailability, "get_seat_availability"),
        AIFunctionFactory.Create(BuyTickets, "buy_tickets"),
        AIFunctionFactory.Create(GetMyTickets, "get_my_tickets"),
    ];

    [Description("Lists upcoming events at the Grand Lion Garden Arena (boxing), Lumiere Theater (AQUALUX), Onyx Nightclub and the Velvet Room comedy club.")]
    public object ListEvents(
        [Description("Optional first date: 'today', 'tomorrow', a weekday or yyyy-MM-dd")] string? fromDate = null,
        [Description("Number of days to include, default 3")] int days = 3,
        [Description("Optional category filter: Boxing, Show, Nightlife or Comedy")] string? category = null)
    {
        var from = ParseDate(fromDate, state.Clock);
        return state.GetEvents(from, from.AddDays(Math.Max(0, days - 1)))
            .Where(e => string.IsNullOrWhiteSpace(category) || e.Category.Equals(category, StringComparison.OrdinalIgnoreCase))
            .Select(e => new
            {
                e.EventId,
                e.Title,
                e.Category,
                e.Venue,
                Date = Fmt(e.Date),
                Time = $"{Fmt(e.Start)} to {Fmt(e.End)}",
                e.Description,
                PriceFrom = Money(e.Sections.Min(s => s.Price)),
                SoldOut = e.Sections.All(s => s.Remaining == 0),
            });
    }

    [Description("Gets the seating sections, prices and remaining seats for one event.")]
    public object GetSeatAvailability([Description("Event id, e.g. EV-BOXING")] string eventId)
    {
        if (state.FindEvent(eventId) is not { } e) return $"Event {eventId} not found. Call list_events.";
        return new
        {
            e.Title,
            e.Venue,
            Date = Fmt(e.Date),
            Time = $"{Fmt(e.Start)} to {Fmt(e.End)}",
            Sections = e.Sections.Select(s => new { s.Name, Price = Money(s.Price), s.Remaining }),
        };
    }

    [Description("Buys tickets for the signed-in guest and charges them to the room.")]
    public object BuyTickets(
        [Description("Event id")] string eventId,
        [Description("Section name exactly as listed by get_seat_availability")] string section,
        [Description("Number of tickets")] int quantity)
    {
        if (guest.Current is not { } g) return NotSignedIn;
        var order = state.BuyTickets(g.GuestId, eventId, section, quantity, out var error);
        if (order is null) return new { Purchased = false, Reason = error };
        var e = state.FindEvent(eventId)!;
        return new
        {
            Purchased = true,
            order.OrderId,
            e.Title,
            Date = Fmt(e.Date),
            Time = Fmt(e.Start),
            order.Section,
            order.Quantity,
            Total = Money(order.Total),
            ChargedTo = $"Room {g.RoomNumber}",
            Delivery = "Mobile tickets added to the resort app wallet.",
        };
    }

    [Description("Gets the signed-in guest's ticket orders.")]
    public object GetMyTickets()
    {
        if (guest.Current is not { } g) return NotSignedIn;
        var orders = state.GetTickets(g.GuestId);
        if (orders.Count == 0) return "The guest has no tickets.";
        return orders.Select(o =>
        {
            var e = state.FindEvent(o.EventId);
            return new
            {
                o.OrderId,
                Event = e?.Title,
                Date = e is null ? null : Fmt(e.Date),
                Time = e is null ? null : $"{Fmt(e.Start)} to {Fmt(e.End)}",
                o.Section,
                o.Quantity,
                Comped = o.CompVoucherId ?? "No",
            };
        });
    }
}
