using System.ComponentModel;
using MgmAiResort.Core.Domain;
using Microsoft.Extensions.AI;
using static MgmAiResort.Core.Tools.ToolHelpers;

namespace MgmAiResort.Core.Tools;

/// <summary>Property management system: rooms, Wi-Fi, amenities, housekeeping, checkout, pool cabanas.</summary>
public sealed class HotelTools(ResortState state, GuestContext guest)
{
    public IList<AITool> AsTools() =>
    [
        AIFunctionFactory.Create(GetMyRoom, "get_my_room"),
        AIFunctionFactory.Create(GetWifiCredentials, "get_wifi_credentials"),
        AIFunctionFactory.Create(GetAmenitiesAndPolicies, "get_amenities_and_policies"),
        AIFunctionFactory.Create(RequestHousekeeping, "request_housekeeping"),
        AIFunctionFactory.Create(RequestLateCheckout, "request_late_checkout"),
        AIFunctionFactory.Create(CheckCabanaAvailability, "check_pool_cabana_availability"),
        AIFunctionFactory.Create(BookCabana, "book_pool_cabana"),
    ];

    [Description("Gets the signed-in guest's room, tower, room type and stay dates.")]
    public object GetMyRoom()
    {
        if (guest.Current is not { } g) return NotSignedIn;
        return new
        {
            g.FullName,
            g.RoomNumber,
            g.Tower,
            g.RoomType,
            CheckIn = Fmt(g.CheckIn),
            CheckOut = Fmt(g.CheckOut),
            CheckoutTime = Fmt(state.GetLateCheckout(g.GuestId) ?? new TimeOnly(11, 0)),
            Elevators = g.Tower == "Grand Tower" ? "Grand Tower elevator bank C (floors 20-30)" : "West Tower elevator bank A",
        };
    }

    [Description("Gets the in-room Wi-Fi network name and password for the signed-in guest's room, plus premium Wi-Fi details.")]
    public object GetWifiCredentials()
    {
        if (guest.Current is not { } g)
        {
            return new
            {
                Note = NotSignedIn,
                PublicNetwork = "MGM-AI-Lobby (open network, available in the lobby, casino and restaurants)",
            };
        }

        var premiumIncluded = g.Tier is "Platinum" or "Diamond" or "Black Lion";
        return new
        {
            Network = "MGM-AI-Resort",
            Password = $"{g.Tower.Split(' ')[0]}Lion{g.RoomNumber}",
            Speed = "Standard, up to 100 Mbps, included in the resort fee",
            PremiumNetwork = "MGM-AI-Resort-Premium",
            PremiumSpeed = "Up to 1 Gbps, ideal for streaming and video calls",
            PremiumPrice = premiumIncluded ? $"Included for {g.Tier} members" : "$15 per day, charged to the room",
            Devices = "Up to 6 devices per room",
        };
    }

    [Description("Gets hotel amenities and policies: pools, fitness center, check-in and checkout times, late checkout rules, resort fee and parking.")]
    public object GetAmenitiesAndPolicies() => new
    {
        CheckIn = "3:00 PM",
        Checkout = "11:00 AM",
        LateCheckout = "Free until 1:00 PM for Gold, until 2:00 PM for Platinum, Diamond and Black Lion. Others $50 until 1:00 PM, subject to availability.",
        GrandPool = "Grand Pool Complex, 9:00 AM to 6:00 PM daily, lazy river and four pools. Cabanas available.",
        DayClub = "Oasis Day Club (21+), 11:00 AM to 7:00 PM Friday to Sunday.",
        Fitness = "Fitness center open 24 hours for registered guests, Grand Tower level 3.",
        ResortFee = "$49 per night plus tax; includes standard Wi-Fi, fitness center and pool access.",
        Parking = "Self parking $18 per day, valet $35 per day. Free for Gold and above.",
        PetPolicy = "Dogs up to 50 lb allowed in Stay Well rooms, $75 per night.",
    };

    [Description("Sends housekeeping to the guest's room with an item or service, e.g. extra towels, pillows, turndown, crib, toiletries.")]
    public object RequestHousekeeping(
        [Description("What is needed, e.g. 'extra towels' or 'turndown service'")] string item,
        [Description("Optional notes for the attendant")] string? notes = null)
    {
        if (guest.Current is not { } g) return NotSignedIn;
        var request = state.AddHousekeeping(g, item, notes);
        return new { request.RequestId, Room = request.RoomNumber, request.Item, request.Eta, Status = "Dispatched" };
    }

    [Description("Requests a late checkout for the signed-in guest. Applies tier rules automatically.")]
    public object RequestLateCheckout([Description("Requested checkout time, e.g. '1 PM' or '14:00'")] string requestedTime)
    {
        if (guest.Current is not { } g) return NotSignedIn;
        var requested = ParseTime(requestedTime) ?? new TimeOnly(13, 0);
        var maxFree = g.Tier switch
        {
            "Gold" => new TimeOnly(13, 0),
            "Platinum" or "Diamond" or "Black Lion" => new TimeOnly(14, 0),
            _ => (TimeOnly?)null,
        };

        if (maxFree is { } free && requested <= free)
        {
            state.SetLateCheckout(g.GuestId, requested);
            return new { Approved = true, CheckoutTime = Fmt(requested), Fee = "Complimentary", Reason = $"{g.Tier} benefit" };
        }

        if (requested <= new TimeOnly(13, 0))
        {
            state.SetLateCheckout(g.GuestId, requested);
            return new { Approved = true, CheckoutTime = Fmt(requested), Fee = "$50 added to the room folio", Reason = "Space available" };
        }

        return new { Approved = false, CheckoutTime = Fmt(maxFree ?? new TimeOnly(11, 0)), Fee = "n/a", Reason = $"Latest available for {g.Tier} tier is {Fmt(maxFree ?? new TimeOnly(13, 0))}. A day-use rate of $150 applies until 6 PM." };
    }

    [Description("Checks how many private pool cabanas are still available on a date and the price.")]
    public object CheckCabanaAvailability([Description("Date: 'today', 'tomorrow', a weekday or yyyy-MM-dd")] string date)
    {
        var d = ParseDate(date, state.Clock);
        var weekend = d.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday;
        return new { Date = Fmt(d), Available = state.CabanasLeft(d), Price = weekend ? 750m : 500m, Includes = "Shade, TV, fridge stocked with water and soda, dedicated server, up to 6 guests" };
    }

    [Description("Books a private pool cabana for the signed-in guest.")]
    public object BookCabana([Description("Date: 'today', 'tomorrow', a weekday or yyyy-MM-dd")] string date)
    {
        if (guest.Current is not { } g) return NotSignedIn;
        var d = ParseDate(date, state.Clock);
        if (state.CabanasLeft(d) <= 0) return new { Booked = false, Reason = $"No cabanas left on {Fmt(d)}." };
        var price = d.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday ? 750m : 500m;
        var booking = state.AddCabana(g.GuestId, d, price);
        return new { Booked = true, booking.BookingId, booking.CabanaName, Date = Fmt(d), Price = Money(price), ChargedTo = $"Room {g.RoomNumber}" };
    }
}
