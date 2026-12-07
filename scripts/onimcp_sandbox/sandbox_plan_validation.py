"""Offline checks for explicit OniMcp sandbox operation plans.

These checks describe the proposed graph, not a live game's objects, caches,
or simulation.  They do not import the MCP client or perform any I/O.
"""

from collections.abc import Mapping
import math
import re


CONDUIT_DOMAINS = {
    "GasConduit": "gas", "InsulatedGasConduit": "gas", "GasConduitRadiant": "gas",
    "LiquidConduit": "liquid", "InsulatedLiquidConduit": "liquid",
    "LiquidConduitRadiant": "liquid", "Wire": "power", "WireRefined": "power",
    "HighWattageWire": "power", "WireRefinedHighWattage": "power",
    "LogicWire": "logic",
}
BRIDGE_DOMAINS = {
    "GasConduitBridge": "gas", "LiquidConduitBridge": "liquid",
    "WireBridge": "power", "WireRefinedBridge": "power", "LogicWireBridge": "logic",
}
DIRECTIONS = {"Up": (0, 1), "Right": (1, 0), "Down": (0, -1), "Left": (-1, 0)}
OPPOSITE = {"Up": "Down", "Right": "Left", "Down": "Up", "Left": "Right"}
MAX_UTILITY_CELLS = 100_000
MAX_COORDINATE = 2_147_483_647
SUPPORTED_KINDS = frozenset({
    "simulation_speed", "clean_debris", "clear", "paint", "build", "spawn",
    "plant", "teleport", "connect", "fill_pipe", "store", "grant_skill", "set",
})


class PlanValidationError(ValueError):
    def __init__(self, message, offset=None):
        self.offset = offset
        prefix = "operation[{}]: ".format(offset) if offset is not None else ""
        super().__init__(prefix + message)


def _integer(value, name, offset):
    if isinstance(value, bool) or not isinstance(value, int):
        raise PlanValidationError(name + " must be an integer", offset)
    return value


def _bounds(operation, offset, single=False):
    if single and any(k in operation for k in ("x0", "x1", "y0", "y1")):
        raise PlanValidationError("operation requires one explicit x,y cell", offset)
    axes = []
    for axis in ("x", "y"):
        low, high = axis + "0", axis + "1"
        if axis in operation:
            if low in operation or high in operation:
                raise PlanValidationError("ambiguous coordinate fields for " + axis, offset)
            start = end = _integer(operation[axis], axis, offset)
        else:
            start = _integer(operation.get(low), low, offset)
            end = _integer(operation.get(high), high, offset)
        if not (0 <= start <= MAX_COORDINATE and 0 <= end <= MAX_COORDINATE):
            raise PlanValidationError(axis + " coordinates must be nonnegative Int32 values", offset)
        axes.append((start, end))
    (x0, x1), (y0, y1) = axes
    if x1 < x0 or y1 < y0:
        raise PlanValidationError("rectangle bounds are reversed", offset)
    if (x1 - x0 + 1) * (y1 - y0 + 1) > MAX_UTILITY_CELLS:
        raise PlanValidationError("rectangle exceeds offline validation cell limit", offset)
    return x0, y0, x1, y1


def _cells(operation, offset, single=False):
    x0, y0, x1, y1 = _bounds(operation, offset, single)
    return ((x, y) for y in range(y0, y1 + 1) for x in range(x0, x1 + 1))


def _text(value, name, offset):
    if (not isinstance(value, str) or not value.strip() or value != value.strip()
            or any(ord(char) < 32 for char in value)):
        raise PlanValidationError(name + " must be nonempty text without surrounding whitespace or controls", offset)
    return value


def _number(value, name, offset, minimum=None, maximum=None):
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise PlanValidationError(name + " must be a finite number", offset)
    if isinstance(value, float) and not math.isfinite(value):
        raise PlanValidationError(name + " must be a finite number", offset)
    if ((minimum is not None and value < minimum)
            or (maximum is not None and value > maximum)):
        raise PlanValidationError(name + " is outside the supported range", offset)
    return value


def _finite_values(value, offset):
    if isinstance(value, float) and not math.isfinite(value):
        raise PlanValidationError("NaN and Infinity are not permitted in operations", offset)
    if isinstance(value, Mapping):
        for child in value.values():
            _finite_values(child, offset)
    elif isinstance(value, (list, tuple)):
        for child in value:
            _finite_values(child, offset)


def _shape(operation, offset):
    """Check bounded input shape; prefab/material existence remains native."""
    if not isinstance(operation, Mapping) or not isinstance(operation.get("kind"), str):
        raise PlanValidationError("operation must have a string kind", offset)
    kind = operation["kind"]
    if kind not in SUPPORTED_KINDS:
        raise PlanValidationError("unsupported operation kind: " + repr(kind), offset)
    _finite_values(operation, offset)
    if "all" in operation and kind not in {"clear", "clean_debris"}:
        raise PlanValidationError("all is only supported for clear and clean_debris offline", offset)

    if kind in {"build", "spawn", "plant", "connect", "store", "set"}:
        _text(operation.get("id"), "id", offset)
    if kind in {"clear", "clean_debris"}:
        if "all" in operation and not isinstance(operation["all"], bool):
            raise PlanValidationError("all must be a boolean", offset)
        if operation.get("all") is True:
            if any(key in operation for key in ("x", "y", "x0", "x1", "y0", "y1")):
                raise PlanValidationError("all:true cannot also specify coordinates", offset)
        else:
            _bounds(operation, offset)
        if kind == "clear" and "keepPrintingPod" in operation and not isinstance(operation["keepPrintingPod"], bool):
            raise PlanValidationError("keepPrintingPod must be a boolean", offset)
    elif kind not in {"simulation_speed", "grant_skill"}:
        _bounds(operation, offset, single=kind in {"spawn", "plant", "teleport", "connect", "store", "set"})

    if "massKg" in operation:
        _number(operation["massKg"], "massKg", offset, 0, 100_000)
    if "temperatureK" in operation:
        _number(operation["temperatureK"], "temperatureK", offset, 1, 10_000)
    if kind == "simulation_speed":
        _number(operation.get("rate"), "rate", offset, 1, 30)
    elif kind in {"teleport", "grant_skill"}:
        index = _integer(operation.get("index"), "index", offset)
        if not 0 <= index <= MAX_COORDINATE:
            raise PlanValidationError("index must be a nonnegative Int32 value", offset)
        if kind == "grant_skill":
            _text(operation.get("skill"), "skill", offset)
    elif kind == "build":
        if "material" in operation and "materials" in operation:
            raise PlanValidationError("build cannot specify both material and materials", offset)
        if "material" not in operation and "materials" not in operation:
            raise PlanValidationError("build requires explicit material or nonempty materials", offset)
        if "material" in operation:
            _text(operation["material"], "material", offset)
        if "materials" in operation:
            materials = operation["materials"]
            if not isinstance(materials, list) or not materials:
                raise PlanValidationError("materials must be a nonempty list of material ids", offset)
            for value in materials:
                _text(value, "materials entry", offset)
        if "orientation" in operation:
            _text(operation["orientation"], "orientation", offset)
    elif kind == "paint":
        _text(operation.get("element"), "element", offset)
        _number(operation.get("massKg"), "massKg", offset, 0, 100_000)
        _number(operation.get("temperatureK"), "temperatureK", offset, 1, 10_000)
        if "skipSolids" in operation and not isinstance(operation["skipSolids"], bool):
            raise PlanValidationError("skipSolids must be a boolean", offset)
    elif kind == "connect":
        parse_connections(operation.get("connections"), offset)
    elif kind == "fill_pipe":
        conduit = operation.get("conduit")
        if conduit not in ("gas", "liquid"):
            raise PlanValidationError("fill_pipe conduit must be gas or liquid", offset)
        _text(operation.get("element"), "element", offset)
        mass = _number(operation.get("massKg"), "massKg", offset, 0, 1 if conduit == "gas" else 10)
        if mass <= 0:
            raise PlanValidationError("fill_pipe massKg must be positive", offset)
    elif kind == "store":
        _text(operation.get("item"), "item", offset)
    elif kind == "set":
        for field in ("component", "member"):
            value = _text(operation.get(field), field, offset)
            if re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", value) is None:
                raise PlanValidationError(field + " must be an identifier", offset)
        if "value" not in operation or type(operation["value"]) not in (bool, int, float, str):
            raise PlanValidationError("set value must be a boolean, finite number, or string", offset)


def parse_connections(value, offset=None):
    """Accept named directions and the native-supported string '0' for zero."""
    if not isinstance(value, str):
        raise PlanValidationError("connections must be named direction text", offset)
    parts = [part.strip() for part in value.split(",")]
    if parts == ["0"]:
        return frozenset()
    if not parts or any(part not in DIRECTIONS for part in parts):
        raise PlanValidationError("invalid connections mask: " + repr(value), offset)
    if len(parts) != len(set(parts)):
        raise PlanValidationError("duplicate direction in connections mask", offset)
    return frozenset(parts)


def select_operations(data, stage=None):
    """Select a stage and earlier plan context without treating it as applied."""
    if not isinstance(data, Mapping):
        raise PlanValidationError("plan must be a JSON object of operation stages")
    stages = data.get("stages", data)
    if not isinstance(stages, Mapping) or not stages:
        raise PlanValidationError("stages must be a nonempty object")
    for name, operations in stages.items():
        if not isinstance(name, str) or not isinstance(operations, list):
            raise PlanValidationError("each stage must have a string name and operation list")
    if stage is None:
        return [op for operations in stages.values() for op in operations], [], "all"
    if stage not in stages:
        raise PlanValidationError("unknown stage: " + repr(stage))
    previous = []
    for name, operations in stages.items():
        if name == stage:
            return list(operations), previous, stage
        previous.extend(operations)
    raise AssertionError("selected stage was not found")


def validate_operations(operations, prior_operations=()):
    """Validate explicit final masks and ordering before any remote write.

    Earlier stages are planning context only, never evidence of live objects.
    A domain with connect operations must give every known conduit cell an
    explicit final mask.  Native bridge endpoints are not extra conduit cells.
    """
    if not isinstance(operations, (list, tuple)) or not isinstance(prior_operations, (list, tuple)):
        raise PlanValidationError("operations and prior_operations must be lists")
    nodes = {}
    masks = {}
    offsets = {}
    connecting = set()
    connected_here = set()
    new_cells = set()

    def visit(operation, offset, current):
        _shape(operation, offset)
        kind, prefab = operation["kind"], operation.get("id")
        if kind == "build":
            domain = CONDUIT_DOMAINS.get(prefab) or BRIDGE_DOMAINS.get(prefab)
            if domain is None:
                return
            if current and domain in connecting:
                raise PlanValidationError("all {} builds must precede its connects".format(domain), offset)
            if prefab in BRIDGE_DOMAINS:
                return
            for cell in _cells(operation, offset):
                key = (domain, cell)
                if current and key in new_cells:
                    raise PlanValidationError("duplicate conduit build at {} {}".format(domain, cell), offset)
                if current:
                    new_cells.add(key)
                nodes[key] = prefab
                # Rebuilding an existing planned conduit requires a new mask.
                masks.pop(key, None)
                offsets.pop(key, None)
                if len(nodes) > MAX_UTILITY_CELLS:
                    raise PlanValidationError("too many conduit cells", offset)
        elif kind == "connect":
            domain = CONDUIT_DOMAINS.get(prefab)
            if domain is None:
                raise PlanValidationError("unsupported connect id: " + repr(prefab), offset)
            cell = next(_cells(operation, offset, single=True))
            key = (domain, cell)
            mask = parse_connections(operation.get("connections"), offset)
            if nodes.get(key) != prefab:
                raise PlanValidationError("connect has no matching earlier conduit build at {}".format(cell), offset)
            if current and key in connected_here:
                raise PlanValidationError("duplicate final connect at {}".format(cell), offset)
            if current:
                connected_here.add(key)
                connecting.add(domain)
            masks[key] = mask
            offsets[key] = offset

    for i, operation in enumerate(prior_operations):
        visit(operation, "prior:" + str(i), False)
    for i, operation in enumerate(operations):
        visit(operation, i, True)

    for key, mask in masks.items():
        domain, (x, y) = key
        for direction in mask:
            dx, dy = DIRECTIONS[direction]
            neighbour = (domain, (x + dx, y + dy))
            if neighbour not in nodes:
                raise PlanValidationError("{} edge points to missing neighbour {}".format(direction, neighbour[1]), offsets[key])
            if neighbour not in masks:
                raise PlanValidationError("neighbour {} has no explicit final mask".format(neighbour[1]), offsets[key])
            if OPPOSITE[direction] not in masks[neighbour]:
                raise PlanValidationError("asymmetric connection {} -> {}".format(key[1], neighbour[1]), offsets[key])
    for domain, cell in nodes:
        if domain in connecting and (domain, cell) not in masks:
            raise PlanValidationError("{} cell {} has no explicit final mask".format(domain, cell))

    return {
        "plan_validated": True, "applied": False, "native_verified": False,
        "operations": len(operations), "connection_operations": len(connected_here),
        "conduit_cells": {domain: sum(key[0] == domain for key in nodes)
                          for domain in sorted({key[0] for key in nodes})},
        "validation_scope": "offline bounded operation shapes, ordering, and explicit final conduit graph; native objects, materials, and world bounds are unverified",
    }
