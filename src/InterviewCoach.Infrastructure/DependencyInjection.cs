using InterviewCoach.Application.Diagnostics;
using InterviewCoach.Application.Documents;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Infrastructure.Audit;
using InterviewCoach.Infrastructure.Diagnostics;
using InterviewCoach.Infrastructure.Documents;
using InterviewCoach.Infrastructure.Documents.Extraction;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Postgres");

        services.AddDbContext<AppDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention());

        services.AddHostedService<AuditPurgeService>();
        services.AddSingleton<IVoiceEventLog>(provider => new JsonVoiceEventLog(
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<VoiceDiagnosticsIngest>();

        var r2 = configuration.GetSection("R2");
        services.AddSingleton(new R2Options
        {
            AccountId = r2["AccountId"] ?? string.Empty,
            AccessKeyId = r2["AccessKeyId"] ?? string.Empty,
            SecretAccessKey = r2["SecretAccessKey"] ?? string.Empty,
            Bucket = r2["Bucket"] ?? string.Empty,
        });
        services.AddSingleton<IDocumentStorage, R2DocumentStorage>();
        services.AddSingleton(new ResumeTextExtractor(DocumentLimits.ExtractionTimeout));
        services.AddSingleton<UploadTokens>();

        services.AddScoped<DocumentAnalyzer>();
        services.AddScoped<AnalysisFlow>();
        services.AddScoped<JobDescriptionService>();
        services.AddScoped<ResumeService>();
        services.AddScoped<InterviewTurnService>();
        services.AddScoped<AnswerEvaluationService>();
        services.AddScoped<DesignCheckService>();
        services.AddScoped<ScoreCheckService>();
        services.AddScoped<TranscriptSegmentService>();
        services.AddScoped<LiveUsageRecorder>();
        services.AddScoped<ReportService>();
        services.AddScoped<LearningRecommendationWriter>();
        services.AddScoped<ScoreEventWriter>();

        return services;
    }
}
