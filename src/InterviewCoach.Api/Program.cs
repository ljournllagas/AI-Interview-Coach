using InterviewCoach.Api.Auth;
using InterviewCoach.Api.Health;
using InterviewCoach.Api.Security;
using InterviewCoach.Api.Spike;
using InterviewCoach.Application.Audit;
using InterviewCoach.Infrastructure;
using InterviewCoach.Infrastructure.Audit;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<IAuditLog, AuditLog>();
builder.Services.AddAuth(builder.Configuration, builder.Environment);
builder.Services.AddAuthorization();
builder.Services.AddAppAntiforgery();
builder.Services.AddAppRateLimiting(builder.Configuration);

var app = builder.Build();

// Before authentication so the OIDC callback is limited too (R18).
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

HealthEndpoints.Map(app);
AuthEndpoints.Map(app);
SpikeEndpoints.Map(app);

app.Run();

public partial class Program;
