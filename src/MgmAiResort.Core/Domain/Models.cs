namespace MgmAiResort.Core.Domain;

// ---------------------------------------------------------------------------------------------
// Guests & hotel
// ---------------------------------------------------------------------------------------------

public sealed record Guest(
    string GuestId,
    string FirstName,
    string LastName,
    string RoomNumber,
    string Tower,
    string RoomType,
    DateOnly CheckIn,
    DateOnly CheckOut,
    string LoyaltyId,
    string Tier,
    string? FavoriteRestaurantId,
    IReadOnlyList<string> Preferences)
{
    public string FullName => $"{FirstName} {LastName}";
}

public sealed record HousekeepingRequest(string RequestId, string GuestId, string RoomNumber, string Item, string? Notes, DateTime RequestedAt, string Eta);

public sealed record CabanaBooking(string BookingId, string GuestId, string CabanaName, DateOnly Date, decimal Price, string? CompVoucherId);

// ---------------------------------------------------------------------------------------------
// Dining
// ---------------------------------------------------------------------------------------------

public sealed record Restaurant(
    string Id,
    string Name,
    string Cuisine,
    string Location,
    string PriceRange,
    string DressCode,
    TimeOnly Opens,
    TimeOnly Closes,
    decimal AverageCheckPerPerson,
    int TablesPerSeating,
    string Tagline)
{
    /// <summary>Last bookable seating is 75 minutes before closing.</summary>
    public TimeOnly LastSeating => Closes.AddMinutes(-75);

    public string MenuFileName => $"{Id}.pdf";
}

public sealed record DiningReservation(
    string ReservationId,
    string GuestId,
    string RestaurantId,
    DateOnly Date,
    TimeOnly Time,
    int PartySize,
    string Status,
    string? SpecialRequests,
    string? CompVoucherId)
{
    /// <summary>Typical table time used for conflict checks with spa or show bookings.</summary>
    public TimeSpan EstimatedDuration => TimeSpan.FromMinutes(PartySize > 4 ? 120 : 105);
}

// ---------------------------------------------------------------------------------------------
// Spa
// ---------------------------------------------------------------------------------------------

public sealed record SpaTreatment(string Id, string Name, int DurationMinutes, decimal Price, int TherapistsRequired, string Description);

public sealed record SpaTherapist(string Id, string Name, string Specialty);

public sealed record SpaBlock(string TherapistId, DateOnly Date, TimeOnly Start, TimeOnly End);

public sealed record SpaAppointment(
    string AppointmentId,
    string GuestId,
    string TreatmentId,
    IReadOnlyList<string> TherapistIds,
    DateOnly Date,
    TimeOnly Start,
    TimeOnly End,
    decimal Price,
    string? CompVoucherId);

// ---------------------------------------------------------------------------------------------
// Casino & rewards
// ---------------------------------------------------------------------------------------------

public sealed record GamingSession(DateOnly Date, string Game, double Hours, decimal AverageBet, decimal TheoreticalWin);

public sealed record PlayerProfile(
    string LoyaltyId,
    string GuestId,
    string Tier,
    int TierCredits,
    decimal AverageDailyTheo,
    decimal TripTheoToDate,
    decimal CompDollarBalance,
    IReadOnlyList<string> FavoriteGames,
    string? CasinoHost,
    IReadOnlyList<GamingSession> RecentSessions);

public sealed record CompVoucher(
    string VoucherId,
    string GuestId,
    string Category,
    string Venue,
    string? Reference,
    decimal Amount,
    string FundedBy,
    string ApprovedBy,
    DateTime IssuedAt);

// ---------------------------------------------------------------------------------------------
// Entertainment
// ---------------------------------------------------------------------------------------------

public sealed record SeatSection(string Name, decimal Price, int Remaining);

public sealed record ResortEvent(
    string EventId,
    string Title,
    string Category,
    string Venue,
    DateOnly Date,
    TimeOnly Start,
    TimeOnly End,
    string Description,
    List<SeatSection> Sections);

public sealed record TicketOrder(
    string OrderId,
    string GuestId,
    string EventId,
    string Section,
    int Quantity,
    decimal Total,
    string? CompVoucherId);

// ---------------------------------------------------------------------------------------------
// Guest services
// ---------------------------------------------------------------------------------------------

public sealed record TransportBooking(string BookingId, string GuestId, string Kind, DateTime PickupTime, int Passengers, string Vehicle, decimal Price);

public sealed record Shop(string Name, string Category, string Location, TimeOnly Opens, TimeOnly Closes);

public sealed record LostItem(string ItemId, string Description, string FoundAt, DateOnly FoundOn);
