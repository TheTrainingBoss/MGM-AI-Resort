namespace MgmAiResort.Core.Domain;

/// <summary>
/// In-memory "systems of record" for every business inside the resort: property management,
/// restaurant reservations, spa booking, casino player tracking, box office and guest services.
/// In a real deployment each of these would be a separate line-of-business API owned by a different team.
/// All dates are seeded relative to today so the demo always has a "tonight" and a "tomorrow".
/// </summary>
public sealed class ResortState
{
    private readonly Lock _gate = new();
    private int _sequence = 4000;

    public ResortClock Clock { get; }

    public ResortState(ResortClock clock)
    {
        Clock = clock;
        var today = clock.Today;

        Guests = SeedGuests(today);
        Restaurants = SeedRestaurants();
        Treatments = SeedTreatments();
        Therapists = SeedTherapists();
        SpaBlocks = SeedSpaBlocks(today);
        Players = SeedPlayers(today);
        Events = SeedEvents(today);
        Shops = SeedShops();
        LostAndFound = SeedLostAndFound(today);

        Reservations =
        [
            new("DR-3101", "G-1002", "trattoria-bellissimo", today, new TimeOnly(19, 30), 2, "Confirmed", "Anniversary dinner, window table if possible", null),
            new("DR-3102", "G-1001", "sakura-omakase", today.AddDays(1), new TimeOnly(18, 0), 4, "Confirmed", "Omakase counter", null),
            new("DR-3103", "G-1003", "grand-buffet", today.AddDays(1), new TimeOnly(9, 0), 3, "Confirmed", null, null),
        ];

        TicketOrders =
        [
            new("TK-7001", "G-1001", "EV-BOXING", "Ringside Floor A", 2, 5000m, null),
        ];
    }

    // ---- Reference data -------------------------------------------------------------------
    public IReadOnlyList<Guest> Guests { get; }
    public IReadOnlyList<Restaurant> Restaurants { get; }
    public IReadOnlyList<SpaTreatment> Treatments { get; }
    public IReadOnlyList<SpaTherapist> Therapists { get; }
    public IReadOnlyList<PlayerProfile> Players { get; }
    public IReadOnlyList<Shop> Shops { get; }
    public IReadOnlyList<LostItem> LostAndFound { get; }

    // ---- Mutable state ----------------------------------------------------------------------
    private List<DiningReservation> Reservations { get; }
    private List<SpaBlock> SpaBlocks { get; }
    private List<SpaAppointment> SpaAppointments { get; } = [];
    private List<ResortEvent> Events { get; }
    private List<TicketOrder> TicketOrders { get; }
    private List<CompVoucher> Comps { get; } = [];
    private List<HousekeepingRequest> Housekeeping { get; } = [];
    private List<CabanaBooking> Cabanas { get; } = [];
    private List<TransportBooking> Transports { get; } = [];
    private readonly Dictionary<string, TimeOnly> _lateCheckouts = [];

    public string NextId(string prefix)
    {
        lock (_gate) { return $"{prefix}-{++_sequence}"; }
    }

    public Guest? FindGuest(string guestId) => Guests.FirstOrDefault(g => g.GuestId == guestId);

    public Restaurant? FindRestaurant(string idOrName) =>
        Restaurants.FirstOrDefault(r =>
            r.Id.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
            r.Name.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
            r.Name.Contains(idOrName, StringComparison.OrdinalIgnoreCase));

    public PlayerProfile? FindPlayerByGuest(string guestId) => Players.FirstOrDefault(p => p.GuestId == guestId);

    // ---- Dining -------------------------------------------------------------------------------

    public IReadOnlyList<DiningReservation> GetReservations(string guestId)
    {
        lock (_gate) { return Reservations.Where(r => r.GuestId == guestId && r.Status != "Cancelled").OrderBy(r => r.Date).ThenBy(r => r.Time).ToList(); }
    }

    public DiningReservation? GetReservation(string reservationId)
    {
        lock (_gate) { return Reservations.FirstOrDefault(r => r.ReservationId == reservationId); }
    }

    /// <summary>Simulated table inventory: tables per seating minus a deterministic "already booked" load.</summary>
    public int TablesLeft(Restaurant restaurant, DateOnly date, TimeOnly time)
    {
        var load = (int)(StableHash($"{restaurant.Id}|{date:yyyyMMdd}|{time:HHmm}") % (uint)(restaurant.TablesPerSeating + 3));
        var primeTime = time >= new TimeOnly(19, 0) && time <= new TimeOnly(20, 30);
        if (primeTime && restaurant.PriceRange.Length >= 4) load += 2;

        lock (_gate)
        {
            var ours = Reservations.Count(r => r.RestaurantId == restaurant.Id && r.Date == date && r.Time == time && r.Status != "Cancelled");
            return Math.Max(0, restaurant.TablesPerSeating - load - ours);
        }
    }

    public DiningReservation AddReservation(string guestId, Restaurant restaurant, DateOnly date, TimeOnly time, int partySize, string? requests)
    {
        var reservation = new DiningReservation(NextId("DR"), guestId, restaurant.Id, date, time, partySize, "Confirmed", requests, null);
        lock (_gate) { Reservations.Add(reservation); }
        return reservation;
    }

    public bool CancelReservation(string guestId, string reservationId)
    {
        lock (_gate)
        {
            var index = Reservations.FindIndex(r => r.ReservationId == reservationId && r.GuestId == guestId);
            if (index < 0) return false;
            Reservations[index] = Reservations[index] with { Status = "Cancelled" };
            return true;
        }
    }

    // ---- Spa ----------------------------------------------------------------------------------

    public IReadOnlyList<SpaAppointment> GetSpaAppointments(string guestId)
    {
        lock (_gate) { return SpaAppointments.Where(a => a.GuestId == guestId).OrderBy(a => a.Date).ThenBy(a => a.Start).ToList(); }
    }

    /// <summary>Therapists free for the whole window (including a 15 minute room turnover).</summary>
    public IReadOnlyList<SpaTherapist> FreeTherapists(DateOnly date, TimeOnly start, TimeOnly end)
    {
        var endWithTurnover = end.AddMinutes(15);
        lock (_gate)
        {
            return Therapists.Where(t =>
                !SpaBlocks.Any(b => b.TherapistId == t.Id && b.Date == date && b.Start < endWithTurnover && start < b.End) &&
                !SpaAppointments.Any(a => a.TherapistIds.Contains(t.Id) && a.Date == date && a.Start < endWithTurnover && start < a.End.AddMinutes(15)))
                .ToList();
        }
    }

    public SpaAppointment AddSpaAppointment(string guestId, SpaTreatment treatment, IReadOnlyList<SpaTherapist> therapists, DateOnly date, TimeOnly start)
    {
        var appointment = new SpaAppointment(NextId("SPA"), guestId, treatment.Id, therapists.Select(t => t.Id).ToList(), date, start,
            start.AddMinutes(treatment.DurationMinutes), treatment.Price, null);
        lock (_gate) { SpaAppointments.Add(appointment); }
        return appointment;
    }

    // ---- Comps --------------------------------------------------------------------------------

    public CompVoucher AddComp(string guestId, string category, string venue, string? reference, decimal amount, string fundedBy, string approvedBy)
    {
        var voucher = new CompVoucher(NextId("COMP"), guestId, category, venue, reference, amount, fundedBy, approvedBy, Clock.Now);
        lock (_gate)
        {
            Comps.Add(voucher);
            if (reference is not null)
            {
                var r = Reservations.FindIndex(x => x.ReservationId == reference);
                if (r >= 0) Reservations[r] = Reservations[r] with { CompVoucherId = voucher.VoucherId };
                var s = SpaAppointments.FindIndex(x => x.AppointmentId == reference);
                if (s >= 0) SpaAppointments[s] = SpaAppointments[s] with { CompVoucherId = voucher.VoucherId };
                var t = TicketOrders.FindIndex(x => x.OrderId == reference);
                if (t >= 0) TicketOrders[t] = TicketOrders[t] with { CompVoucherId = voucher.VoucherId };
            }
        }
        return voucher;
    }

    public IReadOnlyList<CompVoucher> GetComps(string guestId)
    {
        lock (_gate) { return Comps.Where(c => c.GuestId == guestId).ToList(); }
    }

    public decimal CompsIssuedThisTrip(string guestId)
    {
        lock (_gate) { return Comps.Where(c => c.GuestId == guestId).Sum(c => c.Amount); }
    }

    // ---- Entertainment -----------------------------------------------------------------------

    public IReadOnlyList<ResortEvent> GetEvents(DateOnly from, DateOnly to)
    {
        lock (_gate)
        {
            return Events.Where(e => e.Date >= from && e.Date <= to)
                .Select(e => e with { Sections = e.Sections.ToList() })
                .OrderBy(e => e.Date).ThenBy(e => e.Start).ToList();
        }
    }

    public ResortEvent? FindEvent(string eventId)
    {
        lock (_gate) { return Events.FirstOrDefault(e => e.EventId.Equals(eventId, StringComparison.OrdinalIgnoreCase)) is { } e ? e with { Sections = e.Sections.ToList() } : null; }
    }

    public TicketOrder? BuyTickets(string guestId, string eventId, string sectionName, int quantity, out string? error)
    {
        lock (_gate)
        {
            error = null;
            var ev = Events.FirstOrDefault(e => e.EventId.Equals(eventId, StringComparison.OrdinalIgnoreCase));
            if (ev is null) { error = $"Event {eventId} not found."; return null; }
            var index = ev.Sections.FindIndex(s => s.Name.Equals(sectionName, StringComparison.OrdinalIgnoreCase));
            if (index < 0) { error = $"Section '{sectionName}' not found. Sections: {string.Join(", ", ev.Sections.Select(s => s.Name))}"; return null; }
            var section = ev.Sections[index];
            if (section.Remaining < quantity) { error = $"Only {section.Remaining} seats left in {section.Name}."; return null; }
            ev.Sections[index] = section with { Remaining = section.Remaining - quantity };
            var order = new TicketOrder($"TK-{++_sequence}", guestId, ev.EventId, section.Name, quantity, section.Price * quantity, null);
            TicketOrders.Add(order);
            return order;
        }
    }

    public IReadOnlyList<TicketOrder> GetTickets(string guestId)
    {
        lock (_gate) { return TicketOrders.Where(t => t.GuestId == guestId).ToList(); }
    }

    // ---- Hotel & guest services ---------------------------------------------------------------

    public HousekeepingRequest AddHousekeeping(Guest guest, string item, string? notes)
    {
        var request = new HousekeepingRequest(NextId("HK"), guest.GuestId, guest.RoomNumber, item, notes, Clock.Now, "20 to 30 minutes");
        lock (_gate) { Housekeeping.Add(request); }
        return request;
    }

    public void SetLateCheckout(string guestId, TimeOnly time)
    {
        lock (_gate) { _lateCheckouts[guestId] = time; }
    }

    public TimeOnly? GetLateCheckout(string guestId)
    {
        lock (_gate) { return _lateCheckouts.TryGetValue(guestId, out var t) ? t : null; }
    }

    public int CabanasLeft(DateOnly date)
    {
        lock (_gate) { return Math.Max(0, 6 - (int)(StableHash($"cabana|{date:yyyyMMdd}") % 4) - Cabanas.Count(c => c.Date == date)); }
    }

    public CabanaBooking AddCabana(string guestId, DateOnly date, decimal price)
    {
        var names = new[] { "Palm", "Lagoon", "Sunset", "Oasis", "Mirage", "Dune" };
        lock (_gate)
        {
            var name = names[Cabanas.Count(c => c.Date == date) % names.Length] + " Cabana";
            var booking = new CabanaBooking($"CB-{++_sequence}", guestId, name, date, price, null);
            Cabanas.Add(booking);
            return booking;
        }
    }

    public TransportBooking AddTransport(string guestId, string kind, DateTime pickup, int passengers, string vehicle, decimal price)
    {
        var booking = new TransportBooking(NextId("TR"), guestId, kind, pickup, passengers, vehicle, price);
        lock (_gate) { Transports.Add(booking); }
        return booking;
    }

    /// <summary>Everything a guest has booked across all businesses, used for conflict checks.</summary>
    public object GetItinerary(string guestId) => new
    {
        Dining = GetReservations(guestId),
        Spa = GetSpaAppointments(guestId),
        Tickets = GetTickets(guestId),
    };

    // ---- Seeding --------------------------------------------------------------------------------

    internal static uint StableHash(string value)
    {
        // FNV-1a: deterministic across processes (string.GetHashCode is randomized).
        uint hash = 2166136261;
        foreach (var c in value) { hash ^= c; hash *= 16777619; }
        return hash;
    }

    private static List<Guest> SeedGuests(DateOnly today) =>
    [
        new("G-1001", "Alex", "Rivera", "2417", "Grand Tower", "Grand Lion Suite (2 bedroom, Strip view)", today.AddDays(-1), today.AddDays(3),
            "LR-88410023", "Black Lion", "lions-prime-steakhouse",
            ["Prefers a corner booth", "Shellfish allergy", "Rye Old Fashioned", "High-limit baccarat player"]),
        new("G-1002", "Jordan", "Lee", "1102", "West Tower", "Resort King", today, today.AddDays(2),
            "LR-55120987", "Gold", "trattoria-bellissimo",
            ["Vegetarian", "Celebrating wedding anniversary"]),
        new("G-1003", "Priya", "Shah", "3021", "Grand Tower", "Tower Queen, two beds", today, today.AddDays(4),
            "LR-33018844", "Member", null,
            ["Travelling with two kids", "Early riser"]),
    ];

    public static List<Restaurant> SeedRestaurants() =>
    [
        new("lions-prime-steakhouse", "Lion's Prime Steakhouse", "Steakhouse", "Casino level, beside the Grand Lion Garden Arena", "$$$$", "Business casual",
            new TimeOnly(17, 0), new TimeOnly(22, 30), 165m, 8, "Dry-aged prime beef and a 1,200 label wine cellar."),
        new("sakura-omakase", "Sakura Omakase", "Japanese, sushi and omakase", "Grand Tower lobby, level 2", "$$$$", "Smart casual",
            new TimeOnly(17, 30), new TimeOnly(23, 0), 210m, 5, "A 14 seat counter with fish flown in daily from Toyosu."),
        new("trattoria-bellissimo", "Trattoria Bellissimo", "Italian", "Restaurant Row", "$$$", "Casual elegant",
            new TimeOnly(11, 30), new TimeOnly(23, 0), 85m, 10, "Handmade pasta and wood-fired pizza."),
        new("le-petit-lion", "Le Petit Lion", "French fine dining", "The Mansion, private level", "$$$$$", "Jacket required",
            new TimeOnly(17, 30), new TimeOnly(22, 0), 395m, 4, "A 9 course tasting menu, two Michelin stars."),
        new("emerald-garden", "Emerald Garden", "Cantonese and dim sum", "Casino level, next to the high-limit salon", "$$$", "Casual",
            new TimeOnly(11, 0), new TimeOnly(23, 30), 75m, 10, "Peking duck carved tableside and all-day dim sum."),
        new("grand-buffet", "The Grand Buffet", "International buffet", "Casino level, West wing", "$$", "Casual",
            new TimeOnly(7, 0), new TimeOnly(21, 30), 65m, 20, "Nine live-action stations, from carving to crepes."),
        new("cantina-del-sol", "Cantina del Sol", "Mexican and tequila bar", "Pool promenade", "$$", "Casual",
            new TimeOnly(11, 0), new TimeOnly(23, 0), 45m, 12, "Street tacos and 150 tequilas and mezcals."),
        new("lions-den-sports-bar", "The Lion's Den Sports Bar", "American sports bar", "Next to the Race and Sportsbook", "$$", "Casual",
            new TimeOnly(10, 0), new TimeOnly(23, 59), 40m, 14, "80 screens, craft beer and the best wings on the Strip."),
    ];

    private static List<SpaTreatment> SeedTreatments() =>
    [
        new("swedish-50", "Swedish Massage (50 min)", 50, 195m, 1, "Classic relaxation massage with long flowing strokes."),
        new("swedish-80", "Swedish Massage (80 min)", 80, 275m, 1, "Extended relaxation massage with scalp treatment."),
        new("deep-tissue-80", "Deep Tissue Massage (80 min)", 80, 295m, 1, "Targets chronic tension in deeper muscle layers."),
        new("hot-stone-80", "Desert Hot Stone Massage (80 min)", 80, 310m, 1, "Heated basalt stones and warm desert sage oil."),
        new("couples-80", "Couples Massage Suite (80 min)", 80, 560m, 2, "Side by side massage in a private suite with champagne."),
        new("lion-glow-facial-60", "Lion's Glow Signature Facial (60 min)", 60, 225m, 1, "Hydrating facial with gold-infused serum."),
        new("fight-night-recovery-50", "Fight Night Recovery (50 min)", 50, 210m, 1, "Sports massage with CBD balm and cupping."),
    ];

    private static List<SpaTherapist> SeedTherapists() =>
    [
        new("T1", "Elena", "Swedish and hot stone"),
        new("T2", "Marcus", "Deep tissue and sports"),
        new("T3", "Sofia", "Facials and Swedish"),
        new("T4", "James", "Sports and recovery"),
        new("T5", "Aiko", "Shiatsu and couples"),
    ];

    private static List<SpaBlock> SeedSpaBlocks(DateOnly today)
    {
        static TimeOnly T(int h, int m = 0) => new(h, m);

        // Hand-crafted for "today" so the evening has a clear mix of open and booked times.
        var blocks = new List<SpaBlock>
        {
            new("T1", today, T(9), T(12)), new("T1", today, T(14), T(17)), new("T1", today, T(19), T(22)),
            new("T2", today, T(10), T(15, 30)), new("T2", today, T(17, 30), T(22)),
            new("T3", today, T(8), T(11)), new("T3", today, T(15), T(18)), new("T3", today, T(20), T(22)),
            new("T4", today, T(12), T(16)), new("T4", today, T(17), T(18, 30)), new("T4", today, T(21), T(22)),
            new("T5", today, T(13), T(17, 30)), new("T5", today, T(20), T(22)),
        };

        // Pseudo-random load for the following days.
        for (var d = 1; d <= 5; d++)
        {
            var date = today.AddDays(d);
            foreach (var therapist in new[] { "T1", "T2", "T3", "T4", "T5" })
            {
                for (var hour = 8; hour < 22; hour += 2)
                {
                    if (StableHash($"{therapist}|{date:yyyyMMdd}|{hour}") % 3 == 0)
                    {
                        blocks.Add(new(therapist, date, T(hour), T(Math.Min(hour + 2, 22))));
                    }
                }
            }
        }

        return blocks;
    }

    private static List<PlayerProfile> SeedPlayers(DateOnly today) =>
    [
        new("LR-88410023", "G-1001", "Black Lion", 412_000, 12_500m, 18_750m, 4_800m, ["Baccarat", "Blackjack"], "Monica Alvarez",
        [
            new(today.AddDays(-1), "Baccarat (high-limit salon)", 4.5, 1_500m, 12_150m),
            new(today, "Blackjack", 2.0, 500m, 6_600m),
        ]),
        new("LR-55120987", "G-1002", "Gold", 18_400, 350m, 420m, 220m, ["Video poker", "Slots"], null,
        [
            new(today, "Video poker", 3.0, 5m, 420m),
        ]),
        new("LR-33018844", "G-1003", "Member", 900, 40m, 0m, 15m, ["Slots"], null, []),
    ];

    private static List<ResortEvent> SeedEvents(DateOnly today)
    {
        var events = new List<ResortEvent>
        {
            new("EV-WEIGHIN", "Official Weigh-In: Morales vs. Kane", "Boxing", "Grand Lion Garden Arena", today, new TimeOnly(16, 0), new TimeOnly(17, 0),
                "Free public weigh-in for tomorrow's title fight. Doors at 3:30 PM.",
                [new("General Admission (free)", 0m, 2_000)]),
            new("EV-BOXING", "Championship Boxing: Diego \"El Martillo\" Morales vs. Tyrell \"The Storm\" Kane", "Boxing", "Grand Lion Garden Arena",
                today.AddDays(1), new TimeOnly(17, 0), new TimeOnly(23, 0),
                "WBC Middleweight World Title, 12 rounds. Undercard from 5:00 PM, main event ring walk around 8:30 PM.",
                [
                    new("Ringside Floor A", 2_500m, 6),
                    new("Floor B", 1_200m, 24),
                    new("Lower Bowl 100s", 450m, 180),
                    new("Upper Bowl 200s", 175m, 640),
                ]),
            new("EV-ONYX", "Onyx Nightclub: DJ Solaris", "Nightlife", "Onyx Nightclub", today, new TimeOnly(22, 30), new TimeOnly(23, 59),
                "Resident DJ night. Dress code: upscale nightlife attire.",
                [new("General Admission", 60m, 400), new("VIP Table (bottle minimum)", 2_000m, 8)]),
            new("EV-COMEDY", "Late Laughs at the Velvet Room", "Comedy", "The Velvet Room", today, new TimeOnly(21, 0), new TimeOnly(22, 30),
                "Four touring headliners, 21+.",
                [new("Reserved Seating", 65m, 90)]),
        };

        for (var d = 0; d <= 4; d++)
        {
            var date = today.AddDays(d);
            if (date.DayOfWeek == DayOfWeek.Tuesday) continue; // dark night
            foreach (var start in new[] { new TimeOnly(19, 0), new TimeOnly(21, 30) })
            {
                events.Add(new($"EV-AQUA-{date:MMdd}-{start:HHmm}", "AQUALUX: an acrobatic water spectacular", "Show", "Lumiere Theater", date, start, start.AddMinutes(90),
                    "Divers, aerialists and a 1.5 million gallon stage pool.",
                    [
                        new("Category A", 189m, 20 + (int)(StableHash($"A{date}{start}") % 60)),
                        new("Category B", 139m, 40 + (int)(StableHash($"B{date}{start}") % 90)),
                        new("Category C", 99m, 60 + (int)(StableHash($"C{date}{start}") % 120)),
                    ]));
            }
        }

        return events;
    }

    private static List<Shop> SeedShops() =>
    [
        new("Lion Boutique", "Resort logo wear and gifts", "Grand Tower lobby", new TimeOnly(7, 0), new TimeOnly(23, 0)),
        new("Gold & Gems", "Fine jewelry and watches", "Promenade shops", new TimeOnly(10, 0), new TimeOnly(22, 0)),
        new("The Corner Market", "Snacks, sundries, sunscreen, phone chargers", "Casino level near the elevators", new TimeOnly(0, 0), new TimeOnly(23, 59)),
        new("Fight Shop", "Official fight night merchandise", "Grand Lion Garden Arena concourse", new TimeOnly(10, 0), new TimeOnly(23, 0)),
        new("Desert Threads", "Swimwear and resort fashion", "Pool promenade", new TimeOnly(9, 0), new TimeOnly(19, 0)),
    ];

    private static List<LostItem> SeedLostAndFound(DateOnly today) =>
    [
        new("LF-201", "Black leather wallet", "Baccarat salon", today.AddDays(-1)),
        new("LF-202", "Silver iPhone with a blue case", "Grand Pool, lounger 14", today),
        new("LF-203", "Child's stuffed lion toy", "The Grand Buffet", today),
        new("LF-204", "Prescription sunglasses, tortoise frame", "Cantina del Sol patio", today.AddDays(-2)),
    ];
}
