namespace MgmAiResort.Web;

/// <summary>Scripted prompts for the stage demo. Each one picks the guest that makes the story work.</summary>
public sealed record DemoScenario(string Title, string GuestId, string Prompt, string Shows);

public static class DemoScenarios
{
    public static readonly IReadOnlyList<DemoScenario> All =
    [
        new("Wi-Fi + dinner", "G-1003",
            "What is the wifi password in my room and where do you recommend having dinner tonight? We have two kids with us.",
            "Supervisor splits one question across Hotel and Dining, in parallel. Dining uses the menu PDFs."),
        new("Massage, no conflicts", "G-1002",
            "I want to schedule a massage tonight at the spa.",
            "Spa consults Dining, finds the 7:30 PM dinner and only offers times that fit."),
        new("High roller dinner comp", "G-1001",
            "Book a table for 4 at my favorite restaurant tonight around 8 PM.",
            "Dining books, then asks the Casino Host, who checks theo and comps the dinner."),
        new("Fight night plan", "G-1001",
            "We'd love to watch the title fight tomorrow from good seats and grab dinner before. What do you suggest?",
            "Box Office, Dining and Casino Host collaborate on one evening plan."),
        new("Menu PDF questions", "G-1002",
            "When is happy hour at Cantina del Sol, and what vegetarian dishes does the steakhouse have?",
            "Retrieval over the vectorized restaurant PDFs."),
        new("Checkout + limo", "G-1001",
            "Can I get a 2 PM late checkout on my last day, and a limo to the airport at 3:30 PM that day?",
            "Hotel and Guest Services; tier perks applied automatically."),
        new("Anonymous visitor", "",
            "Hi! What is there to do tonight and where can I eat late?",
            "No identity: agents share only public information."),
    ];
}
