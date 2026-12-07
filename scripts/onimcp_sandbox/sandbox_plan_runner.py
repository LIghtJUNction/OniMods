#!/usr/bin/env python3
"""Validate plans offline; only --apply imports a client and connects.

Intended location: scripts/onimcp_sandbox/sandbox_plan_runner.py.
This tool never launches the game. It does not verify simulation outcomes.
"""

import argparse
import hashlib
import json
from pathlib import Path
import re
import sys
import uuid

if __package__:
    from .sandbox_plan_validation import PlanValidationError, select_operations, validate_operations
else:
    from sandbox_plan_validation import PlanValidationError, select_operations, validate_operations


ROOT = Path(__file__).resolve().parents[2]
MAX_BATCH_OPERATIONS = 4096
BUILD_BATCH_OPERATIONS = 24


class PlanApplyError(RuntimeError):
    """A stopped run; report retains confirmed and uncertain native effects."""
    def __init__(self, message, report):
        self.report = report
        super().__init__(message)


def _error_text(error):
    text = str(error) or type(error).__name__
    # Handle common query/header forms and quoted JSON keys/values. Never
    # serialize the client/session configuration into an error report.
    credentials = re.compile(
        r'''(?ix)(?<![A-Za-z0-9_])
        (?P<prefix>(?P<quote>["']?)
        (?:authorization|proxy[_-]?authorization|api[_-]?key|token|
           access[_-]?token|refresh[_-]?token|id[_-]?token|client[_-]?secret|password)
        (?P=quote)\s*[:=]\s*)
        (?:"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|
           (?:Bearer|Basic)\s+[^\s,;}\]"']+|[^\s,;}\]]+)
        ''')
    text = credentials.sub(lambda match: match.group("prefix") + "<redacted>", text)
    return re.sub(r'''(?i)\b(Bearer|Basic)\s+[^\s,;}\]"']+''',
                  lambda match: match.group(1) + " <redacted>", text)


def evaluate(session, code, task="原生工具调用与状态核验", timeout=40):
    result = session.call("tools/call", {"name": "code_mode", "arguments": {
        "code": code, "task": task, "timeoutSeconds": timeout}})
    texts = [item.get("text", "") for item in result.get("content", [])
             if item.get("type") == "text"]
    joined = "\n".join(texts)
    if result.get("isError"):
        raise RuntimeError(_error_text(joined))
    if result.get("structuredContent") is not None:
        structured = result["structuredContent"]
        if isinstance(structured, dict) and "result" in structured:
            return structured["result"]
        return structured
    markers = list(re.finditer(r"(?m)^result:[ \t]*", joined))
    if not markers:
        raise RuntimeError("Missing native result: " + _error_text(joined))
    # Only a line-start marker is a delimiter. A JSON string can itself
    # contain 'result: ' and must never be split at that substring.
    payload = joined[markers[-1].end():].lstrip()
    try:
        value, _ = json.JSONDecoder().raw_decode(payload)
    except json.JSONDecodeError as error:
        raise RuntimeError("Invalid native result JSON: " + _error_text(error)) from error
    return value


def invoke(session, action, payload=None, confirm=False):
    args = {"domain": "sandbox", "action": action}
    if payload is not None:
        args["payload"] = payload
    if confirm:
        args["confirm"] = True
    return evaluate(session, "return oni.call('game_control'," + json.dumps(args) + ");")


def iter_batches(operations):
    """Keep consecutive connections together, capped at native 4096.

    Safety still requires the server's reciprocal native component/flow
    update path. A batch is not a rollback transaction.
    """
    offset = 0
    while offset < len(operations):
        connect = operations[offset]["kind"] == "connect"
        end = offset + 1
        while end < len(operations) and (operations[end]["kind"] == "connect") == connect:
            end += 1
        limit = MAX_BATCH_OPERATIONS if connect else BUILD_BATCH_OPERATIONS
        for start in range(offset, end, limit):
            yield start, operations[start:min(start + limit, end)]
        offset = end


def _confirmed_receipts(result, batch):
    """Only an ordered successful receipt prefix confirms completed work."""
    confirmed = []
    receipts = result.get("receipts", []) if isinstance(result, dict) else []
    if not isinstance(receipts, list):
        return confirmed
    for index, receipt in enumerate(receipts):
        if index >= len(batch) or not isinstance(receipt, dict):
            break
        affected = receipt.get("affected")
        if (type(receipt.get("index")) is not int or receipt["index"] != index
                or receipt.get("kind") != batch[index]["kind"]
                or type(affected) is not int or affected < 0):
            break
        confirmed.append({"index": index, "kind": receipt["kind"], "affected": affected})
    return confirmed


def apply(session, operations, label="plan", *, prior_operations=(), journal_dir=None):
    """Apply only when both native cheat guards explicitly permit it.

    'applied' means all operations have successful receipts. Unknown entries
    may have partially or fully changed the game. Nothing is auto-retried.
    """
    validation = validate_operations(operations, prior_operations)
    operations = list(operations)
    states = ["not_executed"] * len(operations)
    folder = Path(journal_dir) if journal_dir is not None else ROOT / "artifacts" / "onimcp_sandbox"
    # Stage is metadata only: it can never inject a journal path.
    path = folder.resolve() / ("run-" + uuid.uuid4().hex + ".json")
    report = {
        **validation, "stage": str(label), "journal": str(path),
        "plan_digest": hashlib.sha256(json.dumps(operations, sort_keys=True,
                                                 ensure_ascii=False).encode()).hexdigest(),
        "offset": 0, "mutation_attempted": False, "pause_attempted": False,
        "pause_confirmed": False, "affected": 0, "batches": [],
    }

    def persist():
        report["completed"] = [i for i, state in enumerate(states) if state == "completed"]
        report["unknown"] = [i for i, state in enumerate(states) if state == "unknown"]
        report["not_executed"] = [i for i, state in enumerate(states) if state == "not_executed"]
        report["completed_operations"] = len(report["completed"])
        try:
            path.parent.mkdir(parents=True, exist_ok=True)
            temporary = path.with_suffix(".tmp")
            temporary.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
            temporary.replace(path)
        except OSError as error:
            report["journal_write_error"] = _error_text(error)
            raise PlanApplyError("Could not preserve the run journal; stopped without retrying.", report) from error

    def stop(message, cause=None):
        report["error"] = _error_text(message)
        persist()
        raise PlanApplyError(report["error"], report) from cause

    persist()
    try:
        status = invoke(session, "status")
    except (Exception, KeyboardInterrupt) as error:
        stop("Status read failed: " + _error_text(error), error)
    if not isinstance(status, dict):
        stop("Native status was not an object; no write was attempted.")
    report["access"] = {name: status.get(name) for name in ("cheatsEnabled", "sandboxActive", "paused")}
    if status.get("cheatsEnabled") is not True or status.get("sandboxActive") is not True:
        stop("Native status must explicitly enable cheatsEnabled and sandboxActive; no pause or write was attempted.")
    if operations and status.get("paused") is not True:
        report["pause_attempted"] = True
        persist()
        try:
            paused = evaluate(session, "oni.pause(); return true;")
        except (Exception, KeyboardInterrupt) as error:
            stop("Pause request failed; no plan operation was attempted: " + _error_text(error), error)
        if paused is not True:
            stop("Pause was not confirmed; no plan operation was attempted.")
        report["pause_confirmed"] = True
    else:
        report["pause_confirmed"] = status.get("paused") is True

    for offset, batch in iter_batches(operations):
        report["offset"] = offset
        report["mutation_attempted"] = True
        for index in range(offset, offset + len(batch)):
            states[index] = "unknown"
        record = {"offset": offset, "operations": len(batch), "state": "in_flight"}
        report["batches"].append(record)
        # Persist uncertainty before sending: a crashed caller must not leave
        # an attempted batch recorded as unexecuted.
        persist()
        try:
            result = invoke(session, "batch", {"operations": batch}, True)
        except (Exception, KeyboardInterrupt) as error:
            record["state"] = "unknown"
            stop("Batch result unavailable; inspect before any retry: " + _error_text(error), error)

        confirmed = _confirmed_receipts(result, batch)
        for receipt in confirmed:
            states[offset + receipt["index"]] = "completed"
            report["affected"] += receipt["affected"]
        record["receipts"] = confirmed
        declared = result.get("completedOperations") if isinstance(result, dict) else None
        ok = result.get("ok") if isinstance(result, dict) else None
        preflight_rejected = (
            isinstance(result, dict) and ok is False
            and result.get("phase") == "preflight"
            and type(declared) is int and declared == 0
            and result.get("receipts") == []
            and result.get("failedIndex") is None
            and all(operation["kind"] == "connect" for operation in batch)
        )
        if preflight_rejected:
            # This precise native contract guarantees no write in the
            # rejected connection batch. Other failures remain uncertain.
            for index in range(offset, offset + len(batch)):
                states[index] = "not_executed"
            record["state"] = "preflight_rejected"
            record["phase"] = "preflight"
            stop("Native connection preflight rejected this batch without writes: "
                 + _error_text(result.get("error", "preflight failed")))
        if ok is True and type(declared) is int and declared == len(batch) == len(confirmed):
            record["state"] = "completed"
            persist()
            continue

        failed = result.get("failedIndex") if isinstance(result, dict) else None
        stopped_prefix = (ok is False and type(declared) is int and type(failed) is int
                          and declared == failed == len(confirmed) and 0 <= failed < len(batch))
        if stopped_prefix:
            report["failed_index"] = offset + failed
            record["failed_index"] = failed
            record["state"] = "stopped"
            # The failed operation itself may have partial native effects.
            for index in range(offset + failed + 1, offset + len(batch)):
                states[index] = "not_executed"
        else:
            record["state"] = "uncertain_response"
        native_error = result.get("error", "Incomplete or inconsistent native batch receipts") if isinstance(result, dict) else "Invalid native batch response"
        stop("Native batch stopped; inspect the journal before retrying: " + _error_text(native_error))

    report["offset"] = len(operations)
    report["applied"] = True
    # Receipts establish execution, not physics or native graph-cache parity.
    report["native_verified"] = False
    persist()
    return report


def _load_session():
    """The sole client import, reached by CLI only after --apply validation."""
    scripts = str(ROOT / "scripts")
    if scripts not in sys.path:
        sys.path.insert(0, scripts)
    from oni_mcp_session import OniMcpSession
    return OniMcpSession(timeout=50)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("plan", help="JSON file containing operation stages")
    parser.add_argument("stage", nargs="?", help="exact stage key; omit for all stages")
    parser.add_argument("--apply", action="store_true", help="connect and apply; default only validates offline")
    parser.add_argument("--journal-dir", type=Path, help="explicit journal directory for --apply")
    args = parser.parse_args(argv)
    try:
        data = json.loads(Path(args.plan).read_text(encoding="utf-8"))
        operations, prior, label = select_operations(data, args.stage)
        report = validate_operations(operations, prior)
        report["stage"] = label
    except (OSError, ValueError, PlanValidationError) as error:
        print(json.dumps({"plan_validated": False, "applied": False, "native_verified": False,
                          "error": _error_text(error)}, ensure_ascii=False), file=sys.stderr)
        return 2
    if not args.apply:
        print(json.dumps(report, ensure_ascii=False))
        return 0

    session = None
    try:
        session = _load_session()
        report = apply(session, operations, label, prior_operations=prior, journal_dir=args.journal_dir)
        print(json.dumps(report, ensure_ascii=False))
        return 0
    except PlanApplyError as error:
        print(json.dumps(error.report, ensure_ascii=False), file=sys.stderr)
        return 3
    except (Exception, KeyboardInterrupt) as error:
        print(json.dumps({**report, "error": _error_text(error)}, ensure_ascii=False), file=sys.stderr)
        return 3
    finally:
        if session is not None:
            try:
                session.close()
            except (Exception, KeyboardInterrupt) as error:
                # Closing transport must not replace the original failure
                # or turn confirmed application into an unknown outcome.
                print(json.dumps({"warning": "Session close failed",
                                  "error": _error_text(error)}, ensure_ascii=False), file=sys.stderr)


if __name__ == "__main__":
    raise SystemExit(main())
