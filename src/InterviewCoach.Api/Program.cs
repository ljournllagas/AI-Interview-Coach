using InterviewCoach.Api.Health;

var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

HealthEndpoints.Map(app);

app.Run();

public partial class Program;
