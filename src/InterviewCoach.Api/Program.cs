using InterviewCoach.Api.Auth;
using InterviewCoach.Api.Health;
using InterviewCoach.Api.Spike;
using InterviewCoach.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAuth(builder.Configuration);
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

HealthEndpoints.Map(app);
AuthEndpoints.Map(app);
SpikeEndpoints.Map(app);

app.Run();

public partial class Program;
