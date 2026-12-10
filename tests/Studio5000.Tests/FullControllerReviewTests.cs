using Studio5000.Core;
using Xunit;

namespace Studio5000.Tests;

public sealed class FullControllerReviewTests
{
    [Fact]
    public async Task FullDecoratedExportSupportsFilteredComparisonAndLocalTrace()
    {
        var root = Path.Combine(Path.GetTempPath(), "rockwell-full-controller-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var service = new ProjectService(new() { StateDirectory = Path.Combine(root, "state"), AllowedRoots = [root] });
            var leftFile = Path.Combine(root, "baseline.L5X");
            var rightFile = Path.Combine(root, "reviewed.L5X");
            FullControllerFixture.Write(leftFile, false);
            FullControllerFixture.Write(rightFile, true);
            var left = await service.RegisterAsync(leftFile);
            var right = await service.RegisterAsync(rightFile);
            var request = new ProjectCompareRequest(left.Id, left.CurrentSha256, right.Id, right.CurrentSha256, "P003_Mode", Limit: 1);
            var errorCompare = Record.Exception(() =>
            {
                var report = service.CompareProjects(request);
                Assert.Equal(2, report.FilteredChanges);
                Assert.Single(report.Differences);
                var next = service.CompareProjects(request with { Offset = 1 });
                Assert.NotEqual(report.Differences[0].Path, Assert.Single(next.Differences).Path);
                var scope = request with { Query = null, ProgramName = "P003_Mode", RoutineName = "Main" };
                Assert.Equal(2, service.CompareProjects(scope).TotalChanges);
                var routine = Assert.Single(service.CompareRoutines(scope).Routines);
                Assert.Equal(2, service.CompareLadder(new(left.Id, left.CurrentSha256, right.Id, right.CurrentSha256,
                    routine.LeftXPath, routine.RightXPath, ChangesOnly: true)).Total);
            });
            var errorTrace = Record.Exception(() =>
            {
                var trace = service.TraceLogic(right.Id, new(right.CurrentSha256, "Requested", "P003_Mode", Depth: 1));
                Assert.Equal("Program:P003_Mode.Requested", trace.Root);
                Assert.Contains(trace.Dependencies, d => d.From == trace.Root && d.To == "Program:P003_Mode.Enabled");
                Assert.Contains(trace.Usages, u => u.Symbol == trace.Root && u.Instruction == "XIC" && u.Role == "read");
            });
            Assert.True(errorCompare is null && errorTrace is null, $"Compare: {errorCompare?.Message}\nTrace: {errorTrace?.Message}");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

}
