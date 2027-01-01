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
using InterviewCoach.Infrastructure.AnswerCoach;
using InterviewCoach.Infrastructure.AnswerLibrary;
using InterviewCoach.Infrastructure.Audit;
using InterviewCoach.Infrastructure.Certificates;
using InterviewCoach.Infrastructure.Coding;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Deletion;
using InterviewCoach.Infrastructure.DesignProblems;
using InterviewCoach.Infrastructure.DeveloperProfiles;
using InterviewCoach.Infrastructure.Drills;
using InterviewCoach.Infrastructure.Explainer;
using InterviewCoach.Infrastructure.Glossary;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.Infrastructure.PrepBriefs;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.Infrastructure.Progress;
using InterviewCoach.Infrastructure.Projects;
using InterviewCoach.Infrastructure.Search;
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
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<InterviewCoach.Application.Auth.ICurrentUser, InterviewCoach.Api.Auth.HttpContextCurrentUser>();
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
builder.Services.AddScoped<InterviewCoach.Infrastructure.Users.UserAccountService>();
builder.Services.AddScoped<InterviewCoach.Infrastructure.Users.OnboardingService>();
builder.Services.AddScoped<DeveloperProfileService>();
builder.Services.AddScoped<CareerProfileQueries>();
builder.Services.AddScoped<PrepBankQueries>();
builder.Services.AddScoped<GlossaryQueries>();
builder.Services.AddScoped<InterviewCoach.Infrastructure.Content.ContentReportService>();
builder.Services.AddScoped<GlossaryProgressService>();
builder.Services.AddScoped<PrepBankProgressService>();
builder.Services.AddScoped<InterviewDrillProgressService>();
builder.Services.AddScoped<ProjectProgressService>();
builder.Services.AddScoped<CertificateService>();
builder.Services.AddScoped<InterviewCoach.Infrastructure.KnowledgeChecks.KnowledgeCheckService>();
builder.Services.AddScoped<AnswerCoachService>();
builder.Services.AddScoped<ExplainerService>();
builder.Services.AddScoped<AnswerLibraryService>();
builder.Services.AddScoped<InterviewCoach.Infrastructure.CareerProfiles.CareerProfileSelectionService>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<IAiConsentReader>(services => services.GetRequiredService<SettingsService>());

var geminiOptions = new GeminiOptions();
builder.Configuration.GetSection("Gemini").Bind(geminiOptions);
builder.Services.AddSingleton(geminiOptions);
builder.Services.AddSingleton(new RateCard(geminiOptions.RateCard.Models, geminiOptions.RateCard.Version));
builder.Services.AddScoped<IUsageLedger, UsageLedger>();
var keyEncryptionOptions = InterviewCoach.Infrastructure.Security.UserKeyEncryptionOptions.FromConfiguration(builder.Configuration);
builder.Services.AddSingleton(keyEncryptionOptions);
builder.Services.AddSingleton<InterviewCoach.Infrastructure.Security.IUserKeyCipher, InterviewCoach.Infrastructure.Security.AesGcmUserKeyCipher>();
builder.Services.AddHttpClient<InterviewCoach.Application.Settings.IGeminiKeyVerifier, InterviewCoach.Infrastructure.Ai.GeminiKeyVerifier>(
    client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddScoped<InterviewCoach.Infrastructure.Users.GeminiKeyService>();
builder.Services.AddScoped<InterviewCoach.Infrastructure.Users.AccountExportService>();
var rateLimitOptions = InterviewCoach.Api.Security.RateLimitOptions.FromConfiguration(builder.Configuration);
builder.Services.AddAppRateLimiting(rateLimitOptions);
builder.Services.AddExceptionHandler<InterviewCoach.Api.Errors.GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddScoped<InterviewCoach.Application.Ai.IGeminiCredentialProvider, InterviewCoach.Infrastructure.Users.GeminiCredentialProvider>();

var budgetOptions = new AiBudgetOptions();
builder.Configuration.GetSection("AiBudget").Bind(budgetOptions);
builder.Services.AddSingleton(budgetOptions);
builder.Services.AddScoped<InterviewBudget>();
builder.Services.AddScoped<IAiBudgetGuard, AiBudgetGuard>();
builder.Services.AddScoped<InterviewProfileSnapshot>();
builder.Services.AddScoped<DesignRoundService>();
builder.Services.AddScoped<InterviewSweep>();
builder.Services.AddScoped<InterviewService>();
builder.Services.AddScoped<LearningHintService>();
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
builder.Services.AddScoped<LeaderboardMemberService>();
builder.Services.AddScoped<LeaderboardReadService>();
builder.Services.AddScoped<SocialService>();
builder.Services.AddScoped<RivalChallengeService>();
builder.Services.AddScoped<NameReportService>();
builder.Services.AddScoped<DeletionTombstoneWriter>();
builder.Services.AddScoped<DeletionService>();
builder.Services.AddScoped<ProgressService>();
builder.Services.AddScoped<ProgressActivityService>();
builder.Services.AddScoped<ReadinessService>();
builder.Services.AddScoped<JobInterviewService>();
builder.Services.AddScoped<JobInterviewRecordService>();
builder.Services.AddScoped<JobInterviewPlanService>();
builder.Services.AddScoped<LearningRecommendationService>();
builder.Services.AddScoped<LearningPlanService>();
builder.Services.AddScoped<CompetencyHubService>();
builder.Services.AddScoped<ReviewQueueService>();
builder.Services.AddScoped<StudyService>();
builder.Services.AddScoped<StudyGenerationService>();
builder.Services.AddScoped<SearchService>();

// The design round browser test answers model calls from a fixed provider; no other environment may (TestAi).
if (builder.Environment.IsEnvironment("Testing") && builder.Configuration.GetValue("TestAi:Enabled", false))
{
    builder.Services.AddHttpClient<GeminiProvider>(client => client.Timeout = TimeSpan.FromSeconds(60));
    builder.Services.AddTransient<IGenerativeAIProvider>(
        services => new TestAiProvider(services.GetRequiredService<GeminiProvider>()));
}
else
{
    builder.Services.AddHttpClient<IGenerativeAIProvider, GeminiProvider>(
        client => client.Timeout = TimeSpan.FromSeconds(60));
}

builder.Services.AddHttpClient<ILiveTokenIssuer, GeminiLiveTokenIssuer>(
    client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddScoped<LiveTokenService>();

builder.Services.AddAuth(builder.Configuration, builder.Environment);
builder.Services.AddAuthorization();
builder.Services.AddAppAntiforgery();

var app = builder.Build();

// Before the origin lock, so even rejected requests carry the security headers.
app.UseSecurityHeaders();
app.UseExceptionHandler();
// Next, so nothing runs for a request that did not come through the Worker.
app.UseOriginLock();
app.UseMiddleware<AuthIpRateLimitMiddleware>();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    var value = context.User.FindFirst(SignInDecision.UserIdClaim)?.Value;
    Guid? userId = Guid.TryParse(value, out var parsed) ? parsed : null;
    using var scope = InterviewCoach.Application.Auth.UserContext.Begin(userId);
    await next();
});
app.UseAuthorization();
app.UseRateLimiter();
app.UseOnboardingGate();

HealthEndpoints.Map(app);
AuthEndpoints.Map(app);
OnboardingEndpoints.Map(app);
DeveloperProfileEndpoints.Map(app);
CareerProfileEndpoints.Map(app);
PrepBankEndpoints.Map(app);
GlossaryEndpoints.Map(app);
ContentReportEndpoints.Map(app);
GlossaryProgressEndpoints.Map(app);
PrepBankProgressEndpoints.Map(app);
InterviewDrillProgressEndpoints.Map(app);
ProjectEndpoints.Map(app);
CertificateEndpoints.Map(app);
KnowledgeCheckEndpoints.Map(app);
AnswerCoachEndpoints.Map(app);
ExplainerEndpoints.Map(app);
AnswerLibraryEndpoints.Map(app);
CareerProfileSelectionEndpoints.Map(app);
JobDescriptionEndpoints.Map(app);
ResumeEndpoints.Map(app);
SkillEndpoints.Map(app);
InterviewEndpoints.Map(app);
DesignRoundEndpoints.Map(app);
PracticeDrillEndpoints.Map(app);
PrepBriefEndpoints.Map(app);
StudyEndpoints.Map(app);
CodingEndpoints.Map(app);
LeaderboardEndpoints.Map(app);
RivalChallengeEndpoints.Map(app);
ProgressEndpoints.Map(app);
JobInterviewEndpoints.Map(app);
ReviewEndpoints.Map(app);
SearchEndpoints.Map(app);
VoiceDiagnosticsEndpoints.Map(app);
SettingsEndpoints.Map(app);
GeminiKeyEndpoints.Map(app);
BootstrapEndpoints.Map(app);
AccountEndpoints.Map(app);
DeletionEndpoints.Map(app);
if (testResetEnabled)
{
    TestResetEndpoints.Map(app);
}
if (testStorageEnabled)
{
    TestStorageEndpoints.Map(app);
}

app.Run();
return 0;

public partial class Program;



