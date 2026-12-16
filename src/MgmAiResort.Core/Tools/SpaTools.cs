using System.ComponentModel;
using MgmAiResort.Core.Domain;
using Microsoft.Extensions.AI;
using static MgmAiResort.Core.Tools.ToolHelpers;

namespace MgmAiResort.Core.Tools;

/// <summary>Spa booking system: treatment menu, therapist schedules and appointments.</summary>
public sealed class SpaTools(ResortState state, GuestContext guest)
{
    private static readonly TimeOnly SpaOpens = new(8, 0);
    private static readonly TimeOnly LastStart = new(20, 30);

    public IList<AITool> AsTools() =>
    [
        AIFunctionFactory.Create(ListTreatments, "list_spa_treatments"),
        AIFunctionFactory.Create(FindAvailability, "find_spa_availability"),
        AIFunctionFactory.Create(BookTreatment, "book_spa_treatment"),
        AIFunctionFactory.Create(GetMyAppointments, "get_my_spa_appointments"),
    ];

    [Description("Lists spa treatments with id, duration, price and description, plus spa hours.")]
    public object ListTreatments() => new
    {
        Hours = "Spa open 8:00 AM to 10:00 PM, last appointment starts 8:30 PM. Arrive 30 minutes early to enjoy the steam room and vitality pool.",
        Treatments = state.Treatments.Select(t => new { t.Id, t.Name, t.DurationMinutes, Price = Money(t.Price), t.Description }),
    };

    [Description("Finds open start times for a spa treatment on a date. Each result shows the full time window the guest would be at the spa.")]
    public object FindAvailability(
        [Description("Treatment id or name, e.g. 'swedish-50' or 'deep tissue'")] string treatment,
        [Description("Date: 'today', 'tonight', 'tomorrow', a weekday or yyyy-MM-dd")] string date = "today",
        [Description("Earliest start time, e.g. '5 PM'")] string? earliest = null,
        [Description("Latest start time, e.g. '8:30 PM'")] string? latest = null)
    {
        if (FindTreatment(treatment) is not { } tr) return $"Unknown treatment '{treatment}'. Call list_spa_treatments.";
        var d = ParseDate(date, state.Clock);
        var from = ParseTime(earliest) ?? SpaOpens;
        var to = ParseTime(latest) ?? LastStart;
        if (from < SpaOpens) from = SpaOpens;
        if (to > LastStart) to = LastStart;
        if (d == state.Clock.Today && from < state.Clock.TimeOfDay.AddMinutes(30)) from = state.Clock.TimeOfDay.AddMinutes(30);

        var slots = new List<object>();
        for (var t = RoundUp(from); t <= to; t = t.AddMinutes(30))
        {
            var end = t.AddMinutes(tr.DurationMinutes);
            var free = state.FreeTherapists(d, t, end);
            if (free.Count >= tr.TherapistsRequired)
            {
                slots.Add(new
                {
                    Start = Fmt(t),
                    Window = $"{Fmt(t)} to {Fmt(end)}",
                    Therapists = free.Take(3).Select(x => $"{x.Name} ({x.Specialty})"),
                });
            }
        }

        return new { Treatment = tr.Name, tr.DurationMinutes, Price = Money(tr.Price), Date = Fmt(d), OpenSlots = slots };
    }

    [Description("Books a spa treatment for the signed-in guest at a specific start time. Check availability and schedule conflicts first.")]
    public object BookTreatment(
        [Description("Treatment id or name")] string treatment,
        [Description("Date: 'today', 'tomorrow', a weekday or yyyy-MM-dd")] string date,
        [Description("Start time, e.g. '6:00 PM'")] string startTime,
        [Description("Optional preferred therapist name")] string? therapist = null)
    {
        if (guest.Current is not { } g) return NotSignedIn;
        if (FindTreatment(treatment) is not { } tr) return $"Unknown treatment '{treatment}'.";
        if (ParseTime(startTime) is not { } start) return $"Could not understand the time '{startTime}'.";
        var d = ParseDate(date, state.Clock);
        var free = state.FreeTherapists(d, start, start.AddMinutes(tr.DurationMinutes)).ToList();
        if (!string.IsNullOrWhiteSpace(therapist))
        {
            var preferred = free.Where(f => f.Name.Equals(therapist, StringComparison.OrdinalIgnoreCase)).ToList();
            if (preferred.Count > 0) free = [.. preferred, .. free.Except(preferred)];
        }

        if (free.Count < tr.TherapistsRequired) return new { Booked = false, Reason = $"That time is no longer available for {tr.Name}." };

        var appointment = state.AddSpaAppointment(g.GuestId, tr, free.Take(tr.TherapistsRequired).ToList(), d, start);
        return new
        {
            Booked = true,
            appointment.AppointmentId,
            Treatment = tr.Name,
            Date = Fmt(d),
            Window = $"{Fmt(appointment.Start)} to {Fmt(appointment.End)}",
            Therapists = appointment.TherapistIds.Select(id => state.Therapists.First(t => t.Id == id).Name),
            Price = Money(tr.Price),
            ChargedTo = $"Room {g.RoomNumber}",
            Arrival = $"Please arrive by {Fmt(start.AddMinutes(-30))} at the Spa, Grand Tower level 4.",
        };
    }

    [Description("Gets the signed-in guest's spa appointments.")]
    public object GetMyAppointments()
    {
        if (guest.Current is not { } g) return NotSignedIn;
        var list = state.GetSpaAppointments(g.GuestId);
        if (list.Count == 0) return "The guest has no spa appointments.";
        return list.Select(a => new
        {
            a.AppointmentId,
            Treatment = state.Treatments.First(t => t.Id == a.TreatmentId).Name,
            Date = Fmt(a.Date),
            Window = $"{Fmt(a.Start)} to {Fmt(a.End)}",
            Comped = a.CompVoucherId ?? "No",
        });
    }

    private SpaTreatment? FindTreatment(string value) =>
        state.Treatments.FirstOrDefault(t => t.Id.Equals(value, StringComparison.OrdinalIgnoreCase))
        ?? state.Treatments.FirstOrDefault(t => t.Name.Contains(value, StringComparison.OrdinalIgnoreCase))
        ?? state.Treatments.FirstOrDefault(t => value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(w => w.Length < 3 || t.Name.Contains(w, StringComparison.OrdinalIgnoreCase) || t.Id.Contains(w, StringComparison.OrdinalIgnoreCase)));

    private static TimeOnly RoundUp(TimeOnly t) => t.Minute switch
    {
        0 or 30 => new TimeOnly(t.Hour, t.Minute),
        < 30 => new TimeOnly(t.Hour, 30),
        _ => new TimeOnly(Math.Min(t.Hour + 1, 23), 0),
    };
}
