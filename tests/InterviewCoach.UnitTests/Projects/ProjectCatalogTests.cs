using System.Text.Json;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.Infrastructure.Projects;
using InterviewCoach.UnitTests.GradingChecks;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.UnitTests.Projects;

public sealed class ProjectCatalogTests
{
    private const string Profile = "dotnet-backend-engineer";

    [Fact]
    public void Loan_desk_has_its_steps_checks_and_questions()
    {
        var project = ProjectCatalog.ForProfile(Profile)!;

        Assert.Equal("dotnet-loan-desk", project.ProjectKey);
        Assert.Same(project, ProjectCatalog.Find("dotnet-loan-desk"));
        Assert.Null(ProjectCatalog.ForProfile("ai-engineer"));
        Assert.Equal("released", project.ReviewStatus);
        Assert.Equal(5, project.Rules.Count);
        Assert.Equal(["s1", "s2", "s3", "s4", "s5", "s6", "s7", "s8"], project.Steps.Select(step => step.Id));
        Assert.Equal([3, 3, 5, 3, 3, 4, 3, 5], project.Steps.Select(step => step.Checks.Count));
        Assert.All(project.Steps, step => Assert.All(step.Checks, check => Assert.StartsWith(step.Id + "-", check.Id)));
        Assert.Equal(10, project.Questions.Count);
        Assert.All(project.Questions, question => Assert.Equal(3, question.Points.Count));
        Assert.Equal(
            [null, "s2", "s3", "s3", "s4", "s5", "s6", "s7", "s8", "s8"],
            project.Questions.Select(question => question.StepId));
        Assert.Equal("s5", project.QuestionsOpenAfter);

        var ids = project.Steps.SelectMany(step => step.Checks).Select(check => check.Id)
            .Concat(project.Questions.Select(question => question.Id))
            .ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.All(ids, id => Assert.True(id.Length <= 40, id));
    }

    [Fact]
    public void Hints_and_texts_hold_the_facts_of_the_brief()
    {
        var steps = ProjectCatalog.ForProfile(Profile)!.Steps;

        Assert.Contains(steps[4].Links!, link => link.Url == "https://learn.microsoft.com/en-us/ef/core/modeling/indexes");
        Assert.DoesNotContain("HasFilter", steps[4].Hint);
        Assert.Contains("no key in the repository", steps[5].Hint);
        Assert.Contains("a page of overdue loans", steps[7].Build);
        Assert.NotNull(steps[0].Safety);
    }

    [Fact]
    public void The_cv_line_keeps_the_two_brackets_that_the_learner_fills_in()
    {
        Assert.Equal(
            "{Project name}, .NET 10 API with EF Core, tests and GitHub Actions. {link to your repository}",
            ProjectCatalog.ForProfile(Profile)!.CvLine);
    }

    [Fact]
    public void The_deploy_file_never_turns_draft_projects_on()
    {
        var deployed = File.ReadAllText(Path.Combine(TempRepo.Real, "deploy", "cloudrun.env.json"));

        Assert.DoesNotContain("DraftProjects", deployed, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_deployed_settings_offer_the_project()
    {
        var deployed = JsonSerializer.Deserialize<Dictionary<string, string?>>(
            File.ReadAllText(Path.Combine(TempRepo.Real, "deploy", "cloudrun.env.json")))!;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(deployed.ToDictionary(row => row.Key.Replace("__", ":"), row => row.Value))
            .Build();

        Assert.True(ProjectCatalog.IsOffered(configuration, ProjectCatalog.ForProfile(Profile)!));
    }

    [Theory]
    [InlineData("draft", "true", "false", false)]
    [InlineData("draft", "true", "true", true)]
    [InlineData("released", "true", "false", true)]
    [InlineData("reviewed", "true", "false", true)]
    [InlineData("released", "false", "true", false)]
    public void A_project_needs_its_setting_and_a_status_that_is_on(
        string status, string guidedProject, string draftProjects, bool offered)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Features:GuidedProject"] = guidedProject,
                ["Features:DraftProjects"] = draftProjects,
            })
            .Build();

        Assert.Equal(offered, ProjectCatalog.IsOffered(
            configuration, ProjectCatalog.ForProfile(Profile)! with { ReviewStatus = status }));
    }

    [Fact]
    public void Every_read_first_link_names_a_junior_prep_bank_question_that_exists()
    {
        var project = ProjectCatalog.ForProfile(Profile)!;
        var items = PrepBankCatalog.Get(Profile)!.Items.ToDictionary(item => item.Id, StringComparer.Ordinal);

        foreach (var reading in project.Steps.SelectMany(step => step.ReadFirst))
        {
            var item = items[reading.QuestionId];
            Assert.Equal("junior", item.Level);
            Assert.Equal(reading.CompetencyKey, item.CompetencyKey);
        }

        var extra = Assert.Single(project.Steps, step => step.ReadAfter is not null);
        Assert.Equal("s5", extra.Id);
        Assert.Equal("dotnet.relational-modeling", extra.ReadAfter!.CompetencyKey);
        Assert.Equal("mid", items[extra.ReadAfter.QuestionId].Level);
    }
}
