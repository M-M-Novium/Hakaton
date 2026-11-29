using TapNi.Api.Features.Auth;
using TapNi.Api.Features.Catalog;
using TapNi.Api.Features.FormAnalysis;
using TapNi.Api.Features.Health;
using TapNi.Api.Features.Processes;
using TapNi.Api.Features.Realtime;
using TapNi.Api.Features.Submissions;
using TapNi.Api.Features.Templates;
using TapNi.Api.Infrastructure;
using TapNi.Api.Infrastructure.Analyzer;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Pdf;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Realtime;
using TapNi.Api.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApiDefaults()
    .AddCatalog()
    .AddPersistence()
    .AddSecurity()
    .AddRealtime()
    .AddAnalyzerClient()
    .AddPdf()
    .AddSubmissions();

builder.Services.AddOptions<SemanticMatchingOptions>().BindConfiguration("SemanticMatching");
builder.Services.AddSingleton<SemanticFieldMatcher>();

var app = builder.Build();

app.UseApiDefaults();

// Slice-ovi (Vertical Slices); svaki izlaže jednu Map...Endpoints metodu.
app.MapHealthEndpoints();
app.MapCatalogEndpoints();
app.MapAuthEndpoints();
app.MapRealtimeEndpoints();
app.MapFormAnalysisEndpoints();
app.MapSubmissionsEndpoints();
app.MapTemplatesEndpoints();
app.MapProcessesEndpoints();

await app.InitializeTapNiAsync();
await app.RunAsync();

/// <summary>Ulazna tačka; javna zbog integracionih testova (WebApplicationFactory).</summary>
public partial class Program;
