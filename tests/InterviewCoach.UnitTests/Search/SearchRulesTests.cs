using InterviewCoach.Application.Search;

namespace InterviewCoach.UnitTests.Search;

public sealed class SearchRulesTests
{
    private static readonly HashSet<string> PublishedProfiles = new(StringComparer.Ordinal)
    {
        "dotnet-backend-engineer",
        "ai-engineer",
    };

    [Fact]
    public void ParseQuery_RejectsMixedCaseDuplicateKeyAndKeepsFirstLowercaseValue()
    {
        var mixed = SearchRules.ParseQuery("?q=x&Q=y", PublishedProfiles);

        Assert.Null(mixed.Query);
        Assert.Equal(["Unknown query parameter."], mixed.Errors["Q"]);
        Assert.False(mixed.Errors.ContainsKey("q"));

        var repeated = SearchRules.ParseQuery("?q=first&q=second", PublishedProfiles);

        Assert.True(repeated.IsValid);
        Assert.Equal("first", repeated.Query!.Q);
    }

    [Fact]
    public void ParseQuery_DecodesPercentAndPlusInKeysAndValues()
    {
        var encodedKey = SearchRules.ParseQuery("?%71=a+b%20c", PublishedProfiles);
        Assert.True(encodedKey.IsValid);
        Assert.Equal("a b c", encodedKey.Query!.Q);

        var plusKey = SearchRules.ParseQuery("?q=x&foo+bar=1", PublishedProfiles);
        Assert.Equal(["Unknown query parameter."], plusKey.Errors["foo bar"]);

        var plusValue = SearchRules.ParseQuery("?q=one+two%2Bthree", PublishedProfiles);
        Assert.Equal("one two+three", plusValue.Query!.Q);
    }

    [Fact]
    public void ParseQuery_DedupesRepeatedAndDifferentlyEncodedUnknownKeys()
    {
        var repeated = SearchRules.ParseQuery("?q=x&Foo=1&Foo=2", PublishedProfiles);

        Assert.Single(repeated.Errors);
        Assert.Equal(["Unknown query parameter."], repeated.Errors["Foo"]);

        var encoded = SearchRules.ParseQuery("?q=x&Q=1&%51=2", PublishedProfiles);

        Assert.Single(encoded.Errors);
        Assert.Equal(["Unknown query parameter."], encoded.Errors["Q"]);
    }

    [Fact]
    public void ParseQuery_RequiresQAndTreatsBlankOptionalValuesAsDefaults()
    {
        foreach (var raw in new string?[] { null, "", "?", "?q=", "?q=+++", "?q=%20%20" })
        {
            var invalid = SearchRules.ParseQuery(raw, PublishedProfiles);

            Assert.False(invalid.IsValid);
            Assert.Equal(["Enter a search term."], invalid.Errors["q"]);
        }

        var defaults = SearchRules.ParseQuery(
            "?q=async&type=&profile=&level=&limit=&offset=",
            PublishedProfiles);

        Assert.True(defaults.IsValid);
        var query = defaults.Query!;
        Assert.Equal("async", query.Q);
        Assert.Equal("all", query.Type);
        Assert.Equal("all", query.Profile);
        Assert.Equal("all", query.Level);
        Assert.Equal(SearchRules.DefaultLimit, query.Limit);
        Assert.Equal(0, query.Offset);
    }

    [Fact]
    public void ParseQuery_TrimsValuesAndCollectsAllFieldErrors()
    {
        var validation = SearchRules.ParseQuery(
            "?q=+async+&type=Prep_Question&profile=unknown&level=easy&limit=0&offset=201",
            PublishedProfiles);

        Assert.False(validation.IsValid);
        Assert.Null(validation.Query);
        Assert.Equal(["Choose a content type."], validation.Errors["type"]);
        Assert.Equal(["Choose a career profile."], validation.Errors["profile"]);
        Assert.Equal(["Choose a level."], validation.Errors["level"]);
        Assert.Equal(["Choose a limit from 1 to 50."], validation.Errors["limit"]);
        Assert.Equal(["Choose an offset from 0 to 200."], validation.Errors["offset"]);
        Assert.False(validation.Errors.ContainsKey("q"));
    }

    [Fact]
    public void ParseQuery_ValidatesConcreteProfileOnlyWhenPublishedKeysAreSupplied()
    {
        var deferred = SearchRules.ParseQuery("?q=async&profile=dotnet-backend-engineer", null);
        Assert.True(deferred.IsValid);
        Assert.Equal("dotnet-backend-engineer", deferred.Query!.Profile);

        var known = SearchRules.ParseQuery("?q=async&profile=dotnet-backend-engineer", PublishedProfiles);
        Assert.True(known.IsValid);

        var unknown = SearchRules.ParseQuery("?q=async&profile=missing-profile", PublishedProfiles);
        Assert.Equal(["Choose a career profile."], unknown.Errors["profile"]);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("20", 20)]
    [InlineData("50", 50)]
    [InlineData(" 25 ", 25)]
    public void ParseQuery_AcceptsValidLimits(string raw, int expected)
    {
        var validation = SearchRules.ParseQuery($"?q=x&limit={raw}", PublishedProfiles);

        Assert.True(validation.IsValid);
        Assert.Equal(expected, validation.Query!.Limit);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("51")]
    [InlineData("+5")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("abc")]
    [InlineData("99999999999999999999")]
    public void ParseQuery_RejectsInvalidLimits(string raw)
    {
        var validation = SearchRules.ParseQuery($"?q=x&limit={Uri.EscapeDataString(raw)}", PublishedProfiles);

        Assert.False(validation.IsValid);
        Assert.Equal(["Choose a limit from 1 to 50."], validation.Errors["limit"]);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("200", 200)]
    public void ParseQuery_AcceptsValidOffsets(string raw, int expected)
    {
        var validation = SearchRules.ParseQuery($"?q=x&offset={raw}", PublishedProfiles);

        Assert.True(validation.IsValid);
        Assert.Equal(expected, validation.Query!.Offset);
    }

    [Theory]
    [InlineData("201")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("1.0")]
    [InlineData("text")]
    public void ParseQuery_RejectsInvalidOffsets(string raw)
    {
        var validation = SearchRules.ParseQuery($"?q=x&offset={Uri.EscapeDataString(raw)}", PublishedProfiles);

        Assert.False(validation.IsValid);
        Assert.Equal(["Choose an offset from 0 to 200."], validation.Errors["offset"]);
    }

    [Theory]
    [InlineData("\0")]
    [InlineData("\u0001")]
    [InlineData("\u001F")]
    [InlineData("\u007F")]
    [InlineData("\u0085")]
    [InlineData("\u202E")]
    [InlineData("\u200B")]
    [InlineData("\uFEFF")]
    [InlineData("\u2066")]
    [InlineData("a\u202Eb")]
    public void ParseQuery_RejectsControlAndFormatRunesInQ(string value)
    {
        var validation = SearchRules.ParseQuery($"?q={Uri.EscapeDataString(value)}", PublishedProfiles);

        Assert.False(validation.IsValid);
        Assert.Equal(["Enter a search term."], validation.Errors["q"]);
    }

    [Fact]
    public void ParseQuery_CountsCodePointsRatherThanUtf16Units()
    {
        var hundredAstral = string.Concat(Enumerable.Repeat("😀", 100));
        var accepted = SearchRules.ParseQuery($"?q={Uri.EscapeDataString(hundredAstral)}", PublishedProfiles);
        Assert.True(accepted.IsValid);
        Assert.Equal(hundredAstral, accepted.Query!.Q);

        var hundredMixed = "a" + string.Concat(Enumerable.Repeat("😀", 99));
        var mixed = SearchRules.ParseQuery($"?q={Uri.EscapeDataString(hundredMixed)}", PublishedProfiles);
        Assert.True(mixed.IsValid);

        var tooLong = string.Concat(Enumerable.Repeat("😀", 101));
        var rejected = SearchRules.ParseQuery($"?q={Uri.EscapeDataString(tooLong)}", PublishedProfiles);
        Assert.False(rejected.IsValid);
        Assert.Equal(["Keep your search to 100 characters or fewer."], rejected.Errors["q"]);
    }

    [Fact]
    public void ParseQuery_RejectsUppercaseAndUnknownKeysAndCollectsWithQError()
    {
        var upper = SearchRules.ParseQuery("?Q=x", PublishedProfiles);

        Assert.Equal(["Unknown query parameter."], upper.Errors["Q"]);
        Assert.Equal(["Enter a search term."], upper.Errors["q"]);

        var encodedQ = SearchRules.ParseQuery("?q=x&%71=y", PublishedProfiles);
        Assert.True(encodedQ.IsValid);
        Assert.Equal("x", encodedQ.Query!.Q);

        var casing = SearchRules.ParseQuery("?q=x&Type=drill", PublishedProfiles);
        Assert.Equal(["Unknown query parameter."], casing.Errors["Type"]);
        Assert.False(casing.Errors.ContainsKey("q"));
    }

    [Theory]
    [InlineData("all", true)]
    [InlineData("prep_question", true)]
    [InlineData("interview_report", true)]
    [InlineData("unknown", false)]
    [InlineData("Drill", false)]
    public void ParseQuery_ValidatesType(string value, bool valid)
    {
        var validation = SearchRules.ParseQuery($"?q=x&type={value}", PublishedProfiles);

        Assert.Equal(valid, validation.IsValid);
        if (!valid)
        {
            Assert.Equal(["Choose a content type."], validation.Errors["type"]);
        }
    }

    [Theory]
    [InlineData("all")]
    [InlineData("junior")]
    [InlineData("mid")]
    [InlineData("senior")]
    [InlineData("architect")]
    public void ParseQuery_AcceptsValidLevels(string value)
    {
        var validation = SearchRules.ParseQuery($"?q=x&level={value}", PublishedProfiles);

        Assert.True(validation.IsValid);
        Assert.Equal(value, validation.Query!.Level);
    }

    [Theory]
    [InlineData("easy")]
    [InlineData("medium")]
    [InlineData("hard")]
    [InlineData("Junior")]
    [InlineData("mid-level")]
    public void ParseQuery_RejectsCodingDifficultyAndCasedLevels(string value)
    {
        var validation = SearchRules.ParseQuery($"?q=x&level={value}", PublishedProfiles);

        Assert.False(validation.IsValid);
        Assert.Equal(["Choose a level."], validation.Errors["level"]);
    }

    [Fact]
    public void EscapeLikePattern_EscapesPercentUnderscoreAndBackslash()
    {
        Assert.Equal("\\%", SearchRules.EscapeLikePattern("%"));
        Assert.Equal("\\_", SearchRules.EscapeLikePattern("_"));
        Assert.Equal("\\\\", SearchRules.EscapeLikePattern("\\"));
        Assert.Equal("a\\%b\\_c\\\\d", SearchRules.EscapeLikePattern("a%b_c\\d"));
        Assert.Equal("%a\\%b\\_c\\\\d%", SearchRules.BuildPattern("a%b_c\\d"));
    }

    [Fact]
    public void MatchTier_ReturnsZeroForTitleMatchAndOneForSecondaryOnly()
    {
        Assert.Equal(0, SearchRules.MatchTier("Async all the way", "ASYNC"));
        Assert.Equal(1, SearchRules.MatchTier("Async all the way", "threadpool"));
        Assert.Equal(1, SearchRules.MatchTier(null, "async"));
    }

    [Fact]
    public void ClipTitle_ClipsTo120CodePointsWithEllipsisInsideAndSurrogateSafe()
    {
        var exact = new string('a', 120);
        Assert.Equal(exact, SearchRules.ClipTitle(exact));

        var over = SearchRules.ClipTitle(new string('a', 121));
        Assert.Equal(new string('a', 119) + "…", over);
        Assert.Equal(120, over.EnumerateRunes().Count());

        var astral = string.Concat(Enumerable.Repeat("😀", 121));
        var clipped = SearchRules.ClipTitle(astral);
        Assert.Equal(120, clipped.EnumerateRunes().Count());
        Assert.EndsWith("…", clipped, StringComparison.Ordinal);
        Assert.DoesNotContain('\uFFFD', clipped);
        Assert.Equal(string.Concat(Enumerable.Repeat("😀", 119)) + "…", clipped);
    }

    [Fact]
    public void ClipTitle_StripsControlAndFormatAndCollapsesWhitespace()
    {
        Assert.Equal("a bc", SearchRules.ClipTitle("  a\n\t b\u202Ec\u200B  "));
        Assert.Equal("xy", SearchRules.ClipTitle("x\0y"));
        Assert.Equal("hello world", SearchRules.ClipTitle("hello   world"));
        Assert.Equal(string.Empty, SearchRules.ClipTitle(" \n "));
        Assert.Equal(string.Empty, SearchRules.ClipTitle(null));
    }

    [Fact]
    public void ClipSnippet_ClipsTo160CodePointsWithEllipsisInsideAndSurrogateSafe()
    {
        var exact = new string('b', 160);
        Assert.Equal(exact, SearchRules.ClipSnippet(exact));

        var over = SearchRules.ClipSnippet(new string('b', 161));
        Assert.Equal(new string('b', 159) + "…", over);
        Assert.Equal(160, over.EnumerateRunes().Count());

        var astral = string.Concat(Enumerable.Repeat("😀", 161));
        var clipped = SearchRules.ClipSnippet(astral);
        Assert.Equal(160, clipped.EnumerateRunes().Count());
        Assert.DoesNotContain('\uFFFD', clipped);
        Assert.Equal(string.Concat(Enumerable.Repeat("😀", 159)) + "…", clipped);
    }

    [Fact]
    public void ClipSnippet_WindowsAroundMatchAtStartMiddleAndEnd()
    {
        var startText = "needle" + new string('a', 300);
        var start = SearchRules.ClipSnippet(startText, "NEEDLE");
        Assert.Equal(160, start.EnumerateRunes().Count());
        Assert.StartsWith("needle", start, StringComparison.Ordinal);
        Assert.EndsWith("…", start, StringComparison.Ordinal);
        Assert.DoesNotContain("…", start[..^1], StringComparison.Ordinal);

        var endText = new string('a', 300) + "needle";
        var end = SearchRules.ClipSnippet(endText, "needle");
        Assert.Equal(160, end.EnumerateRunes().Count());
        Assert.StartsWith("…", end, StringComparison.Ordinal);
        Assert.EndsWith("needle", end, StringComparison.Ordinal);

        var middleText = new string('a', 200) + "needle" + new string('b', 200);
        var middle = SearchRules.ClipSnippet(middleText, "needle");
        Assert.Equal(160, middle.EnumerateRunes().Count());
        Assert.StartsWith("…", middle, StringComparison.Ordinal);
        Assert.EndsWith("…", middle, StringComparison.Ordinal);
        Assert.Contains("needle", middle, StringComparison.Ordinal);
    }

    [Fact]
    public void ClipSnippet_CollapsesWhitespaceStripsControlFormatAndFallsBackToStart()
    {
        Assert.Equal("first match", SearchRules.ClipSnippet("  first\n\n match\u202E ", "match"));

        var longText = "prefix " + new string('z', 300);
        var clipped = SearchRules.ClipSnippet(longText, "absent");
        Assert.Equal(160, clipped.EnumerateRunes().Count());
        Assert.StartsWith("prefix z", clipped, StringComparison.Ordinal);
        Assert.EndsWith("…", clipped, StringComparison.Ordinal);
    }

    private static SearchItemView Item(
        string id,
        string type,
        string? profileKey = null,
        string? level = null,
        string? competencyKey = null) =>
        new(
            id,
            type,
            id,
            string.Empty,
            profileKey,
            null,
            competencyKey,
            null,
            level,
            null,
            null,
            "/x");

    [Fact]
    public void SortCandidates_PrepOrdersByTierProfileLevelAndId()
    {
        var candidates = new[]
        {
            new SearchCandidate(Item("q-a0", "prep_question", "ai-engineer"), 0),
            new SearchCandidate(Item("q-a1", "prep_question", "ai-engineer", "architect"), 0),
            new SearchCandidate(Item("q-b", "prep_question", "ai-engineer", "senior"), 0),
            new SearchCandidate(Item("q-c", "prep_question", "ai-engineer", "mid"), 0),
            new SearchCandidate(Item("q-d", "prep_question", "ai-engineer", "junior"), 1),
            new SearchCandidate(Item("q-a", "prep_question", "ai-engineer", "junior"), 0),
            new SearchCandidate(Item("q-0", "prep_question", "dotnet-backend-engineer", "junior"), 0),
        };

        var sorted = SearchRules.SortCandidates("prep_question", candidates);

        Assert.Equal(
            ["q-a", "q-c", "q-b", "q-a1", "q-a0", "q-0", "q-d"],
            sorted.Select(candidate => candidate.Item.Id));
    }

    [Fact]
    public void SortCandidates_AppliesPerTypeTieBreakers()
    {
        var drills = SearchRules.SortCandidates(
            "drill",
            [
                new SearchCandidate(Item("b", "drill", "dotnet-backend-engineer"), 0),
                new SearchCandidate(Item("a", "drill", "ai-engineer"), 0),
                new SearchCandidate(Item("c", "drill", "ai-engineer"), 1),
            ]);
        Assert.Equal(["a", "b", "c"], drills.Select(candidate => candidate.Item.Id));

        var coding = SearchRules.SortCandidates(
            "coding_challenge",
            [
                new SearchCandidate(Item("k2", "coding_challenge", "dotnet-backend-engineer"), 1),
                new SearchCandidate(Item("k3", "coding_challenge", "dotnet-backend-engineer"), 0),
                new SearchCandidate(Item("k1", "coding_challenge", "ai-engineer"), 0),
            ]);
        Assert.Equal(["k1", "k3", "k2"], coding.Select(candidate => candidate.Item.Id));

        var competencies = SearchRules.SortCandidates(
            "competency",
            [
                new SearchCandidate(Item("p:b", "competency", "p", competencyKey: "b"), 0, CompetencyOrder: 2),
                new SearchCandidate(Item("p:c", "competency", "p", competencyKey: "c"), 0, CompetencyOrder: 1),
                new SearchCandidate(Item("p:a", "competency", "p", competencyKey: "a"), 0, CompetencyOrder: 1),
                new SearchCandidate(Item("o:a", "competency", "o", competencyKey: "a"), 0, CompetencyOrder: 0),
            ]);
        Assert.Equal(["o:a", "p:a", "p:c", "p:b"], competencies.Select(candidate => candidate.Item.Id));

        var study = SearchRules.SortCandidates(
            "study_workspace",
            [
                new SearchCandidate(Item("s1", "study_workspace"), 0, UpdatedAt: DateTimeOffset.Parse("2026-01-01T00:00:00Z")),
                new SearchCandidate(Item("s2", "study_workspace"), 0, UpdatedAt: DateTimeOffset.Parse("2026-02-01T00:00:00Z")),
                new SearchCandidate(Item("s3", "study_workspace"), 1, UpdatedAt: DateTimeOffset.Parse("2026-03-01T00:00:00Z")),
                new SearchCandidate(Item("s0", "study_workspace"), 0, UpdatedAt: DateTimeOffset.Parse("2026-02-01T00:00:00Z")),
            ]);
        Assert.Equal(["s0", "s2", "s1", "s3"], study.Select(candidate => candidate.Item.Id));

        var reports = SearchRules.SortCandidates(
            "interview_report",
            [
                new SearchCandidate(Item("r-null", "interview_report"), 0, EndedAt: null),
                new SearchCandidate(Item("r-old", "interview_report"), 0, EndedAt: DateTimeOffset.Parse("2026-01-01T00:00:00Z")),
                new SearchCandidate(Item("r-new", "interview_report"), 0, EndedAt: DateTimeOffset.Parse("2026-02-01T00:00:00Z")),
                new SearchCandidate(Item("r-new-2", "interview_report"), 0, EndedAt: DateTimeOffset.Parse("2026-02-01T00:00:00Z")),
                new SearchCandidate(Item("r-tier", "interview_report"), 1, EndedAt: DateTimeOffset.Parse("2026-03-01T00:00:00Z")),
            ]);
        Assert.Equal(["r-new", "r-new-2", "r-old", "r-null", "r-tier"], reports.Select(candidate => candidate.Item.Id));
    }

    [Fact]
    public void MergeRoundRobin_InterleavesFixedTypeOrderAndSkipsExhaustedTypes()
    {
        var byType = new Dictionary<string, IReadOnlyList<SearchItemView>>
        {
            ["drill"] = [Item("d1", "drill"), Item("d2", "drill"), Item("d3", "drill")],
            ["prep_question"] = [Item("p1", "prep_question"), Item("p2", "prep_question")],
            ["study_workspace"] = [Item("s1", "study_workspace")],
            ["interview_report"] = [Item("r1", "interview_report"), Item("r2", "interview_report")],
        };

        var merged = SearchRules.MergeRoundRobin(byType);

        Assert.Equal(
            ["p1", "d1", "s1", "r1", "p2", "d2", "r2", "d3"],
            merged.Select(item => item.Id));
    }

    [Fact]
    public void BuildView_ComputesGroupsTotalsPaginationHasMoreAndEmptyDefaults()
    {
        var byType = new Dictionary<string, IReadOnlyList<SearchItemView>>
        {
            ["drill"] = [Item("d1", "drill")],
            ["prep_question"] = [Item("p1", "prep_question"), Item("p2", "prep_question")],
            ["study_lesson"] = [Item("l1", "study_lesson")],
        };

        var page = SearchRules.BuildView(byType, limit: 2, offset: 1);

        Assert.Equal(4, page.TotalCount);
        Assert.Equal(2, page.Limit);
        Assert.Equal(1, page.Offset);
        Assert.True(page.HasMore);
        Assert.Equal(["d1", "l1"], page.Items.Select(item => item.Id));
        Assert.Equal(
            [("prep_question", 2), ("drill", 1), ("study_lesson", 1)],
            page.Groups.Select(group => (group.Type, group.Count)));

        var beyond = SearchRules.BuildView(byType, limit: 50, offset: 200);

        Assert.Empty(beyond.Items);
        Assert.Equal(4, beyond.TotalCount);
        Assert.False(beyond.HasMore);
        Assert.Equal(page.Groups, beyond.Groups);

        var lastPage = SearchRules.BuildView(byType, limit: 3, offset: 1);
        Assert.Equal(3, lastPage.Items.Count);
        Assert.False(lastPage.HasMore);

        var empty = SearchRules.BuildView(new Dictionary<string, IReadOnlyList<SearchItemView>>(), 20, 0);
        Assert.Empty(empty.Items);
        Assert.Empty(empty.Groups);
        Assert.Equal(0, empty.TotalCount);
        Assert.False(empty.HasMore);
    }

    [Fact]
    public void BuildView_UsesExactCountsBeyondCandidateWindow()
    {
        var byType = new Dictionary<string, IReadOnlyList<SearchItemView>>
        {
            ["study_learning_record"] = [Item("r1", "study_learning_record"), Item("r2", "study_learning_record")],
            ["interview_report"] = [Item("i1", "interview_report")],
        };
        var counts = new Dictionary<string, int>
        {
            ["study_learning_record"] = 260,
            ["interview_report"] = 255,
        };

        var page = SearchRules.BuildView(byType, counts, limit: 3, offset: 0);

        Assert.Equal(515, page.TotalCount);
        Assert.True(page.HasMore);
        Assert.Equal(
            [("study_learning_record", 260), ("interview_report", 255)],
            page.Groups.Select(group => (group.Type, group.Count)));
        Assert.Equal(["r1", "i1", "r2"], page.Items.Select(item => item.Id));
    }

    [Fact]
    public void BuildDeepLink_BuildsAllTenTypesAndEscapesValues()
    {
        var workspaceId = "11111111-1111-1111-1111-111111111111";
        var itemId = "22222222-2222-2222-2222-222222222222";
        var interviewId = "33333333-3333-3333-3333-333333333333";

        Assert.Equal(
            "/drills?profile=ai-engineer&competency=ai.llm-mechanics&question=ai-engineer%3Aai.llm-mechanics%3Ajunior%3A1#prep-bank",
            SearchRules.BuildDeepLink(
                "prep_question",
                "ai-engineer:ai.llm-mechanics:junior:1",
                "ai-engineer",
                "ai.llm-mechanics"));
        Assert.Equal(
            "/drills?profile=dotnet-backend-engineer&drill=dotnet-async-threadpool",
            SearchRules.BuildDeepLink("drill", "dotnet-async-threadpool", "dotnet-backend-engineer"));
        Assert.Equal(
            "/coding?challenge=distinct-in-order#challenge-distinct-in-order",
            SearchRules.BuildDeepLink("coding_challenge", "distinct-in-order", "dotnet-backend-engineer"));
        Assert.Equal(
            "/career-profiles/ai-engineer/competencies/ai.llm-mechanics",
            SearchRules.BuildDeepLink("competency", "ai-engineer:ai.llm-mechanics", "ai-engineer", "ai.llm-mechanics"));
        Assert.Equal("/glossary#cache-stampede", SearchRules.BuildDeepLink("glossary_term", "cache-stampede"));
        Assert.Equal($"/study/{workspaceId}", SearchRules.BuildDeepLink("study_workspace", workspaceId));
        Assert.Equal(
            $"/study/{workspaceId}#study-lesson-{itemId}",
            SearchRules.BuildDeepLink("study_lesson", itemId, workspaceId: workspaceId));
        Assert.Equal(
            $"/study/{workspaceId}?resource={itemId}#study-resource-{itemId}",
            SearchRules.BuildDeepLink("study_resource", itemId, workspaceId: workspaceId));
        Assert.Equal(
            $"/study/{workspaceId}?record={itemId}#study-record-{itemId}",
            SearchRules.BuildDeepLink("study_learning_record", itemId, workspaceId: workspaceId));
        Assert.Equal(
            $"/study/{workspaceId}?reference={itemId}#study-reference-{itemId}",
            SearchRules.BuildDeepLink("study_reference_doc", itemId, workspaceId: workspaceId));
        Assert.Equal(
            $"/interviews/{interviewId}#report-score",
            SearchRules.BuildDeepLink("interview_report", interviewId));

        var specialId = "a b/c?d&e#f:g%";
        var escaped = Uri.EscapeDataString(specialId);
        Assert.Equal(
            $"/coding?challenge={escaped}#challenge-{escaped}",
            SearchRules.BuildDeepLink("coding_challenge", specialId));
        Assert.Equal(
            $"/drills?profile={Uri.EscapeDataString("p k")}&drill={escaped}",
            SearchRules.BuildDeepLink("drill", specialId, "p k"));
    }

    [Fact]
    public void IncludesType_RestrictsLevelToPrepQuestionsAndProfileExcludesNull()
    {
        Assert.True(SearchRules.IncludesType("prep_question", "all", "mid"));
        Assert.False(SearchRules.IncludesType("drill", "all", "mid"));
        Assert.False(SearchRules.IncludesType("coding_challenge", "all", "mid"));
        Assert.False(SearchRules.IncludesType("drill", "drill", "mid"));
        Assert.True(SearchRules.IncludesType("drill", "drill", "all"));
        Assert.False(SearchRules.IncludesType("drill", "prep_question", "all"));

        Assert.True(SearchRules.MatchesProfile("ai-engineer", "all"));
        Assert.True(SearchRules.MatchesProfile("ai-engineer", "ai-engineer"));
        Assert.False(SearchRules.MatchesProfile("ai-engineer", "dotnet-backend-engineer"));
        Assert.False(SearchRules.MatchesProfile(null, "ai-engineer"));
    }

    [Theory]
    [InlineData("retrieval-augmented generation", "RAG")]
    [InlineData("Retrieval augmented generation", "RAG")]
    [InlineData("rag", "Retrieval-augmented generation")]
    public void Expand_terms_pairs_a_spelled_out_term_with_its_acronym(string query, string other)
    {
        var terms = SearchRules.ExpandTerms(query, [["Retrieval-augmented generation", "RAG"], ["Embedding", "Embeddings"]]);

        Assert.Equal(query, terms[0]);
        Assert.Contains(other, terms);
        Assert.DoesNotContain("Embedding", terms);
    }

    [Theory]
    [InlineData("caching", "Use a cache here", "cache")]
    [InlineData("caching", "Cached responses", "Cached")]
    [InlineData("state", "Two states", "states")]
    [InlineData("state", "HTTP status codes", null)]
    [InlineData("state", "The estate", null)]
    [InlineData("queries", "Write a query", "query")]
    [InlineData("string", "Two strings", null)]
    [InlineData("cache", "Caching", "Caching")]
    [InlineData("test", "Testing", null)]
    [InlineData("async", "Asynced", null)]
    [InlineData("caching data", "Use a cache here", null)]
    public void Word_form_matches_the_stem_with_one_ending(string query, string text, string? expected)
    {
        Assert.Equal(expected, SearchRules.WordFormMatcher(query)?.Invoke(text));
    }

    [Fact]
    public void Matched_term_takes_synonyms_as_whole_words_only()
    {
        string[] terms = ["retrieval-augmented generation", "RAG"];

        Assert.Equal("RAG", SearchRules.MatchedTerm("Chunking for RAG pipelines", terms));
        Assert.Equal("RAG", SearchRules.MatchedTerm("Compare two RAGs.", terms));
        Assert.Null(SearchRules.MatchedTerm("Object storage coverage", terms));
    }

    [Fact]
    public void Build_view_ranks_before_paging_and_keeps_round_robin_order_within_a_rank()
    {
        static SearchItemView Item(string id, string type, string profile) =>
            new(id, type, id, id, profile, profile, null, null, null, null, null, "/x");
        var candidates = new Dictionary<string, IReadOnlyList<SearchItemView>>
        {
            ["prep_question"] = [Item("other", "prep_question", "b"), Item("own-prep", "prep_question", "a")],
            ["drill"] = [Item("own-drill", "drill", "a")],
        };

        var view = SearchRules.BuildView(
            candidates,
            new Dictionary<string, int> { ["prep_question"] = 2, ["drill"] = 1 },
            limit: 2,
            offset: 0,
            rank: item => item.ProfileKey == "a" ? 0 : 1);

        Assert.Equal(["own-drill", "own-prep"], view.Items.Select(item => item.Id));
    }
}
