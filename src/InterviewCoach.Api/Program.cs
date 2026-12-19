using System.Text.Json;
using System.Text.Json.Serialization;
using InterviewCoach.Api.Auth;
using InterviewCoach.Api.CareerProfiles;
using InterviewCoach.Api.Endpoints;
using InterviewCoach.Api.Health;
using InterviewCoach.Api.Security;
using InterviewCoach.Api.Testing;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Audit;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Settings;
using InterviewCoach.Infrastructure;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Audit;
using InterviewCoach.Infrastructure.Coding;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Deletion;
using InterviewCoach.Infrastructure.DeveloperProfiles;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.PrepBriefs;
using InterviewCoach.Infrastructure.Progress;
using InterviewCoach.Infrastructure.Settings;
using InterviewCoach.Infrastructure.Study;

// Before the host builder, so the command reads no Google, Gemini, R2 or Data Protection config.
if (args is ["publish-career-profiles", .. var rest])
{
    var configuration = new ConfigurationBuilder()
        .AddUserSecrets<Program>(optional: true)
        .AddEnvironmentVariables()
        .Build();
    return await PublishCareerProfilesCommand.RunAsync(rest, configuration, Console.Out, Console.Error);
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddInfrastructure(builder.Configuration);
var testStorageEnabled = builder.Environment.IsEnvironment("Testing")
    && builder.Configuration.GetValue("TestStorage:Enabled", false);
if (testStorageEnabled)
{
    builder.Services.AddSingleton<InMemoryTestDocumentStorage>();
    builder.Services.AddSingleton<IDocumentStorage>(provider =>
        provider.GetRequiredService<InMemoryTestDocumentStorage>());
}

var testResetEnabled = builder.Environment.IsEnvironment("Testing")
    && builder.Configuration.GetValue("TestAuth:Enabled", false)
    && builder.Configuration.GetValue("TestReset:Enabled", false)
    && builder.Configuration.GetValue("TestStorage:Enabled", false);
builder.Services.AddScoped<IAuditLog, AuditLog>();
builder.Services.AddScoped<DeveloperProfileService>();
builder.Services.AddScoped<CareerProfileQueries>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<IAiConsentReader>(services => services.GetRequiredService<SettingsService>());

var geminiOptions = new GeminiOptions();
builder.Configuration.GetSection("Gemini").Bind(geminiOptions);
builder.Services.AddSingleton(geminiOptions);
builder.Services.AddSingleton(new RateCard(geminiOptions.RateCard.Models, geminiOptions.RateCard.Version));
builder.Services.AddScoped<IUsageLedger, UsageLedger>();

var budgetOptions = new AiBudgetOptions();
builder.Configuration.GetSection("AiBudget").Bind(budgetOptions);
builder.Services.AddSingleton(budgetOptions);
builder.Services.AddScoped<InterviewBudget>();
builder.Services.AddScoped<IAiBudgetGuard, AiBudgetGuard>();
builder.Services.AddScoped<InterviewProfileSnapshot>();
builder.Services.AddScoped<InterviewSweep>();
builder.Services.AddScoped<InterviewService>();
builder.Services.AddScoped<PracticeDrillService>();
builder.Services.AddScoped<PrepBriefService>();
builder.Services.AddOptions<CodingRunnerOptions>()
    .Bind(builder.Configuration.GetSection("CodingRunner"))
    .Validate(
        options => CodingRunnerOptions.IsValidTimeout(options.TimeoutSeconds),
        "CodingRunner:TimeoutSeconds must be between 1 and 120.")
    .ValidateOnStart();
builder.Services.AddSingleton<ICodeExecutionRunner, ProcessCodeExecutionRunner>();
builder.Services.AddScoped<CodingAttemptService>();
builder.Services.AddScoped<DeletionTombstoneWriter>();
builder.Services.AddScoped<DeletionService>();
builder.Services.AddScoped<ProgressService>();
builder.Services.AddScoped<LearningRecommendationService>();
builder.Services.AddScoped<LearningPlanService>();
builder.Services.AddScoped<StudyService>();
builder.Services.AddScoped<StudyGenerationService>();

builder.Services.AddHttpClient<IGenerativeAIProvider, GeminiProvider>(
    client => client.Timeout = TimeSpan.FromSeconds(60));
builder.Services.AddHttpClient<ILiveTokenIssuer, GeminiLiveTokenIssuer>(
    client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddScoped<LiveTokenService>();

builder.Services.AddAuth(builder.Configuration, builder.Environment);
builder.Services.AddAuthorization();
builder.Services.AddAppAntiforgery();

var app = builder.Build();

// Before the origin lock, so even rejected requests carry the security headers.
app.UseSecurityHeaders();
// Next, so nothing runs for a request that did not come through the Worker.
app.UseOriginLock();
app.UseAuthentication();
app.UseAuthorization();

HealthEndpoints.Map(app);
AuthEndpoints.Map(app);
DeveloperProfileEndpoints.Map(app);
CareerProfileEndpoints.Map(app);
JobDescriptionEndpoints.Map(app);
ResumeEndpoints.Map(app);
SkillEndpoints.Map(app);
InterviewEndpoints.Map(app);
PracticeDrillEndpoints.Map(app);
PrepBriefEndpoints.Map(app);
StudyEndpoints.Map(app);
CodingEndpoints.Map(app);
ProgressEndpoints.Map(app);
VoiceDiagnosticsEndpoints.Map(app);
SettingsEndpoints.Map(app);
BootstrapEndpoints.Map(app);
DeletionEndpoints.Map(app);
if (testResetEnabled)
{
    TestResetEndpoints.Map(app);
}

app.Run();
return 0;

public partial class Program;
