namespace MgmAiResort.Core.Domain;

/// <summary>
/// Who is talking to the concierge right now. In production this comes from the authenticated
/// app session or the room key; in the demo it is picked from a drop-down.
/// Tools read the guest from here, so the model never has to guess or fabricate an identity.
/// </summary>
public sealed class GuestContext
{
    public Guest? Current { get; set; }

    public bool IsIdentified => Current is not null;

    public string Describe() => Current is { } g
        ? $"{g.FullName} (guest id {g.GuestId}), room {g.RoomNumber} in the {g.Tower}, {g.RoomType}. " +
          $"Stay: {g.CheckIn:MMM d} to {g.CheckOut:MMM d}. Lion Rewards {g.Tier} member {g.LoyaltyId}. " +
          $"Known preferences: {string.Join("; ", g.Preferences)}."
        : "An anonymous visitor who is not signed in. Do not reveal any guest-specific information; offer general resort information and ask them to sign in with their room key or Lion Rewards number to book or access their stay.";
}
