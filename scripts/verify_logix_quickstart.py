"""Check a Rockwell Engineering CLI installation with the generated ConveyorDemo."""

import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
from uuid import uuid4


CONTROLLER = "ConveyorDemo"
PROGRAM = "MainProgram"
ROUTINE = "MainRoutine"
TAG = "RunPermissive"
RUNG_TEXT = "XIC(RunPermissive)[XIC(AutoMode),XIC(ManualRequest)]XIO(Faulted)OTE(MotorCommand);"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def verify(cli, evidence):
    fixture = Path(__file__).resolve().parents[1] / "examples" / "ConveyorDemo.L5X"
    original = fixture.read_bytes()
    source_hash = hashlib.sha256(original).hexdigest()
    cli_hash = sha256(cli)
    evidence.mkdir()
    source = evidence / fixture.name
    source.write_bytes(original)
    workspace = "quickstart-" + uuid4().hex
    receipts = {}
    versions = set()

    def call(label, arguments, expected_error=None):
        command = subprocess.run([str(cli), *arguments], capture_output=True, encoding="utf-8",
                                 errors="replace", timeout=45, creationflags=subprocess.CREATE_NO_WINDOW)
        # Preserve the first failing response too, including host or launch failures.
        (evidence / f"{label}.stdout.json").write_text(command.stdout, encoding="utf-8")
        if command.stderr:
            (evidence / f"{label}.stderr.txt").write_text(command.stderr, encoding="utf-8")
        result = json.loads(command.stdout)
        versions.add(result["version"])
        if result.get("receipt"):
            receipts[label] = result["receipt"]
        require(result.get("cleanup") == "confirmed", f"{label}: worker cleanup was not confirmed")
        if expected_error:
            require(command.returncode == result.get("exitCode") == 1
                    and (result.get("error") or {}).get("code") == expected_error,
                    f"{label}: expected {expected_error}, got {result.get('error')}")
            return
        require(command.returncode == result.get("exitCode") == 0,
                f"{label}: CLI failed with {result.get('error')}")
        return result["result"]

    def request(label, command, payload, expected_error=None):
        path = evidence / f"{label}.request.json"
        path.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")
        return call(label, [command, "--request", str(path), "--timeout-seconds", "30"], expected_error)

    def operation(label, name, arguments, expected_error=None):
        result = request(label, "run", {
            "workspace": workspace, "allowNative": False, "operation": name, "arguments": arguments,
        }, expected_error)
        if not expected_error:
            return result["steps"][0]["value"]

    summary = call("summary", ["l5x-summary", "--input", str(source), "--timeout-seconds", "30"])
    require(summary["controller"]["name"] == CONTROLLER and summary["input"]["sha256"] == source_hash,
            "Summary did not identify the generated controller and source hash")
    project = operation("register", "studio_register_project", {"request": {"path": str(source)}})
    require(project["sourceSha256"] == project["currentSha256"] == source_hash and project["revision"] == 0,
            "Registered snapshot does not match the saved bytes")

    arguments = {"projectId": project["id"], "request": {
        "expectedSha256": source_hash, "tagName": TAG, "programName": PROGRAM, "limit": 5,
    }}
    found = operation("where-used", "studio_tag_references", arguments)
    require(found["project"]["currentSha256"] == source_hash and found["programName"] == PROGRAM
            and found["tagName"] == TAG and found["total"] == len(found["references"]) == 1,
            "Expected one position for the exact program-local tag")
    reference = found["references"][0]
    require((reference["programName"], reference["ownerName"], reference["number"], reference["operand"])
            == (PROGRAM, ROUTINE, "0", TAG), "Where-used returned the wrong rung or scope")
    rung = request("rung", "l5x-inspect", {
        "sourcePath": str(source), "kind": "rungs", "program": PROGRAM, "routine": ROUTINE, "limit": 1,
    })
    require(rung["input"]["sha256"] == source_hash
            and (rung["program"], rung["routine"]) == (PROGRAM, ROUTINE)
            and (rung["items"][0]["number"], rung["items"][0]["logic"]) == ("0", RUNG_TEXT),
            "Saved rung did not match the exact where-used result")

    operation("wrong-scope", "studio_tag_references", {
        "projectId": project["id"],
        "request": {"expectedSha256": source_hash, "tagName": TAG, "limit": 5},
    }, "reference_tag_missing")
    require(sha256(source) == sha256(fixture) == source_hash, "Generated source changed during the check")
    require(len(versions) == 1 and sha256(cli) == cli_hash, "CLI identity changed during the check")
    return {
        "status": "passed", "cli": str(cli), "cliVersion": versions.pop(), "cliSha256": cli_hash,
        "controller": CONTROLLER, "sourceSha256": source_hash, "workspace": workspace,
        "tag": TAG, "program": PROGRAM, "routine": ROUTINE, "rung": 0, "logic": RUNG_TEXT,
        "controllerScopeRejected": True, "sourcePreserved": True, "jobReceipts": receipts,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cli", required=True, type=Path, help="The Rockwell.EngineeringCli.exe to check")
    parser.add_argument("--evidence", required=True, type=Path, help="A new directory under an existing parent")
    args = parser.parse_args()
    cli, evidence = args.cli.resolve(), args.evidence.resolve()
    if os.name != "nt" or not cli.is_file() or cli.name.lower() != "rockwell.engineeringcli.exe":
        parser.error("On Windows, point --cli to an existing Rockwell.EngineeringCli.exe")
    try:
        result = verify(cli, evidence)
    except (OSError, ValueError, KeyError, IndexError, TypeError, subprocess.TimeoutExpired) as error:
        print(f"Quickstart failed: {error}. Evidence directory: {evidence}", file=sys.stderr)
        return 1
    receipt = evidence / "quickstart.json"
    with receipt.open("x", encoding="utf-8") as output:
        json.dump(result, output, indent=2)
        output.write("\n")
    print(json.dumps({**result, "evidence": str(receipt)}, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
