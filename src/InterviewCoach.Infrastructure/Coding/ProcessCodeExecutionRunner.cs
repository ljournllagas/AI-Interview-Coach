using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using Microsoft.Extensions.Options;

namespace InterviewCoach.Infrastructure.Coding;

public sealed class ProcessCodeExecutionRunner : ICodeExecutionRunner
{
    private readonly CodingRunnerOptions _options;
    private readonly Func<string, CatalogEntry?> _catalogResolver;
    private readonly ConcurrentDictionary<string, string> _toolCapabilities = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, bool> _validatedHarnesses = new(StringComparer.Ordinal);

    public ProcessCodeExecutionRunner(IOptions<CodingRunnerOptions> options)
        : this(options, CodingChallengeCatalog.Find)
    {
    }

    public ProcessCodeExecutionRunner(
        IOptions<CodingRunnerOptions> options,
        Func<string, CatalogEntry?> catalogResolver)
    {
        _options = options.Value;
        _catalogResolver = catalogResolver;
    }

    public async Task<CodeExecutionResult> RunAsync(
        CodeExecutionRequest request,
        CancellationToken cancellationToken)
    {
        var entry = _catalogResolver(request.ChallengeKey)
            ?? throw new CodeRunnerUnavailableException("Coding challenge is not available.");

        var toolSignature = await EnsureToolAsync(entry.Challenge.Language, cancellationToken);
        await EnsureHarnessAsync(entry, toolSignature, cancellationToken);
        var result = await ExecuteAsync(entry, request.Code, _options.TimeoutSeconds, cancellationToken);
        return result.Status == CodeExecutionStatus.Failed
            ? result with { Examples = await RunExamplesAsync(entry, request.Code, cancellationToken) }
            : result;
    }

    // A second process, so that code cannot return the hidden inputs that it kept in memory.
    private async Task<IReadOnlyList<CodeExampleResult>> RunExamplesAsync(
        CatalogEntry entry,
        string code,
        CancellationToken cancellationToken)
    {
        if (CodingLearningCatalog.Find(entry.Challenge.Key) is not { } learning)
        {
            return [];
        }

        var (source, testNames) = CodingExampleHarness.Build(entry, learning.Examples);
        CodeExecutionResult result;
        try
        {
            var examples = entry with { Harness = entry.Harness with { TestNames = testNames, Source = source } };
            result = await ExecuteAsync(examples, code, _options.TimeoutSeconds, cancellationToken);
        }
        catch (Exception error) when (error is CodeRunnerUnavailableException or IOException or UnauthorizedAccessException)
        {
            return [];
        }

        // Tests is empty after a timeout or a crash, so the zip is empty too.
        return learning.Examples
            .Zip(result.Tests, (example, test) => new CodeExampleResult(
                example.Input,
                example.Output,
                test.Passed ? example.Output : test.Message,
                test.Passed))
            .ToList();
    }

    internal Task<CodeExecutionResult> RunHarnessForTestAsync(
        CatalogEntry entry,
        string harnessSource,
        IReadOnlyList<string> testNames,
        string code,
        CancellationToken cancellationToken)
    {
        var synthetic = new CatalogEntry(
            entry.Challenge,
            new CodingChallengeHarness(
                entry.Harness.FileName,
                entry.Harness.EntryPoint,
                testNames,
                harnessSource,
                ReferenceSolution: code));
        return ExecuteAsync(synthetic, code, _options.TimeoutSeconds, cancellationToken);
    }

    private async Task<string> EnsureToolAsync(string language, CancellationToken cancellationToken)
    {
        if (language == "csharp")
        {
            var dotnet = ResolveExecutable(_options.DotnetExecutable);
            if (dotnet is null)
            {
                throw new CodeRunnerUnavailableException("The code runner tools are unavailable.");
            }

            var key = ToolCacheKey("dotnet", dotnet);
            if (!_toolCapabilities.TryGetValue(key, out var version))
            {
                var output = await ProbeAsync(dotnet, ["--list-sdks"], cancellationToken);
                if (!CodingDiagnostics.IsSupportedDotnetSdk(output))
                {
                    throw new CodeRunnerUnavailableException("A supported .NET SDK is unavailable.");
                }

                version = $"dotnet:10:{output.Trim().GetHashCode(StringComparison.Ordinal)}";
                _toolCapabilities[key] = version;
            }

            return version;
        }

        var python = ResolveExecutable(_options.PythonExecutable);
        if (python is null)
        {
            throw new CodeRunnerUnavailableException("The code runner tools are unavailable.");
        }

        var pythonKey = ToolCacheKey("python", python);
        if (!_toolCapabilities.TryGetValue(pythonKey, out var pythonVersion))
        {
            var output = await ProbeAsync(python, ["--version"], cancellationToken);
            if (!CodingDiagnostics.IsSupportedPythonVersion(output))
            {
                throw new CodeRunnerUnavailableException("Python 3.11 or newer is unavailable.");
            }

            pythonVersion = $"python:3.11+:{output.Trim().GetHashCode(StringComparison.Ordinal)}";
            _toolCapabilities[pythonKey] = pythonVersion;
        }

        return pythonVersion;
    }

    private static string ToolCacheKey(string kind, string path)
    {
        var info = new FileInfo(path);
        return $"{kind}:{path}:{info.Length}:{info.LastWriteTimeUtc.Ticks}";
    }

    private async Task<string> ProbeAsync(string executable, string[] args, CancellationToken cancellationToken)
    {
        var probeDir = Path.Combine(Path.GetTempPath(), $"interviewcoach-probe-{Guid.NewGuid():N}");
        Directory.CreateDirectory(probeDir);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(CodingRunnerOptions.ProbeTimeoutSeconds));
        try
        {
            var result = await RunProcessAsync(executable, args, probeDir, timeout.Token, cancellationToken);
            return result.TimedOut ? string.Empty : result.StandardOutput + "\n" + result.StandardError;
        }
        catch (CodeRunnerUnavailableException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            throw new CodeRunnerUnavailableException("The code runner tools are unavailable.", error);
        }
        finally
        {
            try
            {
                Directory.Delete(probeDir, recursive: true);
            }
            catch (IOException)
            {
                // Best effort cleanup.
            }
            catch (UnauthorizedAccessException)
            {
                // Best effort cleanup.
            }
        }
    }

    private async Task EnsureHarnessAsync(
        CatalogEntry entry,
        string toolSignature,
        CancellationToken cancellationToken)
    {
        var cacheKey = $"{entry.Challenge.Key}:{entry.Challenge.Language}:{toolSignature}:{entry.Harness.Source.Length}:{entry.Harness.ReferenceSolution.Length}";
        if (_validatedHarnesses.TryGetValue(cacheKey, out var valid) && valid)
        {
            return;
        }

        var validationSeconds = _options.PreflightTimeoutSeconds;
        var result = await ExecuteAsync(entry, entry.Harness.ReferenceSolution, validationSeconds, cancellationToken);
        if (result.Status != CodeExecutionStatus.Passed)
        {
            throw new CodeRunnerUnavailableException("The coding harness could not be validated.");
        }

        _validatedHarnesses[cacheKey] = true;
    }

    private async Task<CodeExecutionResult> ExecuteAsync(
        CatalogEntry entry,
        string code,
        int timeoutSeconds,
        CancellationToken cancellationToken)
    {
        var harness = entry.Harness;
        var totalTests = harness.TestNames.Count;
        var tempDir = Path.Combine(Path.GetTempPath(), $"interviewcoach-coding-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        try
        {
            var expectedTests = harness.TestNames.ToList();
            ProcessOutput buildOrCompile;
            string? executable;
            string[] runArguments;
            if (entry.Challenge.Language == "csharp")
            {
                File.WriteAllText(
                    Path.Combine(tempDir, "global.json"),
                    """{"sdk":{"version":"10.0.100","rollForward":"latestFeature"}}""");
                File.WriteAllText(
                    Path.Combine(tempDir, "Runner.csproj"),
                    """
                    <Project Sdk="Microsoft.NET.Sdk">
                      <PropertyGroup>
                        <OutputType>Exe</OutputType>
                        <TargetFramework>net10.0</TargetFramework>
                        <ImplicitUsings>enable</ImplicitUsings>
                        <Nullable>enable</Nullable>
                        <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
                      </PropertyGroup>
                    </Project>
                    """);
                File.WriteAllText(Path.Combine(tempDir, "Solution.cs"), code);
                File.WriteAllText(Path.Combine(tempDir, harness.FileName), harness.Source);
                var dotnet = ResolveExecutable(_options.DotnetExecutable)
                    ?? throw new CodeRunnerUnavailableException("The code runner tools are unavailable.");
                buildOrCompile = await RunProcessAsync(
                    dotnet,
                    ["build", "Runner.csproj", "--nologo", "-v:q"],
                    tempDir,
                    timeout.Token,
                    cancellationToken);
                if (buildOrCompile.TimedOut)
                {
                    return TimeoutResult(totalTests);
                }

                if (buildOrCompile.ExitCode != 0)
                {
                    var combined = buildOrCompile.StandardOutput + "\n" + buildOrCompile.StandardError;
                    if (CodingDiagnostics.ClassifyBuildFailure(combined) == BuildFailureKind.Infrastructure)
                    {
                        throw new CodeRunnerUnavailableException("The code runner build environment is unavailable.");
                    }

                    return CompileErrorResult(
                        totalTests,
                        CodingDiagnostics.SanitizeBuildError(
                            combined,
                            tempDir,
                            "Solution.cs",
                            harness.FileName));
                }

                var dll = Path.Combine(tempDir, "bin", "Debug", "net10.0", "Runner.dll");
                if (!File.Exists(dll))
                {
                    throw new CodeRunnerUnavailableException("The compiled runner output is missing.");
                }

                executable = dotnet;
                var csharpNonce = Guid.NewGuid().ToString("N");
                var csharpResultPath = Path.Combine(tempDir, "result.json");
                runArguments = [dll, csharpNonce, csharpResultPath];
                return await RunHarnessAsync(
                    entry,
                    executable,
                    runArguments,
                    tempDir,
                    csharpResultPath,
                    csharpNonce,
                    timeout.Token,
                    cancellationToken);
            }

            File.WriteAllText(Path.Combine(tempDir, "solution.py"), code);
            File.WriteAllText(Path.Combine(tempDir, harness.FileName), harness.Source);
            var python = ResolveExecutable(_options.PythonExecutable)
                ?? throw new CodeRunnerUnavailableException("The code runner tools are unavailable.");
            buildOrCompile = await RunProcessAsync(
                python,
                ["-m", "py_compile", "solution.py"],
                tempDir,
                timeout.Token,
                cancellationToken);
            if (buildOrCompile.TimedOut)
            {
                return TimeoutResult(totalTests);
            }

            if (buildOrCompile.ExitCode != 0)
            {
                var error = buildOrCompile.StandardOutput + "\n" + buildOrCompile.StandardError;
                if (!error.Contains("SyntaxError", StringComparison.Ordinal) &&
                    !error.Contains("IndentationError", StringComparison.Ordinal) &&
                    !error.Contains("TabError", StringComparison.Ordinal))
                {
                    throw new CodeRunnerUnavailableException("The Python toolchain is unavailable.");
                }

                return CompileErrorResult(
                    totalTests,
                    CodingDiagnostics.SanitizePythonCompileError(error, tempDir));
            }

            var pythonNonce = Guid.NewGuid().ToString("N");
            var pythonResultPath = Path.Combine(tempDir, "result.json");
            return await RunHarnessAsync(
                entry,
                python,
                [harness.FileName, pythonNonce, pythonResultPath],
                tempDir,
                pythonResultPath,
                pythonNonce,
                timeout.Token,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return TimeoutResult(totalTests);
        }
        catch (CodeRunnerUnavailableException)
        {
            throw;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            throw new CodeRunnerUnavailableException("The code runner failed to execute.", error);
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, recursive: true);
                }
            }
            catch (IOException)
            {
                // Temp cleanup is best effort after process termination.
            }
            catch (UnauthorizedAccessException)
            {
                // Temp cleanup is best effort after process termination.
            }
        }
    }

    private async Task<CodeExecutionResult> RunHarnessAsync(
        CatalogEntry entry,
        string executable,
        string[] args,
        string tempDir,
        string resultPath,
        string nonce,
        CancellationToken timeoutToken,
        CancellationToken requestToken)
    {
        var harness = entry.Harness;
        var totalTests = harness.TestNames.Count;
        ProcessOutput output;
        try
        {
            output = await RunProcessAsync(executable, args, tempDir, timeoutToken, requestToken);
        }
        catch (OperationCanceledException) when (requestToken.IsCancellationRequested)
        {
            throw;
        }

        if (output.TimedOut)
        {
            return TimeoutResult(totalTests);
        }

        if (!File.Exists(resultPath))
        {
            return RuntimeErrorResult(
                totalTests,
                CodingDiagnostics.SanitizeRuntimeError(
                    output.StandardError + "\n" + output.StandardOutput,
                    tempDir,
                    harness.FileName));
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(await File.ReadAllTextAsync(resultPath, requestToken));
        }
        catch (Exception error) when (error is JsonException or IOException)
        {
            return RuntimeErrorResult(totalTests, "The test harness did not produce a valid result.");
        }

        using (document)
        {
            if (!TryReadTests(document.RootElement, nonce, harness.TestNames, out var tests, out var passed))
            {
                return RuntimeErrorResult(totalTests, "The test harness result could not be verified.");
            }

            if (passed && output.ExitCode != 0)
            {
                return RuntimeErrorResult(totalTests, "The test harness exited unexpectedly.");
            }

            if (passed)
            {
                return new CodeExecutionResult(
                    CodeExecutionStatus.Passed,
                    totalTests,
                    totalTests,
                    tests,
                    null,
                    null,
                    false);
            }

            if (output.ExitCode is not (0 or 1))
            {
                return RuntimeErrorResult(totalTests, "The test harness exited unexpectedly.");
            }

            return new CodeExecutionResult(
                CodeExecutionStatus.Failed,
                tests.Count(item => item.Passed),
                totalTests,
                tests,
                null,
                null,
                false);
        }
    }

    private static bool TryReadTests(
        JsonElement root,
        string nonce,
        IReadOnlyList<string> expectedNames,
        out IReadOnlyList<CodeTestResult> results,
        out bool allPassed)
    {
        results = [];
        allPassed = false;
        if (root.ValueKind != JsonValueKind.Object
            || expectedNames.Count > 20
            || !root.TryGetProperty("nonce", out var nonceElement)
            || nonceElement.ValueKind != JsonValueKind.String
            || nonceElement.GetString() != nonce
            || !root.TryGetProperty("expected", out var expectedElement)
            || expectedElement.ValueKind != JsonValueKind.Number
            || !expectedElement.TryGetInt32(out var expected)
            || expected != expectedNames.Count
            || !root.TryGetProperty("tests", out var testsElement)
            || testsElement.ValueKind != JsonValueKind.Array
            || testsElement.GetArrayLength() != expectedNames.Count)
        {
            return false;
        }

        var parsed = new List<CodeTestResult>();
        var index = 0;
        var passedCount = 0;
        foreach (var item in testsElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !item.TryGetProperty("name", out var nameElement)
                || nameElement.ValueKind != JsonValueKind.String
                || nameElement.GetString() != expectedNames[index]
                || !item.TryGetProperty("passed", out var passedElement)
                || passedElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
                || !item.TryGetProperty("message", out var messageElement)
                || messageElement.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var passed = passedElement.GetBoolean();
            var message = messageElement.GetString() ?? string.Empty;
            if (passed && message.Length != 0)
            {
                return false;
            }

            if (!passed && string.IsNullOrWhiteSpace(message))
            {
                return false;
            }

            if (passed)
            {
                passedCount++;
            }

            parsed.Add(new CodeTestResult(
                expectedNames[index],
                passed,
                passed ? string.Empty : CodingDiagnostics.TruncateMessage(message)));
            index++;
        }

        results = parsed;
        allPassed = passedCount == expectedNames.Count;
        return true;
    }

    private static CodeExecutionResult CompileErrorResult(int totalTests, string error) =>
        new(
            CodeExecutionStatus.CompileError,
            0,
            totalTests,
            [],
            CodingDiagnostics.TruncateSurrogateSafe(error, CodingDiagnostics.MaxErrorCharacters),
            null,
            false);

    private static CodeExecutionResult RuntimeErrorResult(int totalTests, string error) =>
        new(
            CodeExecutionStatus.RuntimeError,
            0,
            totalTests,
            [],
            null,
            CodingDiagnostics.TruncateSurrogateSafe(error, CodingDiagnostics.MaxErrorCharacters),
            false);

    private static CodeExecutionResult TimeoutResult(int totalTests) =>
        new(CodeExecutionStatus.Timeout, 0, totalTests, [], null, null, true);

    private async Task<ProcessOutput> RunProcessAsync(
        string executable,
        string[] args,
        string workingDirectory,
        CancellationToken timeoutToken,
        CancellationToken requestToken)
    {
        using var process = new Process();
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
        };
        foreach (var arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        startInfo.Environment.Clear();
        var home = workingDirectory;
        startInfo.Environment["PATH"] = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        if (OperatingSystem.IsWindows())
        {
            foreach (var key in new[]
                     {
                         "SystemRoot", "SystemDrive", "windir", "ProgramFiles", "ProgramFiles(x86)",
                         "ProgramData", "CommonProgramFiles", "APPDATA", "LOCALAPPDATA", "USERNAME",
                         "COMPUTERNAME", "NUMBER_OF_PROCESSORS", "PROCESSOR_ARCHITECTURE", "OS",
                     })
            {
                var value = Environment.GetEnvironmentVariable(key);
                if (!string.IsNullOrEmpty(value))
                {
                    startInfo.Environment[key] = value;
                }
            }
        }

        if (OperatingSystem.IsWindows())
        {
            startInfo.Environment["USERPROFILE"] = home;
        }
        else
        {
            startInfo.Environment["HOME"] = home;
        }

        startInfo.Environment["TEMP"] = workingDirectory;
        startInfo.Environment["TMP"] = workingDirectory;
        startInfo.Environment["TMPDIR"] = workingDirectory;
        startInfo.Environment["LANG"] = "C.UTF-8";
        startInfo.Environment["DOTNET_CLI_HOME"] = home;
        startInfo.Environment["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1";
        startInfo.Environment["DOTNET_NOLOGO"] = "1";
        startInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        startInfo.Environment["PYTHONUTF8"] = "1";
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";
        if (Environment.GetEnvironmentVariable("DOTNET_ROOT") is { Length: > 0 } dotnetRoot)
        {
            startInfo.Environment["DOTNET_ROOT"] = dotnetRoot;
        }

        process.StartInfo = startInfo;
        try
        {
            if (!process.Start())
            {
                throw new CodeRunnerUnavailableException("The code runner could not start.");
            }
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            throw new CodeRunnerUnavailableException("The code runner could not start.", error);
        }

        process.StandardInput.Close();
        var stdoutTask = ReadBoundedAsync(process.StandardOutput.BaseStream);
        var stderrTask = ReadBoundedAsync(process.StandardError.BaseStream);
        try
        {
            await process.WaitForExitAsync(timeoutToken);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch (InvalidOperationException)
            {
                // Process already exited.
            }
            catch (TimeoutException)
            {
                // Best effort wait after tree kill.
            }

            try
            {
                await Task.WhenAll(stdoutTask, stderrTask).WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch (TimeoutException)
            {
                // A detached child may still hold pipes; do not hang past the timeout.
            }

            if (requestToken.IsCancellationRequested)
            {
                throw;
            }

            return new ProcessOutput(-1, string.Empty, string.Empty, true);
        }

        try
        {
            var stdout = await stdoutTask.WaitAsync(TimeSpan.FromSeconds(2));
            var stderr = await stderrTask.WaitAsync(TimeSpan.FromSeconds(2));
            return new ProcessOutput(process.ExitCode, stdout, stderr, false);
        }
        catch (TimeoutException)
        {
            return new ProcessOutput(-1, string.Empty, string.Empty, true);
        }
    }

    private static async Task<string> ReadBoundedAsync(Stream stream)
    {
        var buffer = new byte[4096];
        using var retained = new MemoryStream();
        while (true)
        {
            var read = await stream.ReadAsync(buffer);
            if (read == 0)
            {
                break;
            }

            var remaining = CodingDiagnostics.MaxOutputBytes - (int)retained.Length;
            if (remaining > 0)
            {
                retained.Write(buffer, 0, Math.Min(read, remaining));
            }
        }

        return CodingDiagnostics.DecodeBounded(retained.ToArray());
    }

    private static string? ResolveExecutable(string configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return null;
        }

        if (Path.IsPathRooted(configured))
        {
            return File.Exists(configured) ? Path.GetFullPath(configured) : null;
        }

        if (configured.Contains(Path.DirectorySeparatorChar) || configured.Contains(Path.AltDirectorySeparatorChar))
        {
            var full = Path.GetFullPath(configured);
            return File.Exists(full) ? full : null;
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        var extensions = OperatingSystem.IsWindows()
            ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE;.CMD;.BAT").Split(';', StringSplitOptions.RemoveEmptyEntries)
            : [string.Empty];
        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var extension in extensions.Prepend(string.Empty).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var candidate = Path.Combine(directory, configured + extension);
                if (File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }
        }

        return null;
    }

    private sealed record ProcessOutput(int ExitCode, string StandardOutput, string StandardError, bool TimedOut);
}
