"""Offline regression tests. No game process, MCP client, or network is used."""

from contextlib import redirect_stderr, redirect_stdout
import io
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest import mock

import compact_mechanical_plan as mechanical
import compact_core_plan as core
import sandbox_plan_runner as runner
from sandbox_plan_validation import PlanValidationError, select_operations, validate_operations


def chain(length):
    builds = [{"kind": "build", "id": "GasConduit", "material": "Cuprite", "x": x, "y": 0}
              for x in range(length)]
    connects = []
    for x in range(length):
        directions = (["Left"] if x else []) + (["Right"] if x < length - 1 else [])
        connects.append({"kind": "connect", "id": "GasConduit", "x": x, "y": 0,
                         "connections": ", ".join(directions) or "0"})
    return builds + connects


def tiles(length):
    return [{"kind": "build", "id": "Tile", "material": "Granite", "x": x, "y": 0}
            for x in range(length)]


def success(batch):
    return {"ok": True, "completedOperations": len(batch), "receipts": [
        {"index": i, "kind": op["kind"], "affected": 1} for i, op in enumerate(batch)]}


class NativeDouble:
    """Models the documented wire response, without importing a real client."""
    def __init__(self, status=None, batch_results=()):
        self.status = ({"cheatsEnabled": True, "sandboxActive": True, "paused": True}
                       if status is None else status)
        self.batch_results = list(batch_results)
        self.events = []
        self.closed = False

    def call(self, method, arguments):
        if method != "tools/call" or arguments["name"] != "code_mode":
            raise AssertionError("unexpected transport request")
        code = arguments["arguments"]["code"]
        if code == "oni.pause(); return true;":
            self.events.append(("pause", None))
            self.status["paused"] = True
            value = True
        else:
            prefix = "return oni.call('game_control',"
            if not code.startswith(prefix) or not code.endswith(");"):
                raise AssertionError("unexpected executable code")
            request = json.loads(code[len(prefix):-2])
            action = request["action"]
            self.events.append((action, request.get("payload")))
            if action == "status":
                value = dict(self.status)
            elif action == "batch":
                batch = request["payload"]["operations"]
                if self.batch_results:
                    response = self.batch_results.pop(0)
                    if isinstance(response, BaseException):
                        raise response
                    value = response(batch) if callable(response) else response
                else:
                    value = success(batch)
            else:
                raise AssertionError("unexpected native action")
        return {"structuredContent": {"result": value}, "content": []}

    def close(self):
        self.closed = True


class ValidationTests(unittest.TestCase):
    def test_native_zero_mask_string_is_supported(self):
        result = validate_operations(chain(1))
        self.assertTrue(result["plan_validated"])
        self.assertEqual(chain(1)[-1]["connections"], "0")

    def test_unknown_kinds_and_unshaped_nonutility_builds_are_rejected_before_status(self):
        invalid = [
            {"kind": "not_a_native_operation"},
            {"kind": "build", "id": "Tile", "x": 0, "y": 0},
            {"kind": "build", "id": "Tile", "material": "", "x": 0, "y": 0},
            {"kind": "build", "id": "Tile", "materials": [], "x": 0, "y": 0},
            {"kind": "build", "id": "Tile", "materials": [17], "x": 0, "y": 0},
            {"kind": "build", "id": "Tile", "material": "Granite", "materials": ["Granite"], "x": 0, "y": 0},
            {"kind": "build", "id": "", "material": "Granite", "x": 0, "y": 0},
            {"kind": "build", "id": [], "material": "Granite", "x": 0, "y": 0},
        ]
        for operation in invalid:
            with self.subTest(operation=operation), tempfile.TemporaryDirectory() as directory:
                native = NativeDouble()
                with self.assertRaises(PlanValidationError):
                    runner.apply(native, [operation], journal_dir=directory)
                self.assertEqual(native.events, [])

    def test_all_builds_require_valid_coordinates_and_bounded_rectangles(self):
        base = {"kind": "build", "id": "Tile", "material": "Granite"}
        invalid = [
            {"x": 0}, {"x": "0", "y": 0}, {"x": True, "y": 0},
            {"x": 0.5, "y": 0}, {"x": -1, "y": 0},
            {"x0": 4, "x1": 2, "y0": 0, "y1": 1},
            {"x0": 0, "x1": 100_000, "y0": 0, "y1": 1},
            {"x0": 0, "y": 0}, {"x": 0, "x0": 0, "x1": 1, "y": 0},
            {"x": 2_147_483_648, "y": 0},
        ]
        for coordinates in invalid:
            with self.subTest(coordinates=coordinates):
                with self.assertRaises(PlanValidationError):
                    validate_operations([dict(base, **coordinates)])
        self.assertTrue(validate_operations([dict(base, x0=0, x1=3, y=2)])["plan_validated"])
        valid_materials = {"kind": "build", "id": "Tile", "materials": ["Granite"], "x": 0, "y": 0}
        self.assertTrue(validate_operations([valid_materials])["plan_validated"])

    def test_nonfinite_numbers_are_rejected_even_in_nested_extra_fields(self):
        base = {"kind": "set", "id": "GasValve", "x": 0, "y": 0,
                "component": "Valve", "member": "CurrentFlow"}
        for number in (float("nan"), float("inf"), -float("inf")):
            with self.subTest(number=number):
                with self.assertRaisesRegex(PlanValidationError, "NaN and Infinity"):
                    validate_operations([dict(base, value=number)])
                with self.assertRaisesRegex(PlanValidationError, "NaN and Infinity"):
                    validate_operations([dict(tiles(1)[0], extra={"nested": [number]})])

    def test_paint_fill_capacity_and_set_value_shapes(self):
        paint = {"kind": "paint", "x": 0, "y": 0, "element": "Water",
                 "massKg": 1000, "temperatureK": 298.15}
        for change in ({"massKg": -1}, {"massKg": 100_001}, {"temperatureK": 0},
                       {"temperatureK": 10_001}, {"temperatureK": "298.15"},
                       {"massKg": True}, {"skipSolids": "yes"}):
            with self.subTest(change=change), self.assertRaises(PlanValidationError):
                validate_operations([dict(paint, **change)])
        self.assertTrue(validate_operations([paint])["plan_validated"])
        for conduit, capacity, element in (("gas", 1, "Oxygen"), ("liquid", 10, "Water")):
            fill = {"kind": "fill_pipe", "conduit": conduit, "element": element,
                    "x": 0, "y": 0, "massKg": capacity, "temperatureK": 298.15}
            self.assertTrue(validate_operations([fill])["plan_validated"])
            with self.assertRaises(PlanValidationError):
                validate_operations([dict(fill, massKg=capacity + 0.01)])
            with self.assertRaises(PlanValidationError):
                validate_operations([dict(fill, massKg=0)])
        setting = {"kind": "set", "id": "GasValve", "x": 0, "y": 0,
                   "component": "Valve", "member": "CurrentFlow", "value": 0.01}
        for change in ({"component": ""}, {"member": "x.y"}, {"value": {}},
                       {"value": []}, {"value": None}):
            with self.subTest(change=change), self.assertRaises(PlanValidationError):
                validate_operations([dict(setting, **change)])

    def test_clear_and_clean_accept_all_true_or_explicit_bounds(self):
        for kind in ("clear", "clean_debris"):
            self.assertTrue(validate_operations([{"kind": kind, "all": True}])["plan_validated"])
            self.assertTrue(validate_operations([{"kind": kind, "x0": 0, "x1": 4,
                                                 "y0": 0, "y1": 4}])["plan_validated"])
            for operation in ({"kind": kind}, {"kind": kind, "all": "true"},
                              {"kind": kind, "all": True, "x": 0, "y": 0}):
                with self.subTest(operation=operation), self.assertRaises(PlanValidationError):
                    validate_operations([operation])

    def test_simulation_rate_and_duplicant_operation_shapes(self):
        for rate in (1, 2.5, 30):
            self.assertTrue(validate_operations([{"kind": "simulation_speed", "rate": rate}])["plan_validated"])
        for operation in ({"kind": "simulation_speed"}, {"kind": "simulation_speed", "rate": 0},
                          {"kind": "simulation_speed", "rate": 31}, {"kind": "simulation_speed", "rate": True},
                          {"kind": "simulation_speed", "rate": "3"},
                          {"kind": "teleport", "x": 0, "y": 0},
                          {"kind": "teleport", "index": -1, "x": 0, "y": 0},
                          {"kind": "grant_skill", "index": 0, "skill": ""},
                          {"kind": "grant_skill", "index": "0", "skill": "Cooking1"},
                          dict(tiles(1)[0], all=True)):
            with self.subTest(operation=operation), self.assertRaises(PlanValidationError):
                validate_operations([operation])
        for operation in ({"kind": "teleport", "index": 0, "x": 4, "y": 3},
                          {"kind": "grant_skill", "index": 0, "skill": "Cooking1"}):
            self.assertTrue(validate_operations([operation])["plan_validated"])

    def test_optional_mass_single_cell_targets_and_clear_boolean_follow_native_contract(self):
        examples = [
            {"kind": "spawn", "id": "PrickleGrass", "x": 0, "y": 0},
            {"kind": "plant", "id": "PrickleGrass", "x": 0, "y": 0},
            {"kind": "store", "id": "GasReservoir", "item": "Hydrogen", "x": 0, "y": 0},
        ]
        for operation in examples:
            self.assertTrue(validate_operations([operation])["plan_validated"])
            for mass in (-1, 100_001, "1", True):
                with self.subTest(kind=operation["kind"], mass=mass), self.assertRaises(PlanValidationError):
                    validate_operations([dict(operation, massKg=mass)])
            for mass in (0, 100_000):
                self.assertTrue(validate_operations([dict(operation, massKg=mass)])["plan_validated"])
        targets = [
            {"kind": "teleport", "index": 0},
            {"kind": "store", "id": "GasReservoir", "item": "Hydrogen"},
            {"kind": "set", "id": "GasValve", "component": "Valve", "member": "CurrentFlow", "value": 0.01},
            {"kind": "connect", "id": "GasConduit", "connections": "0"},
        ]
        for operation in targets:
            with self.subTest(kind=operation["kind"]), self.assertRaisesRegex(PlanValidationError, "one explicit"):
                validate_operations([dict(operation, x0=0, x1=1, y0=0, y1=1)])
        for value in ("true", 1, None):
            with self.subTest(keepPrintingPod=value), self.assertRaises(PlanValidationError):
                validate_operations([{"kind": "clear", "all": True, "keepPrintingPod": value}])
        self.assertTrue(validate_operations([{"kind": "clear", "all": True, "keepPrintingPod": False}])["plan_validated"])

    def test_bad_masks_are_rejected_before_even_status(self):
        for mask in ("North", "Right, Right", "None", "0, Right", "Right,", "", 2, None):
            with self.subTest(mask=mask), tempfile.TemporaryDirectory() as directory:
                operations = chain(2)
                operations[2]["connections"] = mask
                native = NativeDouble()
                with self.assertRaises(PlanValidationError):
                    runner.apply(native, operations, journal_dir=directory)
                self.assertEqual(native.events, [])
                self.assertEqual(list(Path(directory).iterdir()), [])

    def test_asymmetry_and_missing_neighbour_are_rejected(self):
        asymmetric = chain(2)
        asymmetric[-1]["connections"] = "0"
        with self.assertRaisesRegex(PlanValidationError, "asymmetric"):
            validate_operations(asymmetric)
        missing = chain(1)
        missing[-1]["connections"] = "Right"
        with self.assertRaisesRegex(PlanValidationError, "missing neighbour"):
            validate_operations(missing)

    def test_build_and_bridge_cannot_follow_connect_for_same_domain(self):
        for late in ({"kind": "build", "id": "GasConduit", "material": "Cuprite", "x": 1, "y": 0},
                     {"kind": "build", "id": "GasConduitBridge", "material": "Cuprite", "x": 0, "y": 1}):
            with self.subTest(late=late["id"]):
                with self.assertRaisesRegex(PlanValidationError, "builds must precede"):
                    validate_operations(chain(1) + [late])

    def test_connect_requires_a_matching_built_cell_and_explicit_masks(self):
        with self.assertRaisesRegex(PlanValidationError, "matching earlier"):
            validate_operations(chain(1)[1:])
        with self.assertRaisesRegex(PlanValidationError, "no explicit final mask"):
            validate_operations(chain(2)[:-1])

    def test_prior_stages_are_only_plan_context(self):
        data = {"stages": {"builds": chain(2)[:2], "connections": chain(2)[2:]}}
        operations, prior, label = select_operations(data, "connections")
        result = validate_operations(operations, prior)
        self.assertEqual(label, "connections")
        self.assertTrue(result["plan_validated"])
        self.assertFalse(result["applied"])
        self.assertFalse(result["native_verified"])


class RunnerTests(unittest.TestCase):
    def test_default_cli_has_no_client_import_or_network(self):
        with tempfile.TemporaryDirectory() as directory:
            plan = Path(directory) / "plan.json"
            plan.write_text(json.dumps({"stages": {"gas": chain(2)}}), encoding="utf-8")
            script = """
import builtins, runpy, socket, sys
original = builtins.__import__
def guarded(name, *args, **kwargs):
    if name == 'oni_mcp_session':
        raise AssertionError('offline CLI imported the client')
    return original(name, *args, **kwargs)
def forbidden(*args, **kwargs):
    raise AssertionError('offline CLI touched the network')
builtins.__import__ = guarded
socket.socket = forbidden
socket.create_connection = forbidden
sys.argv = [sys.argv[1], sys.argv[2], 'gas']
runpy.run_path(sys.argv[0], run_name='__main__')
"""
            completed = subprocess.run([sys.executable, "-B", "-c", script,
                                        str(Path(runner.__file__).resolve()), str(plan)],
                                       cwd=Path(runner.__file__).resolve().parent,
                                       text=True, capture_output=True, timeout=10)
            self.assertEqual(completed.returncode, 0, completed.stderr)
            result = json.loads(completed.stdout)
            self.assertTrue(result["plan_validated"])
            self.assertFalse(result["applied"])
            self.assertFalse(result["native_verified"])
            self.assertEqual(list(Path(directory).iterdir()), [plan])

    def test_invalid_apply_cli_never_loads_client(self):
        with tempfile.TemporaryDirectory() as directory:
            plan = Path(directory) / "plan.json"
            operations = chain(1)
            operations[-1]["connections"] = "Right"
            plan.write_text(json.dumps({"stages": {"gas": operations}}), encoding="utf-8")
            with mock.patch.object(runner, "_load_session") as factory, redirect_stderr(io.StringIO()):
                self.assertEqual(runner.main([str(plan), "gas", "--apply"]), 2)
            factory.assert_not_called()

    def test_session_creation_failure_preserves_offline_state_and_redacts_token(self):
        with tempfile.TemporaryDirectory() as directory:
            plan = Path(directory) / "plan.json"
            plan.write_text(json.dumps({"stages": {"build": tiles(1)}}), encoding="utf-8")
            errors = io.StringIO()
            with mock.patch.object(runner, "_load_session", side_effect=RuntimeError("connect failed access_token=sentinel-credential")), \
                    mock.patch.object(runner, "apply") as apply_mock, redirect_stderr(errors):
                self.assertEqual(runner.main([str(plan), "--apply"]), 3)
            apply_mock.assert_not_called()
            report = json.loads(errors.getvalue())
            self.assertIn("connect failed", report["error"])
            self.assertNotIn("sentinel-credential", errors.getvalue())
            self.assertTrue(report["plan_validated"])
            self.assertFalse(report["applied"])
            self.assertFalse(report["native_verified"])

    def test_close_failure_does_not_replace_original_error_or_return_code(self):
        with tempfile.TemporaryDirectory() as directory:
            plan = Path(directory) / "plan.json"
            plan.write_text(json.dumps({"stages": {"build": tiles(1)}}), encoding="utf-8")
            native = NativeDouble({"cheatsEnabled": False, "sandboxActive": True, "paused": False})
            native.close = mock.Mock(side_effect=RuntimeError("close failed Authorization: Basic sentinel-credential"))
            errors = io.StringIO()
            with mock.patch.object(runner, "_load_session", return_value=native), redirect_stderr(errors):
                code = runner.main([str(plan), "--apply", "--journal-dir", directory])
            self.assertEqual(code, 3)
            records = [json.loads(line) for line in errors.getvalue().splitlines()]
            self.assertIn("cheatsEnabled", records[0]["error"])
            self.assertFalse(records[0]["applied"])
            self.assertEqual(records[-1]["warning"], "Session close failed")
            self.assertNotIn("sentinel-credential", errors.getvalue())
            self.assertEqual(native.events, [("status", None)])

    def test_close_failure_does_not_hide_successful_application(self):
        with tempfile.TemporaryDirectory() as directory:
            plan = Path(directory) / "plan.json"
            plan.write_text(json.dumps({"stages": {"build": tiles(1)}}), encoding="utf-8")
            native = NativeDouble()
            native.close = mock.Mock(side_effect=RuntimeError("close failed"))
            output, errors = io.StringIO(), io.StringIO()
            with mock.patch.object(runner, "_load_session", return_value=native), \
                    redirect_stdout(output), redirect_stderr(errors):
                code = runner.main([str(plan), "--apply", "--journal-dir", directory])
            self.assertEqual(code, 0)
            self.assertTrue(json.loads(output.getvalue())["applied"])
            self.assertIn("Session close failed", errors.getvalue())

    def test_access_guard_refuses_before_pause_or_batch(self):
        for status in ({"cheatsEnabled": False, "sandboxActive": True, "paused": False},
                       {"cheatsEnabled": True, "sandboxActive": False, "paused": False},
                       {"sandboxActive": True, "paused": False},
                       {"cheatsEnabled": 1, "sandboxActive": True, "paused": False}):
            with self.subTest(status=status), tempfile.TemporaryDirectory() as directory:
                native = NativeDouble(status)
                with self.assertRaises(runner.PlanApplyError) as raised:
                    runner.apply(native, tiles(1), journal_dir=directory)
                result = raised.exception.report
                self.assertEqual(native.events, [("status", None)])
                self.assertFalse(result["pause_attempted"])
                self.assertFalse(result["mutation_attempted"])
                self.assertEqual(result["not_executed"], [0])

    def test_enabled_apply_checks_status_then_pauses(self):
        with tempfile.TemporaryDirectory() as directory:
            native = NativeDouble({"cheatsEnabled": True, "sandboxActive": True, "paused": False})
            result = runner.apply(native, tiles(1), journal_dir=directory)
            self.assertEqual([event[0] for event in native.events], ["status", "pause", "batch"])
            self.assertTrue(result["plan_validated"])
            self.assertTrue(result["applied"])
            self.assertFalse(result["native_verified"])

    def test_connections_are_submitted_as_one_group_and_never_over_limit(self):
        with tempfile.TemporaryDirectory() as directory:
            native = NativeDouble()
            runner.apply(native, chain(70), journal_dir=directory)
            batches = [payload["operations"] for action, payload in native.events if action == "batch"]
            connects = [batch for batch in batches if batch[0]["kind"] == "connect"]
            self.assertEqual([len(batch) for batch in connects], [70])
        large = chain(4097)
        validate_operations(large)
        batches = list(runner.iter_batches(large))
        self.assertTrue(all(len(batch) <= 4096 for _, batch in batches))
        self.assertEqual([len(batch) for _, batch in batches if batch[0]["kind"] == "connect"], [4096, 1])

    def test_native_failure_keeps_partial_offset_and_never_retries(self):
        def fail_after_two(batch):
            result = success(batch[:2])
            result.update(ok=False, failedIndex=2, error="bridge endpoint occupied")
            return result
        with tempfile.TemporaryDirectory() as directory:
            native = NativeDouble(batch_results=[success, fail_after_two])
            with self.assertRaises(runner.PlanApplyError) as raised:
                runner.apply(native, tiles(30), journal_dir=directory)
            result = raised.exception.report
            self.assertEqual(result["offset"], 24)
            self.assertEqual(result["failed_index"], 26)
            self.assertEqual(result["completed"], list(range(26)))
            self.assertEqual(result["unknown"], [26])
            self.assertEqual(result["not_executed"], [27, 28, 29])
            self.assertFalse(result["applied"])
            self.assertEqual([event[0] for event in native.events], ["status", "batch", "batch"])
            self.assertEqual(json.loads(Path(result["journal"]).read_text()), result)

    def test_transport_error_keeps_current_batch_unknown_and_future_unexecuted(self):
        with tempfile.TemporaryDirectory() as directory:
            native = NativeDouble(batch_results=[success, RuntimeError("transport failed access_token=secret")])
            with self.assertRaises(runner.PlanApplyError) as raised:
                runner.apply(native, tiles(60), journal_dir=directory)
            result = raised.exception.report
            self.assertEqual(result["completed"], list(range(24)))
            self.assertEqual(result["unknown"], list(range(24, 48)))
            self.assertEqual(result["not_executed"], list(range(48, 60)))
            self.assertEqual(len(native.events), 3)
            self.assertFalse(result["applied"])
            self.assertNotIn("secret", Path(result["journal"]).read_text())

    def test_incomplete_success_receipts_do_not_claim_applied(self):
        with tempfile.TemporaryDirectory() as directory:
            native = NativeDouble(batch_results=[{"ok": True, "completedOperations": 3,
                                                 "receipts": [{"index": 0, "kind": "build", "affected": 1}]}])
            with self.assertRaises(runner.PlanApplyError) as raised:
                runner.apply(native, tiles(3), journal_dir=directory)
            result = raised.exception.report
            self.assertEqual(result["completed"], [0])
            self.assertEqual(result["unknown"], [1, 2])
            self.assertFalse(result["applied"])

    def test_connection_preflight_rejection_confirms_batch_unexecuted(self):
        rejection = {"ok": False, "phase": "preflight", "completedOperations": 0,
                     "failedIndex": None, "receipts": [], "error": "inconsistent explicit masks"}
        with tempfile.TemporaryDirectory() as directory:
            native = NativeDouble(batch_results=[success, rejection])
            with self.assertRaises(runner.PlanApplyError) as raised:
                runner.apply(native, chain(2), journal_dir=directory)
            result = raised.exception.report
            self.assertEqual(result["offset"], 2)
            self.assertEqual(result["completed"], [0, 1])
            self.assertEqual(result["unknown"], [])
            self.assertEqual(result["not_executed"], [2, 3])
            self.assertEqual(result["batches"][-1]["state"], "preflight_rejected")
            self.assertEqual([event[0] for event in native.events], ["status", "batch", "batch"])

    def test_mixed_clear_capability_rejection_confirms_zero_batch_writes(self):
        rejection = {"ok": False, "phase": "preflight", "completedOperations": 0,
                     "failedIndex": None, "receipts": [], "error": "clear unavailable"}
        operations = tiles(1) + [{"kind": "clear", "x": 20, "y": 20}]
        with tempfile.TemporaryDirectory() as directory:
            native = NativeDouble(batch_results=[rejection])
            with self.assertRaises(runner.PlanApplyError) as raised:
                runner.apply(native, operations, journal_dir=directory)
            report = raised.exception.report
            self.assertEqual(report["completed"], [])
            self.assertEqual(report["unknown"], [])
            self.assertEqual(report["not_executed"], [0, 1])
            self.assertFalse(report["applied"])
            self.assertEqual(report["batches"][0]["state"], "preflight_rejected")

    def test_preflight_no_write_guarantee_requires_the_exact_contract(self):
        base = {"ok": False, "phase": "preflight", "completedOperations": 0,
                "failedIndex": None, "receipts": [], "error": "rejected"}
        for change in ({"phase": "execute"}, {"completedOperations": False},
                       {"receipts": None}, {"receipts": [{"index": 1}]}, {"failedIndex": 0}):
            with self.subTest(change=change), tempfile.TemporaryDirectory() as directory:
                native = NativeDouble(batch_results=[success, dict(base, **change)])
                with self.assertRaises(runner.PlanApplyError) as raised:
                    runner.apply(native, chain(2), journal_dir=directory)
                self.assertIn(2, raised.exception.report["unknown"])
                self.assertNotEqual(raised.exception.report["batches"][-1]["state"], "preflight_rejected")

    def test_stage_name_cannot_escape_journal_directory(self):
        with tempfile.TemporaryDirectory() as directory:
            result = runner.apply(NativeDouble(), tiles(1), "../../outside", journal_dir=directory)
            path = Path(result["journal"])
            self.assertEqual(path.parent, Path(directory).resolve())
            self.assertNotIn("outside", path.name)
            self.assertEqual(result["stage"], "../../outside")


class ParsingAndMechanicalTests(unittest.TestCase):
    def test_common_labeled_credentials_are_redacted(self):
        secret = "sentinel-credential"
        examples = [
            "access_token=" + secret, "refreshToken=" + secret,
            "client_secret=" + secret, "Authorization: Basic " + secret,
            "Authorization: Bearer " + secret, "server rejected Bearer " + secret,
            json.dumps({"token": secret}), json.dumps({"access_token": secret}),
            json.dumps({"password": secret + ' with an escaped "quote"'}),
        ]
        for example in examples:
            with self.subTest(example=example):
                self.assertNotIn(secret, runner._error_text(example))

    def test_core_builds_all_have_explicit_materials(self):
        plan = core.make_core_plan(58, 124)
        operations, prior, _ = select_operations(plan)
        builds = [operation for operation in operations if operation["kind"] == "build"]
        self.assertTrue(builds)
        for operation in builds:
            with self.subTest(prefab=operation["id"]):
                material, materials = operation.get("material"), operation.get("materials")
                self.assertTrue((isinstance(material, str) and bool(material.strip())) or
                                (isinstance(materials, list) and bool(materials) and
                                 all(isinstance(item, str) and bool(item.strip()) for item in materials)))
        self.assertTrue(validate_operations(operations, prior)["plan_validated"])

    def test_core_park_has_two_actual_wild_spawns_on_natural_supports(self):
        plan = core.make_core_plan(58, 124)
        park = next(room for room in plan["room_expected"] if room["expected_type"] == "Park")
        wild = [operation for operation in plan["stages"]["plants"]
                if operation["kind"] == "spawn" and operation["id"] == "PrickleGrass"
                and park["x0"] <= operation["x"] <= park["x1"]
                and park["y0"] <= operation["y"] <= park["y1"]]
        positions = {(operation["x"], operation["y"]) for operation in wild}
        self.assertEqual(len(wild), 2)
        self.assertEqual(len(positions), 2)
        supports = {(support["x"], support["y"]) for support in plan["natural_supports"]}
        actual_dirt = {(operation["x0"], operation["y0"])
                       for operation in plan["stages"]["structure"]
                       if operation["kind"] == "paint" and operation["element"] == "Dirt"
                       and operation["x0"] == operation["x1"] and operation["y0"] == operation["y1"]}
        for x, y in positions:
            self.assertIn((x, y - 1), supports)
            self.assertIn((x, y - 1), actual_dirt)
        self.assertEqual(plan["wild_plants"]["Park"], 2)

    def test_structured_content_is_preferred(self):
        native = mock.Mock()
        native.call.return_value = {"structuredContent": {"result": {"ok": True}},
                                    "content": [{"type": "text", "text": 'result: {"ok":false}'}]}
        self.assertEqual(runner.evaluate(native, "return true;"), {"ok": True})
        native.call.return_value = {"structuredContent": {"ok": True}, "content": []}
        self.assertEqual(runner.evaluate(native, "return true;"), {"ok": True})

    def test_text_result_delimiter_is_anchored_outside_json_strings(self):
        value = {"note": "the literal result: remains part of this JSON string"}
        native = mock.Mock()
        native.call.return_value = {"content": [{"type": "text", "text":
                                    "status line\nresult: " + json.dumps(value) + "\nfinished"}]}
        self.assertEqual(runner.evaluate(native, "return true;"), value)
        native.call.return_value = {"content": [{"type": "text", "text": 'log says result: {"ok":true}'}]}
        with self.assertRaisesRegex(RuntimeError, "Missing native result"):
            runner.evaluate(native, "return true;")

    def test_tool_error_cannot_become_structured_success(self):
        native = mock.Mock()
        native.call.return_value = {"isError": True, "structuredContent": {"ok": True},
                                   "content": [{"type": "text", "text": "native rejected request"}]}
        with self.assertRaisesRegex(RuntimeError, "native rejected"):
            runner.evaluate(native, "return true;")

    def test_mechanical_bridge_endpoints_and_graphs_are_valid(self):
        plan = mechanical.make_mechanical_plan(58, 112)
        self.assertEqual(len(plan["bridges"]), 17)
        self.assertEqual(plan["checks"]["bridge_endpoint_conflicts"], [])
        self.assertTrue(plan["checks"]["coolant_is_one_unbranched_cycle"])
        self.assertTrue(all(bridge["orientation"] in ("Neutral", "FlipH") for bridge in plan["bridges"]))
        operations, prior, _ = select_operations(plan)
        self.assertTrue(validate_operations(operations, prior)["plan_validated"])
        self.assertFalse(plan["applied"])
        self.assertFalse(plan["native_verified"])

    def test_bridge_endpoint_check_rejects_a_device_port_on_endpoint(self):
        changed = dict(mechanical.SANITARY_PORTS["WashSink"], water_in=(-1, 0))
        with mock.patch.dict(mechanical.SANITARY_PORTS, {"WashSink": changed}):
            with self.assertRaisesRegex(AssertionError, "bridge_endpoint_conflicts"):
                mechanical.make_mechanical_plan(58, 112)

    def test_generator_cli_only_writes_with_explicit_output(self):
        with mock.patch.object(Path, "write_text") as write, redirect_stdout(io.StringIO()):
            self.assertEqual(mechanical.main([]), 0)
        write.assert_not_called()
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / "mechanical.json"
            with redirect_stdout(io.StringIO()):
                self.assertEqual(mechanical.main(["--output", str(output)]), 0)
            generated = json.loads(output.read_text())
            self.assertEqual(generated["origin"], {"x": 58, "y": 112})
            self.assertTrue(generated["plan_validated"])
            self.assertFalse(generated["applied"])


if __name__ == "__main__":
    unittest.main()
