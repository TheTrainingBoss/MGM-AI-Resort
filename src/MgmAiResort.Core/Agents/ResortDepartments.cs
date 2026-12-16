namespace MgmAiResort.Core.Agents;

/// <summary>Display metadata for each agent in the swarm (used by the UI and the workflow router).</summary>
public sealed record DepartmentInfo(string AgentName, string DisplayName, string Icon, string Color, string Summary);

public static class ResortDepartments
{
    public const string Concierge = "ResortConcierge";
    public const string Hotel = "HotelFrontDesk";
    public const string Dining = "DiningConcierge";
    public const string Spa = "SpaWellness";
    public const string Casino = "CasinoHost";
    public const string Entertainment = "EntertainmentBoxOffice";
    public const string GuestServices = "GuestServices";

    public static readonly IReadOnlyList<DepartmentInfo> All =
    [
        new(Concierge, "Resort Concierge", "🦁", "#B8975A", "Supervisor: understands the request and routes each part"),
        new(Hotel, "Hotel Front Desk", "🛎️", "#4F8DFD", "Rooms, Wi-Fi, amenities, housekeeping, checkout, cabanas"),
        new(Dining, "Dining", "🍽️", "#F0663C", "8 restaurants, menu PDFs (RAG), reservations"),
        new(Spa, "Spa & Wellness", "💆", "#3FB68B", "Treatments, therapist schedules, bookings"),
        new(Casino, "Casino Host & Rewards", "🎰", "#C054E0", "Player profile, theo, comps"),
        new(Entertainment, "Arena & Box Office", "🥊", "#E5484D", "Boxing, shows, nightlife tickets"),
        new(GuestServices, "Guest Services", "🚗", "#8E9AAF", "Valet, airport transfers, shops, lost and found"),
    ];

    public static readonly IReadOnlyList<string> Specialists = [Hotel, Dining, Spa, Casino, Entertainment, GuestServices];

    public static DepartmentInfo Find(string agentName) =>
        All.FirstOrDefault(d => d.AgentName == agentName)
        ?? new DepartmentInfo(agentName, agentName, "🤖", "#999999", string.Empty);
}
