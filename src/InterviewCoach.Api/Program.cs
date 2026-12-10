using InterviewCoach.Api.Health;
using InterviewCoach.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

HealthEndpoints.Map(app);

app.Run();

public partial class Program;
