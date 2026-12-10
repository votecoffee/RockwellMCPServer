using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Studio5000.Core;
using Studio5000.Tests;

internal static class LogixInspectionBenchmark
{
    private const string ProgramName = "P003_Mode";
    private const string RoutineName = "Main";
    private const string TagName = "Requested";

    public static async Task RunAsync(string[] args)
    {
        var repetitions = 3;
        if (args.Length is < 2 or > 3 ||
            (args.Length == 3 && !int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out repetitions)) ||
            repetitions is < 1 or > 8)
            throw new ArgumentException("Use --benchmark-logix <CLI executable> <new evidence directory> [repetitions 1..8].");
        var cli = Path.GetFullPath(args[0]);
        var evidence = Path.GetFullPath(args[1]);
        if (!OperatingSystem.IsWindows() || !File.Exists(cli) ||
            !Path.GetFileName(cli).Equals("Rockwell.EngineeringCli.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select an existing Rockwell.EngineeringCli.exe on Windows.");
        ProjectService.RejectLinks(cli);
        ProjectService.RejectLinks(evidence);
        if (Directory.Exists(evidence) || File.Exists(evidence))
            throw new IOException("Choose a new evidence directory.");
        Directory.CreateDirectory(evidence);

        var workspace = "inspection-benchmark-" + Guid.NewGuid().ToString("N");
        var cliHash = Hash(cli);
        var leftFile = Path.Combine(evidence, "baseline.L5X");
        var rightFile = Path.Combine(evidence, "candidate.L5X");
        FullControllerFixture.Write(leftFile, modified: false);
        FullControllerFixture.Write(rightFile, modified: true);
        var leftHash = Hash(leftFile);
        var rightHash = Hash(rightFile);
        var observations = new List<Observation>();

        async Task<T> CallAsync<T>(string label, int sample, string operation, object arguments)
        {
            var stem = Path.Combine(evidence, $"{label}-{sample:D2}");
            var request = stem + "-request.json";
            WriteNew(request, new { workspace, allowNative = false, operation, arguments });
            var reply = await InvokeCliAsync(cli, request, stem);
            var step = reply.Payload.Result.GetProperty("steps").EnumerateArray().Single();
            if (step.GetProperty("operation").GetString() != operation)
                throw new InvalidDataException($"{label} returned a different operation.");
            observations.Add(new(label, sample, reply.ElapsedMs, reply.Payload.Version, reply.Payload.Receipt));
            return step.GetProperty("value").Deserialize<T>(ProjectService.Json)
                ?? throw new InvalidDataException($"{label} returned no result.");
        }

        var left = await CallAsync<ProjectInfo>("register-baseline", 0, "studio_register_project", new { request = new { path = leftFile } });
        var right = await CallAsync<ProjectInfo>("register-candidate", 0, "studio_register_project", new { request = new { path = rightFile } });
        if (left.SourceSha256 != leftHash || left.CurrentSha256 != leftHash ||
            right.SourceSha256 != rightHash || right.CurrentSha256 != rightHash || left.Id == right.Id)
            throw new InvalidDataException("Registered snapshots did not match the generated pair.");

        var request = new ProjectCompareRequest(left.Id, leftHash, right.Id, rightHash,
            Limit: 1, ProgramName: ProgramName, RoutineName: RoutineName);
        var traceRequest = new LogicTraceRequest(rightHash, TagName, ProgramName, Depth: 1);
        for (var sample = 1; sample <= repetitions; sample++)
        {
            var first = await CallAsync<ProjectComparisonReport>("compare-first-page", sample, "studio_compare_projects", new { request });
            var second = await CallAsync<ProjectComparisonReport>("compare-next-page", sample, "studio_compare_projects",
                new { request = request with { Offset = 1 } });
            if (!Matches(first, 0) || !Matches(second, 1) || first.Differences[0].Path == second.Differences[0].Path)
                throw new InvalidDataException("Scoped comparison did not return both expected changes on separate pages.");

            var trace = await CallAsync<LogicTraceReport>("trace", sample, "studio_logic_trace", new { projectId = right.Id, request = traceRequest });
            if (trace.ProjectId != right.Id || trace.ProjectSha256 != rightHash || trace.Limited ||
                trace.Root != $"Program:{ProgramName}.{TagName}" ||
                !trace.Dependencies.Any(d => d.From == trace.Root && d.To == $"Program:{ProgramName}.Enabled") ||
                !trace.Usages.Any(u => u.Symbol == trace.Root && u.Instruction == "XIC" && u.Role == "read" && u.RungIndex == 4))
                throw new InvalidDataException("Trace did not resolve the expected program-local read and dependency.");
        }
        bool Matches(ProjectComparisonReport page, int offset) =>
            page.Left.CurrentSha256 == leftHash && page.Right.CurrentSha256 == rightHash &&
            page.TotalChanges == 2 && page.FilteredChanges == 2 && page.Offset == offset && page.Differences.Length == 1;

        if (Hash(cli) != cliHash || Hash(leftFile) != leftHash || Hash(rightFile) != rightHash ||
            observations.Select(o => o.CliVersion).Distinct().Count() != 1)
            throw new InvalidDataException("CLI identity or a generated source changed during measurement.");

        var report = Path.Combine(evidence, "benchmark.json");
        WriteNew(report, new
        {
            schemaVersion = 1, workspace, cli, cliSha256 = cliHash, cliVersion = observations[0].CliVersion,
            host = new { os = RuntimeInformation.OSDescription, architecture = RuntimeInformation.ProcessArchitecture.ToString(), processors = Environment.ProcessorCount },
            baseline = new { bytes = new FileInfo(leftFile).Length, sha256 = leftHash },
            candidate = new { bytes = new FileInfo(rightFile).Length, sha256 = rightHash },
            program = ProgramName, routine = RoutineName, tag = TagName, repetitions,
            observations, sourcesPreserved = true
        });
        Console.WriteLine(report);
    }

    private static async Task<(CliReply Payload, double ElapsedMs)> InvokeCliAsync(string cli, string request, string evidenceStem)
    {
        var start = new ProcessStartInfo(cli)
        {
            CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[] { "run", "--request", request, "--timeout-seconds", "30", "--cancel-on-stdin-eof" })
            start.ArgumentList.Add(argument);
        var timer = Stopwatch.StartNew();
        using var process = Process.Start(start) ?? throw new IOException("Could not launch the selected CLI.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        try { await process.WaitForExitAsync(deadline.Token); }
        catch (OperationCanceledException)
        {
            process.StandardInput.Close();
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }
        var output = await stdout;
        var elapsed = timer.Elapsed.TotalMilliseconds;
        WriteNewText(evidenceStem + "-response.json", output);
        if (await stderr is { Length: > 0 } detail) WriteNewText(evidenceStem + "-stderr.txt", detail);
        var reply = JsonSerializer.Deserialize<CliReply>(output, ProjectService.Json);
        if (deadline.IsCancellationRequested || process.ExitCode != 0 || reply is not { ExitCode: 0, Cleanup: "confirmed" })
            throw new InvalidDataException($"CLI did not complete cleanly. See {evidenceStem}-response.json.");
        return (reply, elapsed);
    }

    private static string Hash(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
    }

    private static void WriteNew(string path, object value)
    {
        using var file = new FileStream(path, FileMode.CreateNew);
        JsonSerializer.Serialize(file, value, new JsonSerializerOptions(ProjectService.Json) { WriteIndented = true });
    }

    private static void WriteNewText(string path, string value)
    {
        using var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew));
        writer.Write(value);
    }

    private sealed record CliReply(string Version, int ExitCode, string Cleanup, string Receipt, JsonElement Result);
    private sealed record Observation(string Operation, int Sample, double ElapsedMilliseconds, string CliVersion, string Receipt);
}
