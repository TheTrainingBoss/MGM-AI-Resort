using MgmAiResort.Core.Agents;
using MgmAiResort.Core.Configuration;
using MgmAiResort.Core.Domain;
using MgmAiResort.Core.Knowledge;
using MgmAiResort.Core.Orchestration;
using MgmAiResort.Web;
using MgmAiResort.Web.Components;
using Microsoft.Extensions.AI;

var builder = WebApplication.CreateBuilder(args);

// Azure OpenAI endpoint and deployment come from dotnet user-secrets (also loaded outside Development).
builder.Configuration.AddUserSecrets<Program>(optional: true);
var aiSettings = builder.Configuration.GetSection(AzureOpenAISettings.SectionName).Get<AzureOpenAISettings>() ?? new AzureOpenAISettings();
builder.Services.AddSingleton(aiSettings);

// ---- Resort systems of record (shared by every guest session) --------------------------------
var demoTime = TimeOnly.TryParse(builder.Configuration["Resort:DemoTime"], out var t) ? t : (TimeOnly?)null;
builder.Services.AddSingleton(new ResortClock(demoTime));
builder.Services.AddSingleton<ResortState>();

// ---- Azure OpenAI clients ----------------------------------------------------------------------
if (aiSettings.IsConfigured)
{
    var openAI = AzureOpenAIClientFactory.CreateOpenAIClient(aiSettings);
    builder.Services.AddSingleton(AzureOpenAIClientFactory.CreateChatClient(openAI, aiSettings));
    builder.Services.AddSingleton(sp => new MenuKnowledgeBase(
        sp.GetRequiredService<ResortState>(),
        sp.GetRequiredService<ILogger<MenuKnowledgeBase>>(),
        AzureOpenAIClientFactory.CreateEmbeddingGenerator(openAI, aiSettings),
        aiSettings.EmbeddingDeployment));
}
else
{
    builder.Services.AddSingleton(sp => new MenuKnowledgeBase(sp.GetRequiredService<ResortState>(), sp.GetRequiredService<ILogger<MenuKnowledgeBase>>()));
}

// Vectorize the restaurant PDFs in the background at startup.
builder.Services.AddHostedService<MenuIngestionService>();

// ---- Per browser session: who the guest is, the live trace, the agent swarm ---------------------
builder.Services.AddScoped<GuestContext>();
builder.Services.AddScoped<ActivityFeed>();
builder.Services.AddScoped(sp => new ResortAgents(
    sp.GetRequiredService<IChatClient>(),
    sp.GetRequiredService<ResortState>(),
    sp.GetRequiredService<GuestContext>(),
    sp.GetRequiredService<MenuKnowledgeBase>(),
    sp.GetRequiredService<ActivityFeed>(),
    sp.GetRequiredService<ILoggerFactory>()));
builder.Services.AddScoped<SupervisorOrchestrator>();
builder.Services.AddScoped<WorkflowOrchestrator>();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Serve the restaurant PDFs so the UI can link to the source documents.
app.MapGet("/menus/{file}", (string file, IConfiguration config) =>
{
    var path = Path.Combine(MenuIngestionService.MenuFolder(config), Path.GetFileName(file));
    return File.Exists(path) ? Results.File(path, "application/pdf") : Results.NotFound();
});

app.Run();
