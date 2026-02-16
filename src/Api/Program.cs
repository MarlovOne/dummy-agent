using DummyAgent.Api;
using DummyAgent.Channels;

var builder = WebApplication.CreateBuilder(args);

// Add DummyAgent services
builder.Services.AddDummyAgent(builder.Configuration);

// Add Razor Pages
builder.Services.AddRazorPages();

var app = builder.Build();

// Mount channel endpoints
app.MapDummyAgentChannels();

// Mount Razor Pages
app.MapRazorPages();

// Health check
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

app.Run();
