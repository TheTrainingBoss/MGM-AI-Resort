# MGM AI Resort: multi-agent concierge

A conference demo of **Microsoft Agent Framework 1.29.0** on **.NET 11** and **Azure OpenAI**.
A guest asks one question; a supervisor agent splits it and routes each part to the department agent that owns it.
Department agents use their own line-of-business tools and **consult each other** (Spa checks Dining, Dining asks the Casino Host for comps).

## Solution

| Project | What it is |
|---|---|
| `src/MgmAiResort.Core` | Agents, tools, resort data, PDF knowledge base, both orchestrators |
| `src/MgmAiResort.Web` | Blazor Server UI: chat, guest switcher, demo scenarios, live agent-swarm trace |
| `tools/MgmAiResort.MenuPdfGenerator` | Generates one PDF per restaurant (menu, happy hour, hours) into `data/menus` |
| `data/menus/*.pdf` | The 8 restaurant documents that get vectorized at startup |

## The agent swarm

```mermaid
flowchart TD
    G[Guest] --> C[ResortConcierge<br/>supervisor]
    C --> H[HotelFrontDesk]
    C --> D[DiningConcierge]
    C --> S[SpaWellness]
    C --> K[CasinoHost]
    C --> E[EntertainmentBoxOffice]
    C --> GS[GuestServices]
    S -- "any dinner tonight?" --> D
    D -- "can we comp this?" --> K
    E -- "dinner conflict?" --> D
    E -- "ticket comp?" --> K
    D -. vector search .-> PDF[(8 restaurant PDFs)]
```

| Agent | Tools (systems of record) |
|---|---|
| **ResortConcierge** | the six department agents, via `AIAgent.AsAIFunction()` |
| **HotelFrontDesk** | room, Wi-Fi credentials, amenities and policies, housekeeping, late checkout, pool cabanas |
| **DiningConcierge** | restaurant list, `search_menus_and_hours` (RAG over the PDFs), availability, book, cancel, my reservations, + CasinoHost agent |
| **SpaWellness** | treatments, therapist availability, booking, my appointments, + DiningConcierge agent |
| **CasinoHost** | player profile (tier, theo, comp balance, host), `evaluate_comp`, `issue_comp`, casino info |
| **EntertainmentBoxOffice** | events (boxing, AQUALUX show, nightclub, comedy), seats, buy tickets, my tickets, + Dining and Casino agents |
| **GuestServices** | valet, airport transfer and limo, shops, lost and found |

### Agent Framework features shown

* `ChatClientAgent` via `IChatClient.AsAIAgent(...)` on Azure OpenAI
* **Agents as tools**: `agent.AsAIFunction()` for supervisor routing and agent-to-agent consultation
* **Parallel tool calls**: concurrent `FunctionInvokingChatClient`, so Hotel and Dining answer at the same time
* **Agent middleware**: `AsBuilder().Use(...)` run middleware and function-invocation middleware feed the live trace (`ResortAgents.cs`)
* **AIContextProvider**: `ResortContextProvider` injects the resort clock and the signed-in guest into every agent run
* **AgentSession**: multi-turn memory for the concierge
* **Structured output**: `RunAsync<TriagePlan>()` in workflow mode
* **Workflows**: `WorkflowBuilder` with a conditional fan-out edge, concurrent executors and a composer (`WorkflowOrchestrator.cs`)
* **RAG**: PdfPig extraction, section-aware chunking, Azure OpenAI embeddings (`IEmbeddingGenerator`), cosine search with `TensorPrimitives`

### Two orchestration modes (toggle in the top bar)

1. **Supervisor**: the concierge agent decides at run time which agents to call (agents as tools). Flexible and conversational.
2. **Workflow**: a deterministic graph. Triage agent returns a typed plan, only the planned departments run (in parallel), a composer writes the reply.

```
[Triage] --fan-out (selected only)--> [Hotel] [Dining] [Spa] [Casino] [Box Office] [Guest Services] --> [Composer] --> answer
```

## Setup

Requirements: .NET 11 SDK, an Azure OpenAI resource with a chat deployment (gpt-5.4, gpt-6-luna, gpt-6-sol or similar, with tool calling).

```powershell
cd src/MgmAiResort.Web
dotnet user-secrets set "AzureOpenAI:Endpoint" "https://YOUR-RESOURCE.openai.azure.com/"
dotnet user-secrets set "AzureOpenAI:Deployment" "gpt-5.4"
```

Optional secrets:

| Key | Purpose |
|---|---|
| `AzureOpenAI:EmbeddingDeployment` | e.g. `text-embedding-3-small` for semantic PDF search. Without it, a local keyword embedder is used so the demo still works. |
| `AzureOpenAI:ApiKey` | API key auth. Without it, `DefaultAzureCredential` is used (`az login`; your account needs the *Cognitive Services OpenAI User* role). |
| `AzureOpenAI:TenantId` | Tenant for `DefaultAzureCredential`. |

`AzureOpenAI:Model` is accepted as an alias for `Deployment`. The endpoint can be the bare resource URL or end in `/openai/v1`.

Run:

```powershell
dotnet run --project src/MgmAiResort.Web
```

Open http://localhost:5084. To regenerate the restaurant PDFs after editing `MenuContent.cs`:

```powershell
dotnet run --project tools/MgmAiResort.MenuPdfGenerator
```

## Demo script

The resort clock is pinned to **3:00 PM today** (`Resort:DemoTime` in `appsettings.json`) so "tonight" always works the same on stage.
Each scenario button switches to the right guest and sends the prompt.

| # | Scenario | Guest | What the audience sees |
|---|---|---|---|
| 1 | *"What is the wifi password in my room and where do you recommend having dinner tonight?"* | Priya (Member, 2 kids) | Concierge calls **Hotel** and **Dining in parallel**; Dining searches the menu PDFs and checks availability |
| 2 | *"I want to schedule a massage tonight at the spa."* | Jordan (Gold) | **Spa asks Dining** for tonight's reservations, finds the 7:30 PM anniversary dinner at Trattoria Bellissimo, skips 6:30 to 7:30 PM, offers 5:00 to 6:00 PM |
| 3 | *"Book a table for 4 at my favorite restaurant tonight around 8 PM."* | Alex (Black Lion) | Dining books Lion's Prime, then **asks the Casino Host**, who reads $18,750 trip theo and **comps the dinner** (host Monica Alvarez, wine on the house) |
| 4 | *"We'd love to watch the title fight tomorrow from good seats and grab dinner before."* | Alex | Box Office finds Alex already holds ringside seats, Dining spots the 6 PM Sakura reservation, Casino Host weighs in |
| 5 | *"When is happy hour at Cantina del Sol, and what vegetarian dishes does the steakhouse have?"* | Jordan | Pure RAG over two different PDFs, with sources |
| 6 | *"Can I get a 2 PM late checkout on my last day, and a limo to the airport at 3:30 PM that day?"* | Alex | Hotel and Guest Services; Black Lion perks (free late checkout, free limo) applied by the tools |
| 7 | *"Hi! What is there to do tonight and where can I eat late?"* | Anonymous | Same agents, no identity: only public information |

Tips:
* Run scenario 2 in **Supervisor**, then switch to **Workflow** and run it again to compare dynamic routing with a fixed graph.
* Keep the right-hand trace visible: the indentation shows who called whom, with timings for every agent and tool.
* Follow up in the chat ("book the 5:30") to show the concierge keeps context across turns.

## Guests

| Guest | Tier | Room | Story |
|---|---|---|---|
| Alex Rivera | Black Lion | 2417 Grand Tower | High-limit baccarat, favorite restaurant Lion's Prime, shellfish allergy, ringside fight tickets, Sakura tomorrow 6 PM |
| Jordan Lee | Gold | 1102 West Tower | Vegetarian, anniversary dinner tonight 7:30 PM at Trattoria Bellissimo |
| Priya Shah | Member | 3021 Grand Tower | Family with two kids, breakfast buffet tomorrow |

All data is fictional and in memory (`ResortState.cs`); every restart resets it.
