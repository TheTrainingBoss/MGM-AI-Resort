using System.ComponentModel;
using MgmAiResort.Core.Domain;
using Microsoft.Extensions.AI;
using static MgmAiResort.Core.Tools.ToolHelpers;

namespace MgmAiResort.Core.Tools;

/// <summary>Valet, transportation, shopping and lost and found.</summary>
public sealed class GuestServicesTools(ResortState state, GuestContext guest)
{
    public IList<AITool> AsTools() =>
    [
        AIFunctionFactory.Create(RequestValetCar, "request_valet_car"),
        AIFunctionFactory.Create(BookAirportTransfer, "book_airport_transfer"),
        AIFunctionFactory.Create(ListShops, "list_shops"),
        AIFunctionFactory.Create(SearchLostAndFound, "search_lost_and_found"),
    ];

    [Description("Asks valet to bring the guest's car up. Needs the valet ticket number.")]
    public object RequestValetCar([Description("Valet ticket number")] string ticketNumber)
    {
        var busy = state.Clock.TimeOfDay is { Hour: >= 17 and <= 20 };
        return new
        {
            ticketNumber,
            Status = "Requested",
            PickupLocation = "Grand Tower main entrance, valet lane 2",
            Eta = busy ? "15 to 20 minutes (evening peak)" : "8 to 10 minutes",
            Fee = guest.Current?.Tier is "Gold" or "Platinum" or "Diamond" or "Black Lion" ? "Complimentary for your tier" : "$35 per day, charged to the room",
        };
    }

    [Description("Books a ride to Harry Reid International Airport (LAS) for the signed-in guest.")]
    public object BookAirportTransfer(
        [Description("Pickup date: 'today', 'tomorrow', a weekday or yyyy-MM-dd")] string date,
        [Description("Pickup time, e.g. '10:30 AM'")] string time,
        [Description("Number of passengers")] int passengers,
        [Description("Vehicle: Sedan, SUV or Limousine")] string vehicle = "Sedan")
    {
        if (guest.Current is not { } g) return NotSignedIn;
        if (ParseTime(time) is not { } t) return $"Could not understand the time '{time}'.";
        var d = ParseDate(date, state.Clock);
        var price = vehicle.ToLowerInvariant() switch { "limousine" or "limo" => 165m, "suv" => 95m, _ => 65m };
        var hostPerk = g.Tier is "Black Lion" or "Diamond" && vehicle.StartsWith("lim", StringComparison.OrdinalIgnoreCase);
        var booking = state.AddTransport(g.GuestId, "Airport transfer", d.ToDateTime(t), passengers, vehicle, hostPerk ? 0m : price);
        return new
        {
            booking.BookingId,
            Pickup = $"{Fmt(d)} at {Fmt(t)}, Grand Tower porte-cochere",
            booking.Vehicle,
            booking.Passengers,
            Price = hostPerk ? "Complimentary (Black Lion / Diamond limousine benefit)" : Money(price),
            Tip = "Allow 25 minutes to the airport, 40 minutes during fight weekend traffic.",
        };
    }

    [Description("Lists resort shops with category, location and hours.")]
    public object ListShops() => state.Shops.Select(s => new { s.Name, s.Category, s.Location, Hours = s.Opens == new TimeOnly(0, 0) && s.Closes.Hour == 23 ? "24 hours" : $"{Fmt(s.Opens)} to {Fmt(s.Closes)}" });

    [Description("Searches lost and found for an item description.")]
    public object SearchLostAndFound([Description("Description of the lost item, e.g. 'wallet' or 'iphone'")] string description)
    {
        var words = description.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(w => w.Length > 2).ToArray();
        var matches = state.LostAndFound.Where(i => words.Any(w => i.Description.Contains(w, StringComparison.OrdinalIgnoreCase))).ToList();
        return matches.Count == 0
            ? new { Found = false, Matches = Array.Empty<object>(), Next = "Filed a lost item report. Security will call the room if it turns up." }
            : new { Found = true, Matches = matches.Select(m => (object)new { m.ItemId, m.Description, m.FoundAt, FoundOn = Fmt(m.FoundOn) }).ToArray(), Next = "Bring photo ID to Security, casino level next to the West Tower elevators. Ownership is verified before release." };
    }
}
