namespace MgmAiResort.MenuPdfGenerator;

public sealed record MenuItem(string Name, string Description, string Price, string? Dietary = null);

public sealed record MenuSection(string Title, IReadOnlyList<MenuItem> Items);

public sealed record RestaurantDocument(
    string RestaurantId,
    string About,
    IReadOnlyList<string> Hours,
    IReadOnlyList<string> HappyHour,
    IReadOnlyList<MenuSection> Menu,
    IReadOnlyList<string> DietaryNotes,
    IReadOnlyList<string> Policies);

/// <summary>
/// The content each restaurant "publishes" as its PDF. The PDFs are the only place where menus,
/// prices and happy hour live, so the Dining agent must use vector search to answer those questions.
/// </summary>
public static class MenuContent
{
    public static IReadOnlyList<RestaurantDocument> All =>
    [
        new("lions-prime-steakhouse",
            "A classic Las Vegas steakhouse with USDA Prime beef dry-aged in house for 45 days, a 1,200 label wine cellar and private booths overlooking the arena plaza. Executive Chef Marco Delgado.",
            ["Dinner nightly 5:00 PM to 10:30 PM", "Bar opens at 4:00 PM", "Fight nights: extended service until midnight in the bar"],
            ["Happy hour in the bar and lounge, Sunday to Thursday 4:00 PM to 6:00 PM",
             "Half-price wagyu sliders ($14), oysters on the half shell $2 each, $12 classic martinis and Manhattans, $10 house cabernet",
             "Not available on fight nights or holidays"],
            [
                new("STARTERS", [
                    new("Jumbo Shrimp Cocktail", "Horseradish cocktail sauce, lemon", "$28", "gluten free"),
                    new("Thick-Cut Bacon", "Maple glaze, black pepper, frisee", "$24"),
                    new("Steak Tartare", "Hand-cut prime filet, quail egg, crostini", "$26"),
                    new("Wedge Salad", "Iceberg, blue cheese, heirloom tomato, bacon lardons", "$18", "gluten free"),
                ]),
                new("FROM THE BROILER", [
                    new("Filet Mignon 8 oz", "Center cut, the most tender cut on the menu", "$68", "gluten free"),
                    new("Bone-In Ribeye 22 oz", "45-day dry-aged, our signature", "$92", "gluten free"),
                    new("New York Strip 16 oz", "Dry-aged, peppercorn crust", "$74", "gluten free"),
                    new("Japanese A5 Wagyu", "Miyazaki prefecture, priced per ounce, 3 oz minimum", "$45 per oz", "gluten free"),
                    new("Tomahawk for Two 40 oz", "Carved tableside, two sides included", "$210", "gluten free"),
                ]),
                new("SEAFOOD AND MORE", [
                    new("Chilean Sea Bass", "Miso glaze, baby bok choy", "$58"),
                    new("Whole Maine Lobster", "Steamed or broiled, drawn butter", "Market price"),
                    new("Roasted Mushroom Wellington", "Wild mushrooms, spinach, puff pastry, truffle jus", "$42", "vegetarian"),
                ]),
                new("SIDES TO SHARE", [
                    new("Lobster Mac and Cheese", "Three cheeses, Maine lobster", "$32"),
                    new("Truffle Fries", "Parmesan, white truffle oil", "$16", "vegetarian"),
                    new("Creamed Spinach", "Nutmeg, parmesan", "$15", "vegetarian"),
                    new("Loaded Baked Potato", "Bacon, cheddar, sour cream, chives", "$15", "gluten free"),
                ]),
                new("DESSERTS", [
                    new("Twelve-Layer Chocolate Cake", "Served warm with vanilla bean ice cream", "$19", "vegetarian"),
                    new("New York Cheesecake", "Seasonal berry compote", "$16", "vegetarian"),
                ]),
            ],
            ["Most steaks and sides can be prepared gluten free.", "Shellfish is prepared in a shared kitchen; please tell your server about any allergy.", "A vegan tasting plate is available on request."],
            ["Business casual, no athletic wear or tank tops.", "Reservations recommended; corner booths can be requested.", "Corkage $50 per bottle, two bottle maximum."]),

        new("sakura-omakase",
            "A 14 seat hinoki counter where Chef Kenji Watanabe serves a seasonal omakase with fish flown in daily from Tokyo's Toyosu market, plus an a la carte dining room and a rare sake library.",
            ["Dinner Tuesday to Sunday 5:30 PM to 11:00 PM", "Closed Mondays", "Omakase counter seatings at 6:00 PM and 8:30 PM"],
            ["Sake hour at the lounge, Tuesday to Friday 5:30 PM to 6:30 PM",
             "$9 sake flights, $12 yuzu highballs, half-price hand rolls (from $7)"],
            [
                new("OMAKASE", [
                    new("Chef's Omakase", "Eighteen courses of nigiri, sashimi and seasonal small plates", "$295 per guest"),
                    new("Sake Pairing", "Six pours from the sake library", "$140 per guest"),
                ]),
                new("SASHIMI AND NIGIRI", [
                    new("Otoro", "Fatty bluefin tuna belly, two pieces", "$34"),
                    new("Hokkaido Uni", "Sea urchin, two pieces", "$30"),
                    new("Kanpachi", "Amberjack, yuzu kosho, two pieces", "$16"),
                    new("Salmon Belly Aburi", "Torched, sweet soy, two pieces", "$14"),
                ]),
                new("SIGNATURE ROLLS", [
                    new("Lion Roll", "Spicy tuna, avocado, seared wagyu on top", "$32"),
                    new("Garden Roll", "Cucumber, avocado, pickled daikon, shiso", "$16", "vegan"),
                    new("Lobster Tempura Roll", "Mango, sweet chili aioli", "$29"),
                ]),
                new("HOT DISHES", [
                    new("Miso Black Cod", "Marinated three days, hajikami", "$48"),
                    new("A5 Wagyu Ishiyaki", "Cooked on a hot stone at the table", "$95"),
                    new("Vegetable Tempura", "Seasonal vegetables, matcha salt", "$22", "vegetarian"),
                ]),
                new("DESSERTS", [
                    new("Black Sesame Panna Cotta", "Kinako, kuromitsu syrup", "$15"),
                    new("Mochi Ice Cream Trio", "Matcha, mango, strawberry", "$14", "vegetarian"),
                ]),
            ],
            ["Gluten free soy sauce (tamari) is available.", "The omakase can be adapted for shellfish allergies with 24 hours notice.", "A vegetarian omakase is available with advance notice."],
            ["Smart casual.", "Omakase counter requires a credit card to hold; 48 hour cancellation policy.", "Guests 21+ at the counter after 8:00 PM."]),

        new("trattoria-bellissimo",
            "A lively Italian trattoria on Restaurant Row with pasta made by hand every morning, a wood-fired oven from Naples and a terrace facing the fountains. Chef Giulia Romano.",
            ["Lunch daily 11:30 AM to 3:00 PM", "Dinner daily 5:00 PM to 11:00 PM", "Weekend brunch Saturday and Sunday 10:00 AM to 2:00 PM"],
            ["Aperitivo hour daily 3:00 PM to 6:00 PM at the bar and terrace",
             "$9 Aperol and Campari spritzes, $8 Peroni drafts, $10 house wines",
             "Free chef's bites with every drink: arancini, focaccia and olives",
             "Half-price margherita pizza ($11)"],
            [
                new("ANTIPASTI", [
                    new("Burrata Pugliese", "Heirloom tomatoes, basil, aged balsamic", "$21", "vegetarian"),
                    new("Fritto Misto", "Calamari, shrimp, zucchini, lemon aioli", "$24"),
                    new("Carpaccio di Manzo", "Arugula, capers, parmigiano", "$22"),
                ]),
                new("PASTA FATTA IN CASA", [
                    new("Cacio e Pepe", "Tonnarelli, pecorino romano, black pepper", "$26", "vegetarian"),
                    new("Pappardelle Bolognese", "Slow-braised veal and pork ragu", "$32"),
                    new("Lobster Ravioli", "Saffron cream, chives", "$42"),
                    new("Wild Mushroom Risotto", "Carnaroli rice, porcini, truffle butter", "$34", "vegetarian, gluten free"),
                    new("Gluten Free Penne Pomodoro", "San Marzano tomato, basil", "$24", "vegan, gluten free"),
                ]),
                new("WOOD-FIRED PIZZA", [
                    new("Margherita", "San Marzano tomato, fior di latte, basil", "$22", "vegetarian"),
                    new("Diavola", "Spicy salami, chili honey", "$26"),
                    new("Tartufo", "Truffle cream, mushrooms, fontina", "$29", "vegetarian"),
                ]),
                new("SECONDI", [
                    new("Chicken Parmigiana", "Hand-pounded, vodka sauce, mozzarella", "$36"),
                    new("Branzino al Forno", "Whole roasted, lemon, capers, olive oil", "$44", "gluten free"),
                    new("Veal Osso Buco", "Saffron risotto, gremolata", "$56"),
                ]),
                new("DOLCI", [
                    new("Tiramisu della Nonna", "Espresso, mascarpone, cocoa", "$14", "vegetarian"),
                    new("Cannoli Siciliani", "Ricotta, pistachio, orange", "$12", "vegetarian"),
                ]),
            ],
            ["Many vegetarian and vegan dishes; ask for the plant-based menu.", "Gluten free pasta can be substituted in any pasta dish for $4."],
            ["Casual elegant.", "Terrace seating is first come, first served.", "Large party menus available for 10 or more."]),

        new("le-petit-lion",
            "Two Michelin star French dining in a twelve table salon inside The Mansion. Chef Antoine Moreau presents a nine course seasonal tasting menu alongside a 6,000 bottle Bordeaux and Burgundy cellar.",
            ["Dinner Wednesday to Sunday 5:30 PM to 10:00 PM", "Closed Monday and Tuesday", "Last seating 8:45 PM"],
            ["No happy hour. The Salon bar offers a Champagne hour Wednesday to Sunday 5:30 PM to 6:30 PM: $25 Champagne by the glass and complimentary gougeres."],
            [
                new("MENU DEGUSTATION", [
                    new("Nine Course Tasting Menu", "Seasonal tasting menu", "$425 per guest"),
                    new("Wine Pairing", "Sommelier's pairing", "$295 per guest"),
                    new("Prestige Wine Pairing", "Grand cru pairing", "$650 per guest"),
                ]),
                new("SIGNATURE COURSES", [
                    new("Le Caviar", "Osetra caviar, crab, cauliflower cream", "Included in tasting"),
                    new("La Langoustine", "Truffled ravioli, foie gras emulsion", "Included in tasting"),
                    new("Le Boeuf", "Wagyu, bone marrow, pommes souffles", "Included in tasting"),
                    new("Le Chariot de Fromages", "Selection of 30 French cheeses", "Included in tasting"),
                    new("Le Souffle", "Grand Marnier souffle, vanilla creme anglaise", "Included in tasting"),
                ]),
                new("A LA CARTE AT THE SALON BAR", [
                    new("Pommes Puree", "The famous butter-rich potato puree", "$28", "vegetarian, gluten free"),
                    new("Petit Plateau", "Caviar, blinis, creme fraiche", "$145"),
                ]),
            ],
            ["A vegetarian tasting menu is available with 48 hours notice.", "Shellfish allergies can be accommodated with a modified tasting; please advise when booking."],
            ["Jacket required for gentlemen.", "Credit card required to book; 72 hour cancellation policy, $200 per guest fee.", "Children over 12 welcome."]),

        new("emerald-garden",
            "Elegant Cantonese cuisine with Peking duck carved tableside and handmade dim sum served all day, just steps from the high-limit salon. Chef Wing Lau.",
            ["Daily 11:00 AM to 11:30 PM", "Dim sum served all day", "Late-night noodle bar Friday and Saturday until 2:00 AM (walk-in only)"],
            ["Happy hour daily 3:00 PM to 5:30 PM in the lounge",
             "$6 steamed dim sum baskets, $8 Tsingtao, $11 lychee martinis"],
            [
                new("DIM SUM", [
                    new("Har Gow", "Crystal shrimp dumplings, four pieces", "$12"),
                    new("Siu Mai", "Pork and shrimp, flying fish roe", "$12"),
                    new("Vegetable Dumplings", "Spinach, mushroom, bamboo shoot", "$10", "vegan"),
                    new("Char Siu Bao", "Barbecue pork buns, three pieces", "$11"),
                    new("Xiao Long Bao", "Soup dumplings, pork and crab", "$16"),
                ]),
                new("SIGNATURES", [
                    new("Whole Peking Duck", "Carved tableside, pancakes, hoisin, scallion; serves 2 to 4", "$128"),
                    new("Wok-Fried Lobster", "Ginger and scallion", "Market price"),
                    new("Honey Glazed Black Pepper Wagyu", "Wok-tossed, garlic, onion", "$68"),
                    new("Mapo Tofu", "Sichuan peppercorn, chili bean sauce", "$24", "vegetarian"),
                ]),
                new("NOODLES AND RICE", [
                    new("Beef Chow Fun", "Wide rice noodles, bean sprouts", "$28"),
                    new("Yangzhou Fried Rice", "Shrimp, char siu, egg", "$26"),
                    new("Buddha's Delight Noodles", "Seasonal vegetables, tofu", "$22", "vegan"),
                ]),
                new("DESSERTS", [
                    new("Mango Pudding", "Fresh mango, evaporated milk", "$10", "vegetarian, gluten free"),
                    new("Egg Custard Tarts", "Three pieces, served warm", "$9", "vegetarian"),
                ]),
            ],
            ["Ask for the gluten free soy sauce.", "Most dishes can be prepared without MSG."],
            ["Casual.", "Peking duck should be pre-ordered for parties of 6 or more."]),

        new("grand-buffet",
            "Nine live-action stations, from a prime rib carving station to a crepe bar, made to order all day.",
            ["Breakfast daily 7:00 AM to 11:00 AM", "Lunch Monday to Friday 11:00 AM to 3:00 PM", "Weekend brunch Saturday and Sunday 9:00 AM to 3:00 PM", "Dinner daily 4:30 PM to 9:30 PM"],
            ["No happy hour. Bottomless mimosas available at weekend brunch for $25."],
            [
                new("PRICING", [
                    new("Breakfast", "Adults; children 5 to 11 half price; under 5 free", "$38"),
                    new("Lunch", "Adults", "$42"),
                    new("Weekend Brunch", "Adults, includes omelet and crepe stations", "$54"),
                    new("Dinner", "Adults, includes prime rib and crab legs", "$69"),
                    new("Seafood Dinner Upgrade", "Friday and Saturday, unlimited snow crab and oysters", "$20 supplement"),
                ]),
                new("STATIONS", [
                    new("Carving Station", "Prime rib, roast turkey, smoked brisket", "Included"),
                    new("Asian Station", "Made-to-order noodles, dim sum, sushi", "Included"),
                    new("Italian Station", "Pasta made to order, wood-fired pizza", "Included"),
                    new("Mexican Station", "Street tacos, pozole, fresh salsas", "Included"),
                    new("Plant-Based Station", "Grain bowls, roasted vegetables, vegan curries", "Included", "vegan"),
                    new("Dessert Pavilion", "Gelato, crepes, 30 pastries and a chocolate fountain", "Included"),
                ]),
            ],
            ["Allergen cards at every dish; a chef can prepare gluten free or allergy-safe plates on request."],
            ["Casual.", "Lion Rewards members save $5; Gold and above skip the line."]),

        new("cantina-del-sol",
            "A breezy Mexican cantina on the pool promenade with street tacos, ceviches and one of the largest tequila and mezcal collections in Nevada (150 labels).",
            ["Daily 11:00 AM to 11:00 PM", "Bar open until midnight Friday and Saturday"],
            ["Happy hour daily 3:00 PM to 6:00 PM, and late-night happy hour 10:00 PM to close",
             "$6 margaritas (classic or spicy), $5 Mexican beers, $3 street tacos, $8 chips with guacamole",
             "Tequila Tuesday: half-price premium tequila flights all day"],
            [
                new("PARA LA MESA", [
                    new("Guacamole Tableside", "Avocado, serrano, lime, pomegranate", "$16", "vegan, gluten free"),
                    new("Queso Fundido", "Chihuahua cheese, chorizo, flour tortillas", "$15"),
                    new("Ceviche Verde", "Shrimp and scallop, tomatillo, cucumber", "$19", "gluten free"),
                ]),
                new("TACOS", [
                    new("Al Pastor", "Spit-roasted pork, pineapple, cilantro, three tacos", "$17", "gluten free"),
                    new("Baja Fish", "Beer-battered cod, cabbage, chipotle crema, three tacos", "$18"),
                    new("Birria", "Braised beef, consome for dipping, three tacos", "$19"),
                    new("Hongos", "Roasted mushrooms, salsa macha, three tacos", "$15", "vegan, gluten free"),
                ]),
                new("PLATOS", [
                    new("Carne Asada", "Grilled skirt steak, rice, beans, tortillas", "$34", "gluten free"),
                    new("Chicken Enchiladas", "Mole poblano, sesame, queso fresco", "$26"),
                ]),
                new("COCKTAILS", [
                    new("Cadillac Margarita", "Anejo tequila, Grand Marnier, lime", "$19"),
                    new("Mezcal Paloma", "Mezcal, grapefruit, salt", "$17"),
                    new("Tequila Flight", "Three premium tequilas", "$29"),
                ]),
            ],
            ["Corn tortillas are gluten free; fryer is shared."],
            ["Casual, swimwear cover-ups required.", "Walk-ins welcome; reservations recommended for parties over 6."]),

        new("lions-den-sports-bar",
            "The Lion's Den is the resort's sports bar next to the Race and Sportsbook, with 80 screens, 40 craft beers on tap and stadium seating for every fight and game.",
            ["Daily 10:00 AM to midnight", "Fight nights: open until 2:00 AM with a $25 cover for the main card screening"],
            ["Happy hour Monday to Friday 3:00 PM to 6:00 PM",
             "$5 domestic drafts, $7 craft drafts, $6 well drinks, half-price wings and nachos",
             "Game day special: $25 bucket of five beers during NFL games"],
            [
                new("STARTERS", [
                    new("Lion's Wings", "Ten wings, buffalo, honey garlic or dry rub", "$19", "gluten free"),
                    new("Stadium Nachos", "Chili, queso, jalapenos, pico de gallo", "$18"),
                    new("Pretzel Bites", "Beer cheese, spicy mustard", "$13", "vegetarian"),
                ]),
                new("BURGERS AND SANDWICHES", [
                    new("Knockout Burger", "Double smash patty, American cheese, special sauce", "$21"),
                    new("Impossible Burger", "Plant-based patty, vegan cheese", "$20", "vegan"),
                    new("Philly Cheesesteak", "Shaved ribeye, provolone, peppers", "$22"),
                ]),
                new("MAINS", [
                    new("Fish and Chips", "Beer-battered cod, malt vinegar", "$24"),
                    new("BBQ Ribs", "Half rack, coleslaw, fries", "$29", "gluten free"),
                ]),
            ],
            ["Gluten free buns available."],
            ["Casual.", "Seating on fight nights is first come, first served unless a booth is reserved."]),
    ];
}
