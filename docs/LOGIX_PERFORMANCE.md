# Measure saved Logix inspection

The Windows integration runner can measure full-export comparison and logic
trace through the installed Rockwell Engineering CLI. It generates the same
pair of synthetic controllers used by the full-controller regression tests.
Each has 50 programs, 14,500 ladder rungs, and about 500,000 XML elements,
mostly populated members in decorated UDT arrays.

From the repository root, use the .NET 8 SDK and the CLI executable you want to
measure. The evidence directory must be new.

```powershell
$cli = Join-Path $env:LOCALAPPDATA 'RockwellEngineering\middleware\cli\Rockwell.EngineeringCli.exe'
dotnet run -c Release --project tests/Studio5000.Integration -- --benchmark-logix $cli .local/logix-benchmark 3
```

For the portable application, point `$cli` at
`artifacts/app/Cli/Rockwell.EngineeringCli.exe` inside the extracted package.
The run registers the generated pair in its own CLI workspace. Three samples
are captured by default. Pass a number from 1 to 8 to change repetition count.

The runner times these calls:

| Call | Evidence checked |
| --- | --- |
| Register each generated export | The managed snapshot and the exact saved file have matching SHA-256 values. |
| Compare both pages of `P003_Mode.Main` | Both project hashes match, and the two changes appear on distinct one-row pages. |
| Trace `P003_Mode.Requested` at depth 1 | The SHA-256 and program scope match, and the trace finds the read on rung 4 and the dependency on `P003_Mode.Enabled`. |

`benchmark.json` records the individual wall-clock timings, CLI fingerprint,
input sizes and hashes, host information, and job receipts. Each sample includes
CLI launch, worker startup, the operation and confirmed worker cleanup. Compare
results on the same host and storage with the same CLI build. The OS file cache
may be warm. The benchmark exercises saved-file operations and leaves the
generated input bytes intact. Its timings cover the standalone CLI path.

The runner keeps its request and response files in the evidence directory.
The CLI also keeps its normal generated workspace and job receipts under the
user's local application data. Treat both locations as working data.

## Example run

Rockwell Engineering CLI 2.9.0 on Windows x64 build 26200 processed two generated
36.65 MB exports with 499,935 elements each. Registration took 1.78–1.89 seconds
per file. Across three passes, comparison took 2.58–2.82 seconds per page and
the depth-one trace took 2.13–2.28 seconds per call. All eleven jobs confirmed
worker cleanup. These ranges are observations from one host.

On the same generated pair, matched Release builds of CLI 2.9.0 and 2.9.1
showed the following medians over three samples per operation:

| Operation | 2.9.0 | 2.9.1 |
| --- | ---: | ---: |
| Compare first page | 2.99 s | 2.55 s |
| Compare next page | 3.02 s | 2.62 s |
| Logic trace | 2.37 s | 1.98 s |

CLI 2.9.1 enforces the XML limits during loading instead of scanning each
document before loading it. The two runs returned matching pages and traces,
including the same XPath selectors and source fingerprints.

A separate run alternated CLI 2.9.1 and 2.9.2 eight times each against the same
registered export and request. Median trace time fell from 2.93 s to 2.61 s
(11% lower). All 16 trace payloads matched. The 2.9.2 trace reuses parsed syntax
for repeated short rungs and reduces temporary objects during dependency
selection. The speedup depends on the rung text and requested trace.

In a separate CLI 2.10.0 check on the same export, four individual trace calls
in one worker took a median of 6.19 s. The same four queries through
`studio_logic_trace_batch` took 2.47 s across three paired runs. Both paths
returned identical ordered results with the same paging. See the
[batch trace workflow](DIAGNOSTICS.md#trace-several-tags-in-one-scan).

Sergio Gallegos's repeatable saved-project measurements inspired this benchmark.
The workloads and timings are specific to RockwellMCPServer.
[Upstream performance report](https://github.com/sergiogallegos/logix-project-mcp/blob/bf8f19e912a9f28274a6704f0db5438b13789e81/docs/performance.md)
