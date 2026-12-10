# Verify a saved Logix project

Start with the generated [ConveyorDemo.L5X](../examples/ConveyorDemo.L5X). It is a
full saved export with program-local tags and two ladder rungs. Both checks use
saved logic and run without the Logix SDK or a controller.

## Check the Windows CLI

From a checkout, or from a Windows package containing the script, run the
diagnostic with Python 3 on Windows. Point it at the executable you will use and
choose a new evidence directory. The example uses a portable build.

```powershell
$cli = (Resolve-Path .\artifacts\app\Cli\Rockwell.EngineeringCli.exe).Path
python -B .\scripts\verify_logix_quickstart.py --cli $cli --evidence .\quickstart-evidence
```

For the installed standalone middleware, use
`%LOCALAPPDATA%\RockwellEngineering\middleware\cli\Rockwell.EngineeringCli.exe`
instead. The diagnostic creates a generated source copy, registers it in a new
CLI workspace, finds a program-scoped reference and reads the matching saved
rung directly. It also checks that looking for the tag at controller scope
returns `reference_tag_missing`. Read `quickstart.json` for the CLI version and
hash, source hash, rung text and job receipts. On failure, inspect the retained
request and response files in the new directory. The CLI keeps its normal
workspace and job records under the user's local application data.

## Check a connected chat

For the chat check, use a loaded Rockwell MCP plugin with a configured service
route. The portable ZIP supplies the CLI check. To set up the chat route, follow
the [Codex integration guide](CODEX_INTEGRATION.md). Ask the chat to perform the
same inspection and supply the absolute path to the generated L5X.

> Using the Rockwell MCP tools, find where the program-local tag RunPermissive is
> used in the supplied ConveyorDemo.L5X. Report the controller, saved SHA-256,
> program, routine, rung number and exact ladder text. Read the exact saved rung
> to verify the reference.

The expected result is controller `ConveyorDemo`, program `MainProgram`, routine
`MainRoutine`, rung `0`:

```text
XIC(RunPermissive)[XIC(AutoMode),XIC(ManualRequest)]XIO(Faulted)OTE(MotorCommand);
```

Compare the reported fingerprint with
`Get-FileHash -LiteralPath .\examples\ConveyorDemo.L5X -Algorithm SHA256`.
The normal tool sequence discovers the current extension generation, registers
the supplied export, finds the tag with `studio_tag_references`, and reads the
returned routine with `studio_ladder_preview` using the same project ID and hash.
Set `includeDrawings` to `false` for a text-only page. Check the chat's tool
activity to confirm it actually used the tools.

The CLI result covers standalone worker execution. The chat check covers the
connection and actual tool dispatch in that chat. For connection failures, see
[Codex connection readiness](READINESS.md). For how to verify an edited artifact,
see the [saved-copy workflow](ENGINEERING_MIDDLEWARE.md#review-and-publish-a-saved-l5x-copy).

The known-answer prompt and installed-tool diagnostic pattern were adapted from
Sergio Gallegos's [logix-project-mcp quick start](https://github.com/sergiogallegos/logix-project-mcp/blob/bf8f19e912a9f28274a6704f0db5438b13789e81/README.md#quick-start)
and [doctor](https://github.com/sergiogallegos/logix-project-mcp/blob/bf8f19e912a9f28274a6704f0db5438b13789e81/src/logix_project_mcp/doctor.py).
