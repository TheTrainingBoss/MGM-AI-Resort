// Generates one PDF per restaurant (menu, happy hour, hours of operation) into data/menus.
// The web app vectorizes these PDFs at startup. Run:  dotnet run --project tools/MgmAiResort.MenuPdfGenerator

using MgmAiResort.Core.Domain;
using MgmAiResort.MenuPdfGenerator;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var output = args.Length > 0 ? args[0] : FindRepoFolder("data", "menus");
Directory.CreateDirectory(output);

var restaurants = ResortState.SeedRestaurants().ToDictionary(r => r.Id);
var gold = Color.FromHex("#B8975A");
var ink = Color.FromHex("#1B1B1B");

foreach (var doc in MenuContent.All)
{
    var r = restaurants[doc.RestaurantId];
    var path = Path.Combine(output, r.MenuFileName);

    Document.Create(container =>
    {
        container.Page(page =>
        {
            page.Size(PageSizes.Letter);
            page.Margin(40);
            page.DefaultTextStyle(t => t.FontSize(10).FontColor(ink));

            page.Header().Column(col =>
            {
                col.Item().Text("MGM AI RESORT  |  LAS VEGAS").FontSize(8).FontColor(gold);
                col.Item().Text(r.Name.ToUpperInvariant()).FontSize(24).Bold();
                col.Item().Text($"{r.Cuisine}  ·  {r.Location}  ·  {r.PriceRange}").FontSize(10).Italic();
                col.Item().PaddingTop(6).LineHorizontal(1).LineColor(gold);
            });

            page.Content().PaddingTop(12).Column(col =>
            {
                col.Spacing(10);
                col.Item().Text(doc.About);

                Section(col, "HOURS OF OPERATION", doc.Hours);
                Section(col, "HAPPY HOUR", doc.HappyHour);

                col.Item().PaddingTop(6).Text("MENU").FontSize(16).Bold().FontColor(gold);
                foreach (var section in doc.Menu)
                {
                    col.Item().Text(section.Title).FontSize(12).Bold();
                    foreach (var item in section.Items)
                    {
                        col.Item().ShowEntire().Column(entry =>
                        {
                            entry.Item().Row(row =>
                            {
                                row.RelativeItem().Text(text =>
                                {
                                    text.Span(item.Name).SemiBold();
                                    if (item.Dietary is not null) text.Span($"  ({item.Dietary})").Italic().FontColor(Colors.Green.Darken2);
                                });
                                row.ConstantItem(90).AlignRight().Text(item.Price).SemiBold();
                            });
                            entry.Item().Text(item.Description).FontSize(9).FontColor(Colors.Grey.Darken2);
                        });
                    }
                }

                Section(col, "DIETARY AND ALLERGEN NOTES", doc.DietaryNotes);
                Section(col, "RESERVATIONS AND POLICIES", [.. doc.Policies, "Reservations through the MGM AI Resort concierge or the resort app."]);
            });

            page.Footer().AlignCenter().Text(t =>
            {
                t.Span($"{r.Name}  ·  page ").FontSize(8);
                t.CurrentPageNumber().FontSize(8);
                t.Span(" of ").FontSize(8);
                t.TotalPages().FontSize(8);
            });
        });
    }).GeneratePdf(path);

    Console.WriteLine($"Wrote {path}");
}

static void Section(ColumnDescriptor col, string title, IEnumerable<string> lines)
{
    col.Item().PaddingTop(4).Text(title).FontSize(12).Bold();
    foreach (var line in lines) col.Item().Text($"•  {line}");
}

static string FindRepoFolder(params string[] parts)
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MgmAiResort.slnx"))) dir = dir.Parent;
    return Path.Combine([dir?.FullName ?? Directory.GetCurrentDirectory(), .. parts]);
}
