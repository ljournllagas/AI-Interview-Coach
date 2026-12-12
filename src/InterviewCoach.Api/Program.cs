using System.Text.Json;
using System.Text.Json.Serialization;
using InterviewCoach.Api.Auth;
using InterviewCoach.Api.Endpoints;
using InterviewCoach.Api.Health;
using InterviewCoach.Api.Security;
using InterviewCoach.Api.Spike;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Audit;
using InterviewCoach.Application.Settings;
using InterviewCoach.Infrastructure;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Audit;
using InterviewCoach.Infrastructure.DeveloperProfiles;
using InterviewCoach.Infrastructure.Settings;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<IAuditLog, AuditLog>();
builder.Services.AddScoped<DeveloperProfileService>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<IAiConsentReader>(services => services.GetRequiredService<SettingsService>());

var geminiOptions = new GeminiOptions();
builder.Configuration.GetSection("Gemini").Bind(geminiOptions);
builder.Services.AddSingleton(geminiOptions);
builder.Services.AddSingleton(new RateCard(geminiOptions.RateCard.Models, geminiOptions.RateCard.Version));
builder.Services.AddScoped<IUsageLedger, UsageLedger>();
builder.Services.AddHttpClient<IGenerativeAIProvider, GeminiProvider>(
    client => client.Timeout = TimeSpan.FromSeconds(60));

builder.Services.AddAuth(builder.Configuration, builder.Environment);
builder.Services.AddAuthorization();
builder.Services.AddAppAntiforgery();
builder.Services.AddAppRateLimiting(builder.Configuration);

var app = builder.Build();

// First, so nothing runs for a request that did not come through the Worker.
app.UseOriginLock();
// Before authentication so the OIDC callback is limited too (R18).
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

HealthEndpoints.Map(app);
AuthEndpoints.Map(app);
DeveloperProfileEndpoints.Map(app);
SettingsEndpoints.Map(app);
BootstrapEndpoints.Map(app);
SpikeEndpoints.Map(app);

app.Run();

public partial class Program;
