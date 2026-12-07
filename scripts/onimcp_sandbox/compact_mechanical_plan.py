"""Pure, temporary ONI mechanical-plan generator; never contacts the game.

The living core already occupies base-relative x0..26, y12..42.  Build
positions are the lower-left occupied cell.  Pipe masks come from explicit
path edges, never from automatic adjacency.  A bridge's crossed middle cell
belongs to the crossing network and is excluded from coolant priming.

The native catalog table is deliberately explicit.  This generator checks
geometry and masks; thermal balance, actual flow, and performance still
require running the installed game.
"""

from collections import defaultdict, deque


IDS = {
    "liquid": "LiquidConduit",
    "liquid_insulated": "InsulatedLiquidConduit",
    "liquid_radiant": "LiquidConduitRadiant",
    "gas": "GasConduit",
    "gas_insulated": "InsulatedGasConduit",
    "liquid_bridge": "LiquidConduitBridge",
    "wire": "WireRefined",
    "logic_wire": "LogicWire",
    "geyser": "GeyserGeneric_hot_water",
}

# Native catalog details are centralized; None would mark an unresolved item.
PENDING_CATALOG = {
    "bridge_down_orientation": "R90",  # Confirmed native Rotatable transform.
    "geyser_origin_from_lower_left": (1, 0),  # Native occupied offsets -1..2, 0..1.
    "liquid_valve": {"size": (1, 2), "input": (0, 0), "output": (0, 1)},
    "gas_filter_configuration": ("Filterable", "SelectedTag", "Hydrogen"),
    "hydrogen_overflow_logic": "NOT reservoir_low_fill OR battery_low_charge",
    "core_energy_ports": "Confirmed live; SpiceGrinder is passive and has no EnergyConsumer",
    "native_logic_ports": {
        "GasLogicValve:FlipV": (0, 1), "GasPump": (0, 1),
        "LogicTemperatureSensor": (0, 0), "LogicPressureSensorGas": (0, 0),
    },
    "logic_not_gate": {"size": (2, 1), "input": (0, 0), "output": (1, 0)},
}

SANITARY = [
    ("sink_lower", "WashSink", (16, 13)),
    ("toilet_lower", "FlushToilet", (20, 13)),
    ("sink_middle", "WashSink", (16, 18)),
    ("toilet_middle", "FlushToilet", (21, 18)),
    ("toilet_upper", "FlushToilet", (18, 38)),
]
SANITARY_PORTS = {
    "WashSink": {"water_in": (0, 0), "waste_out": (1, 1)},
    "FlushToilet": {"water_in": (0, 0), "waste_out": (1, 1)},
}

# Power offsets below are relative to the *occupied lower-left*, not origin.
# Confirmed entries are not guessed from similarly named liquid/gas ports.
CONFIRMED_POWER = {
    "GasPump": (0, 1),
    "LiquidPump": (0, 1),
    "Electrolyzer": (1, 0),
    "HydrogenGenerator": (2, 0),
    "SolarPanel": (3, 0),
    "GasFilter": (1, 0),
    "GasLogicValve:FlipV": (0, 0),
    "BatterySmart": (0, 0),
    "CO2Scrubber": (0, 0),
    "CookingStation": (1, 0),
    "Refrigerator": (0, 0),
    "ResearchCenter": (0, 0),
    "AdvancedResearchCenter": (1, 0),
    "MassageTable": (0, 0),
    "CeilingLight": (0, 0),
}
POWER_CANDIDATES = {}
CORE_SIZES = {
    "HydrogenGenerator": (4, 3), "BatterySmart": (2, 2),
    "CookingStation": (3, 2), "SpiceGrinder": (2, 3),
    "Refrigerator": (1, 2), "ResearchCenter": (2, 2),
    "AdvancedResearchCenter": (3, 3), "MassageTable": (2, 2),
    "CeilingLight": (1, 1),
}
CORE_POWER = [
    ("core_generator", "HydrogenGenerator", (1, 38)),
    ("core_battery", "BatterySmart", (5, 38)),
    ("core_grill", "CookingStation", (1, 33)),
    ("core_spice_grinder", "SpiceGrinder", (4, 33)),
    ("core_refrigerator", "Refrigerator", (6, 33)),
    ("core_research", "ResearchCenter", (16, 33)),
    ("core_advanced_research", "AdvancedResearchCenter", (18, 33)),
    ("core_massage", "MassageTable", (7, 18)),
    ("farm_light_a", "CeilingLight", (4, 31)),
    ("farm_light_b", "CeilingLight", (23, 31)),
]


def _line(a, b):
    x0, y0 = a
    x1, y1 = b
    if x0 != x1 and y0 != y1:
        raise ValueError("Only orthogonal path segments are allowed")
    dx = (x1 > x0) - (x1 < x0)
    dy = (y1 > y0) - (y1 < y0)
    return [(x0 + dx * i, y0 + dy * i)
            for i in range(abs(x1 - x0) + abs(y1 - y0) + 1)]


def _expand(points):
    points = list(points)
    if not points:
        return []
    result = [points[0]]
    for a, b in zip(points, points[1:]):
        result.extend(_line(a, b)[1:])
    return result


def _rect(x0, y0, x1, y1):
    return {(x, y) for y in range(y0, y1 + 1)
            for x in range(x0, x1 + 1)}


def _frame(x0, y0, x1, y1):
    return _rect(x0, y0, x1, y1) - _rect(x0 + 1, y0 + 1, x1 - 1, y1 - 1)


def _rectangles(cells):
    """Compact disjoint one-cell structure placements into rectangles."""
    remaining = set(cells)
    while remaining:
        x0, y0 = min(remaining, key=lambda p: (p[1], p[0]))
        x1 = x0
        while (x1 + 1, y0) in remaining:
            x1 += 1
        y1 = y0
        while all((x, y1 + 1) in remaining for x in range(x0, x1 + 1)):
            y1 += 1
        remaining -= _rect(x0, y0, x1, y1)
        yield x0, y0, x1, y1


class _Network:
    def __init__(self, name, element=None):
        self.name = name
        self.element = element
        self.nodes = set()
        self.edges = set()
        self.bridges = []
        self.paths = []

    def path(self, points, crossings=()):
        """Crossings are directional (input, middle, output) bridge triples."""
        expanded = _expand(points)
        crossing_map = {tuple(c): True for c in crossings}
        self.paths.append(list(expanded))
        i = 0
        while i < len(expanded):
            triple = tuple(expanded[i:i + 3])
            if len(triple) == 3 and triple in crossing_map:
                a, middle, b = triple
                self.nodes.update((a, b))
                self.bridges.append({"input": a, "middle": middle, "output": b})
                i += 2
                continue
            self.nodes.add(expanded[i])
            if i + 1 < len(expanded):
                self.nodes.add(expanded[i + 1])
                self.edges.add(frozenset((expanded[i], expanded[i + 1])))
            i += 1

    def neighbors(self):
        result = {p: set() for p in self.nodes}
        for edge in self.edges:
            a, b = tuple(edge)
            result[a].add(b)
            result[b].add(a)
        return result

    def masks(self):
        directions = [((0, 1), "Up"), ((1, 0), "Right"),
                      ((0, -1), "Down"), ((-1, 0), "Left")]
        result = {}
        for p, neighbors in self.neighbors().items():
            result[p] = ", ".join(name for (dx, dy), name in directions
                                 if (p[0] + dx, p[1] + dy) in neighbors)
        return result


def _bridge_triple(x, y, direction):
    dx, dy = direction
    return ((x - dx, y - dy), (x, y), (x + dx, y + dy))


def _bridge_build(bridge):
    a, b = bridge["input"], bridge["output"]
    if b[0] > a[0]:
        orientation = "Neutral"
    elif b[0] < a[0]:
        orientation = "FlipH"
    elif b[1] < a[1]:
        orientation = PENDING_CATALOG["bridge_down_orientation"]
    else:
        orientation = "R90" if PENDING_CATALOG["bridge_down_orientation"] == "R270" else "R270"
    return min(a[0], b[0]), min(a[1], b[1]), orientation


def make_mechanical_plan(ox, oy):
    """Return stages, native-port metadata, explicit masks and route checks.

    This only creates Python data.  It performs no I/O, imports no remote
    clients, and does not run a shell command or modify the living core.
    """
    if (not isinstance(ox, int) or isinstance(ox, bool)
            or not isinstance(oy, int) or isinstance(oy, bool)):
        raise TypeError("ox and oy must be integer coordinates")
    stages = {name: [] for name in (
        "structures", "equipment", "gas_pipes", "liquid_pipes",
        "power", "configure", "seed")}
    equipment = {}
    ports = {}
    required_existing_ids = set()
    candidates = []

    def pos(p):
        return {"x": ox + p[0], "y": oy + p[1]}

    def build(stage, prefab, p, material=None, orientation="Neutral"):
        op = {"kind": "build", "id": prefab, **pos(p)}
        if material:
            op["material"] = material
        if orientation != "Neutral":
            op["orientation"] = orientation
        stages[stage].append(op)

    def build_cells(prefab, cells, material):
        for x0, y0, x1, y1 in _rectangles(cells):
            stages["structures"].append({
                "kind": "build", "id": prefab, "material": material,
                "x0": ox + x0, "y0": oy + y0,
                "x1": ox + x1, "y1": oy + y1,
            })

    def device(name, prefab, p, size, device_ports=None, material="Steel",
               orientation="Neutral", existing=False, power=None,
               power_confirmed=True):
        data = {"id": prefab, **pos(p), "relative": list(p),
                "width": size[0], "height": size[1],
                "orientation": orientation, "existing": existing,
                "ports": {}}
        if not existing:
            build("equipment", prefab, p, material, orientation)
        else:
            required_existing_ids.add(prefab)
        for role, offset in (device_ports or {}).items():
            absolute = (p[0] + offset[0], p[1] + offset[1])
            data["ports"][role] = pos(absolute)
            ports[name + "." + role] = pos(absolute)
        if power is not None:
            pp = (p[0] + power[0], p[1] + power[1])
            data["power"] = pos(pp)
            data["power_relative"] = list(pp)
            data["power_confirmed"] = power_confirmed
            if not power_confirmed:
                candidates.append("Confirm power port: " + name)
        equipment[name] = data

    def set_member(name, component, member, value):
        d = equipment[name]
        stages["configure"].append({
            "kind": "set", "id": d["id"], "x": d["x"], "y": d["y"],
            "component": component, "member": member, "value": value,
        })

    # Enclose the battery shelves as well: bare batteries in a cleared vacuum
    # cannot transfer their waste heat into the cooling loop.
    insulation = (_frame(0, 0, 15, 5) | _frame(17, 0, 26, 10)
                  | _frame(27, 0, 37, 10) | _frame(37, 0, 43, 13))
    insulation |= _frame(11, 7, 15, 12)
    # Core's existing y12 airflow floor and its room boundary are preserved.
    insulation -= _rect(0, 12, 26, 42)
    ordinary = {(4, 6), (5, 6)}
    ordinary |= _rect(20, 5, 23, 5)  # Native geyser support above the sump.
    ordinary |= {(28, 1), (29, 1), (32, 1), (33, 1), (30, 7), (31, 7)}
    ordinary |= _rect(38, 4, 41, 4) | _rect(38, 7, 41, 7) | _rect(38, 10, 39, 10)
    ordinary |= _rect(0, 43, 41, 43)  # Solar support; no roof above panels.
    ordinary -= insulation
    build_cells("InsulationTile", insulation, "SuperInsulator")
    build_cells("Tile", ordinary, "Granite")
    backing = (_rect(1, 1, 14, 4) | _rect(18, 1, 25, 9)
               | _rect(28, 1, 36, 9) | _rect(38, 1, 42, 12)
               | _rect(12, 8, 14, 11)) - ordinary - insulation
    build_cells("ExteriorWall", backing, "Granite")

    for n, x in enumerate((1, 6, 11), 1):
        device("aetn_" + str(n), "MassiveHeatSink", (x, 1), (4, 4),
               {"gas_in": (1, 0)})
    for n, x in enumerate((2, 7, 9), 1):
        device("fuel_limit_" + str(n), "GasValve", (x, 8), (1, 2),
               {"gas_in": (0, 1), "gas_out": (0, 0)}, orientation="FlipV")
        device("fuel_gate_" + str(n), "GasLogicValve", (x, 6), (1, 2),
               {"gas_in": (0, 1), "gas_out": (0, 0), "logic_in": (0, 1)},
               orientation="FlipV", power=(0, 0))
    for n, p in enumerate(((5, 1), (5, 3), (10, 2)), 1):
        device("cold_sensor_" + str(n), "LogicTemperatureSensor", p, (1, 1),
               {"logic_out": (0, 0)})
    device("fresh_buffer", "LiquidReservoir", (4, 7), (2, 3),
           {"water_in": (1, 2), "water_out": (0, 0)})
    device("water_pump", "LiquidPump", (24, 2), (2, 2),
           {"water_out": (1, 1)}, power=(0, 1))
    device("service_water_limit", "LiquidValve", (18, 1), (1, 2),
           {"water_in": (0, 1), "water_out": (0, 0)}, orientation="FlipV")
    device("electrolyzer", "Electrolyzer", (32, 2), (2, 2),
           {"water_in": (0, 0)}, power=(1, 0))
    device("oxygen_pump", "GasPump", (28, 2), (2, 2),
           {"gas_out": (1, 1), "logic_in": (0, 1)}, power=(0, 1))
    device("hydrogen_pump", "GasPump", (30, 8), (2, 2),
           {"gas_out": (1, 1), "logic_in": (0, 1)}, power=(0, 1))
    device("hydrogen_filter", "GasFilter", (32, 9), (3, 1),
           {"gas_in": (0, 0), "hydrogen_out": (1, 0), "other_out": (2, 0)},
           power=(1, 0))
    device("hydrogen_buffer", "GasReservoir", (38, 1), (5, 3),
           {"gas_in": (3, 2), "gas_out": (2, 0), "logic_low_fill": (2, 0)})
    for name, p in (("oxygen_pressure", (29, 4)), ("hydrogen_pressure", (32, 8))):
        device(name, "LogicPressureSensorGas", p, (1, 1), {"logic_out": (0, 0)})
    device("generator_or", "LogicGateOR", (7, 39), (2, 2),
           {"input_battery": (0, 0), "input_overflow": (0, 1), "logic_out": (1, 0)},
           material="Copper")
    device("reservoir_not", "LogicGateNOT", (10, 40), (2, 1),
           {"logic_in": (1, 0), "logic_out": (0, 0)},
           material="Copper", orientation="FlipH")
    device("co2_scrubber", "CO2Scrubber", (12, 8), (2, 2),
           {"water_in": (0, 0), "waste_out": (1, 1)},
           power=CONFIRMED_POWER["CO2Scrubber"])
    for n, p in enumerate(((38, 5), (40, 5), (38, 8), (40, 8), (38, 11)), 1):
        device("battery_" + str(n), "BatterySmart", p, (2, 2),
               power=CONFIRMED_POWER["BatterySmart"])
    for n, x in enumerate((0, 7, 14, 21, 28, 35), 1):
        device("solar_" + str(n), "SolarPanel", (x, 44), (7, 3),
               material="Glass", power=(3, 0))
    for name, prefab, p in CORE_POWER:
        confirmed = prefab in CONFIRMED_POWER
        power = CONFIRMED_POWER.get(prefab, POWER_CANDIDATES.get(prefab))
        logic = {"logic_in": (0, 0)} if name == "core_generator" else (
            {"logic_out": (0, 0)} if name == "core_battery" else None)
        device(name, prefab, p, CORE_SIZES[prefab], logic, existing=True,
               power=power, power_confirmed=confirmed)
    for name, prefab, p in SANITARY:
        device(name, prefab, p, (2, 3), SANITARY_PORTS[prefab], existing=True)
    for x in list(range(1, 7)) + list(range(20, 26)):
        device("crop_" + str(x), "HydroponicFarm", (x, 27), (1, 1),
               {"water_in": (0, 0)}, existing=True)
    device("reed", "HydroponicFarm", (10, 27), (1, 1),
           {"waste_in": (0, 0)}, existing=True)

    # Gas subnet boundaries deliberately stop at native flow components.
    gas = {}
    def gas_net(name):
        gas[name] = _Network(name)
        return gas[name]
    gas_net("raw_hydrogen").path([(31, 9), (32, 9)])
    gas_net("filtered_hydrogen").path([(33, 9), (33, 8), (35, 8),
                                       (35, 4), (41, 4), (41, 3)])
    fuel = gas_net("stored_hydrogen")
    fuel.path([(40, 1), (40, 0), (16, 0), (16, 10), (0, 10), (0, 38), (1, 38)])
    for n, x in enumerate((2, 7, 9), 1):
        fuel.path([(x, 10), (x, 9)])
        gas_net("fuel_between_valves_" + str(n)).path([(x, 8), (x, 7)])
    gas_net("aetn_fuel_1").path([(2, 6), (2, 1)])
    gas_net("aetn_fuel_2").path([(7, 6), (7, 1)])
    gas_net("aetn_fuel_3").path([(9, 6), (9, 5), (12, 5), (12, 1)])
    oxygen = gas_net("oxygen")
    oxygen.path([(29, 3), (28, 3), (28, 12), (27, 12), (27, 13), (14, 13), (14, 41)])
    oxygen.path([(34, 9), (34, 12), (27, 12)])
    # The reserve's wild-plant dirt cells include (14,20) and (14,30).
    # Vents must occupy open shaft cells rather than those solid pedestals.
    for n, y in enumerate((14, 19, 24, 29, 34, 39), 1):
        device("oxygen_vent_" + str(n), "GasVent", (14, y), (1, 1),
               {"gas_in": (0, 0)})

    fresh = _Network("fresh", "Water")
    waste = _Network("waste", "DirtyWater")
    coolant = _Network("coolant", "DirtyWater")
    liquid = {n.name: n for n in (fresh, waste, coolant)}
    fresh.path([(25, 3), (26, 3), (26, 2), (32, 2)])
    # The adjacent valve input/output remain separate external conduit ends.
    fresh.path([(25, 3), (18, 3), (18, 2)])
    fresh.path([(18, 1), (18, 0), (9, 0), (9, 1)])
    fresh.path([(9, 1), (1, 1), (1, 2), (9, 2), (9, 3),
                (1, 3), (1, 4), (9, 4), (9, 5),
                (3, 5), (3, 10), (5, 10), (5, 9)])
    fresh.path([(4, 7), (6, 7), (6, 38)])
    fresh.path([(6, 7), (6, 6), (12, 6), (12, 8)])
    fresh.path([(6, 27), (1, 27)])
    fresh.path([(6, 29), (20, 29), (20, 27), (25, 27)],
               [_bridge_triple(10, 29, (1, 0))])
    fresh.path([(6, 13), (20, 13)], [
        _bridge_triple(10, 13, (1, 0)),
        _bridge_triple(14, 13, (1, 0)),
    ])
    fresh.path([(6, 18), (21, 18)], [_bridge_triple(10, 18, (1, 0))])
    fresh.path([(6, 38), (18, 38)], [_bridge_triple(10, 38, (1, 0))])
    waste.path([(13, 9), (10, 9), (10, 39)])
    waste.path([(21, 14), (10, 14)], [_bridge_triple(14, 14, (-1, 0))])
    waste.path([(22, 19), (10, 19)])
    waste.path([(19, 39), (10, 39)])

    # The battery enclosure is visited between SPOM and living-core cooling.
    coolant_route = [
        (16, 1), (14, 1), (11, 1), (11, 2), (14, 2),
        (14, 3), (11, 3), (11, 4), (14, 4), (15, 4),
        (15, 11), (28, 11), (28, 4), (36, 4), (36, 6),
        (29, 6), (29, 9), (36, 9), (36, 12), (38, 12),
        (38, 5), (42, 5), (42, 14), (27, 14), (27, 43),
        (26, 43), (26, 41), (0, 41), (0, 36), (26, 36),
        (26, 31), (0, 31), (0, 26), (26, 26), (26, 21),
        (0, 21), (0, 16), (14, 16), (14, 12), (16, 12), (16, 1),
    ]
    # At the self-crossing, bridge the horizontal outbound pipe over the
    # vertical return.  Every bridge then uses confirmed Neutral/FlipH
    # orientations; no unverified R90/R270 behavior is required.
    cool_crossings = [_bridge_triple(16, 11, (1, 0))]
    for y in (16, 21, 26, 31, 36):
        dx = -1 if y in (21, 31) else 1
        for x in (6, 10):
            cool_crossings.append(_bridge_triple(x, y, (dx, 0)))
    coolant.path(coolant_route, cool_crossings)

    def network_conflicts(networks):
        found = []
        items = list(networks.items())
        for i, (a, ga) in enumerate(items):
            for b, gb in items[i + 1:]:
                for p in sorted(ga.nodes & gb.nodes):
                    found.append({"a": a, "b": b, **pos(p)})
        return found

    gas_conflicts = network_conflicts(gas)
    liquid_conflicts = network_conflicts(liquid)
    if gas_conflicts or liquid_conflicts:
        raise AssertionError({"gas_conflicts": gas_conflicts,
                              "liquid_conflicts": liquid_conflicts})

    # A branch or second circuit would leave part of this pump-free loop
    # stagnant.  Treat each bridge as its real input-to-output connection.
    coolant_graph = coolant.neighbors()
    for bridge in coolant.bridges:
        a, b = bridge["input"], bridge["output"]
        coolant_graph[a].add(b)
        coolant_graph[b].add(a)
    remaining = set(coolant_graph)
    reached = set()
    queue = deque([next(iter(remaining))])
    while queue:
        p = queue.popleft()
        if p in reached:
            continue
        reached.add(p)
        queue.extend(coolant_graph[p] - reached)
    coolant_single_cycle = (reached == remaining
                            and all(len(v) == 2 for v in coolant_graph.values()))
    if not coolant_single_cycle:
        raise AssertionError("Coolant must be exactly one continuous, unbranched circuit")

    pipe_ids = {"gas": {}, "liquid": {}}
    bridge_metadata = []
    def emit_network(net, stage, domain):
        for p in sorted(net.nodes, key=lambda z: (z[1], z[0])):
            radiant = domain == "liquid" and (
                (net.name == "fresh" and 1 <= p[0] <= 9 and 1 <= p[1] <= 4)
                or (net.name == "coolant" and (
                    (11 <= p[0] <= 14 and 1 <= p[1] <= 4)
                    or (28 <= p[0] <= 36 and 4 <= p[1] <= 9)
                    or (38 <= p[0] <= 42 and 5 <= p[1] <= 12)
                    or (1 <= p[0] <= 25 and p[1] in (16, 21, 26, 31, 36, 41)))))
            prefab = IDS["liquid_radiant"] if radiant else IDS[domain + "_insulated"]
            material = "Aluminum" if radiant else "SuperInsulator"
            if p in pipe_ids[domain] and pipe_ids[domain][p] != prefab:
                raise AssertionError("Multiple pipe types assigned at one cell")
            pipe_ids[domain][p] = prefab
            build(stage, prefab, p, material)
        # Use the actual placed pipe's id in every mask call.
        for p, mask in sorted(net.masks().items(), key=lambda item: (item[0][1], item[0][0])):
            stages[stage].append({"kind": "connect", "id": pipe_ids[domain][p],
                                  **pos(p), "connections": mask})
        for b in net.bridges:
            x, y, orientation = _bridge_build(b)
            build(stage, IDS["liquid_bridge"], (x, y), "SuperInsulator", orientation)
            bridge_metadata.append({
                "network": net.name, "id": IDS["liquid_bridge"],
                **pos((x, y)), "orientation": orientation,
                "input": pos(b["input"]), "crossed_cell": pos(b["middle"]),
                "output": pos(b["output"]),
            })

    for net in gas.values():
        emit_network(net, "gas_pipes", "gas")
    for net in liquid.values():
        emit_network(net, "liquid_pipes", "liquid")

    # The bridge prefab marks both endpoint cells on the native
    # LiquidConduitConnection layer.  A normal liquid pipe may share a cell
    # with an equipment port, but a bridge endpoint cannot share that layer
    # with another bridge endpoint or an equipment input/output.
    liquid_port_roles = {"water_in", "water_out", "waste_in", "waste_out"}
    connection_occupants = defaultdict(list)
    for name, d in equipment.items():
        for role, point in d["ports"].items():
            if role in liquid_port_roles:
                connection_occupants[(point["x"], point["y"])].append(name + "." + role)
    for i, bridge in enumerate(bridge_metadata):
        for role in ("input", "output"):
            point = bridge[role]
            connection_occupants[(point["x"], point["y"])].append(
                "bridge_" + str(i) + "." + role + "[" + bridge["network"] + "]")
    bridge_endpoint_conflicts = [
        {"x": p[0], "y": p[1], "occupants": occupants}
        for p, occupants in sorted(connection_occupants.items())
        if len(occupants) > 1 and any(n.startswith("bridge_") for n in occupants)
    ]
    if bridge_endpoint_conflicts:
        raise AssertionError({"bridge_endpoint_conflicts": bridge_endpoint_conflicts})
    # Creating an adjacent native conduit may change automatic connection
    # masks.  Freeze the final graph only after every pipe and bridge exists.
    for stage in ("gas_pipes", "liquid_pipes"):
        stages[stage].sort(key=lambda op: op["kind"] == "connect")

    # One refined-wire grid.  Verify actual installed maximum loads before use.
    power = _Network("power")
    power.path([(30, 2), (30, 44)])
    power.path([(3, 44), (38, 44)])
    for d in equipment.values():
        if "power_relative" in d:
            p = tuple(d["power_relative"])
            power.path([(30, p[1]), p])
    for p in sorted(power.nodes, key=lambda z: (z[1], z[0])):
        build("power", IDS["wire"], p, "Copper")
    for p, mask in sorted(power.masks().items(), key=lambda item: (item[0][1], item[0][0])):
        stages["power"].append({"kind": "connect", "id": IDS["wire"],
                                **pos(p), "connections": mask})

    # Signals intentionally stay independent even where adjacent native gate
    # ports are one cell apart.  Their final masks prevent feedback/bypasses.
    logic_routes = {
        "aetn_1_temperature": [(5, 1), (2, 1), (2, 7)],
        "aetn_2_temperature": [(5, 3), (7, 3), (7, 7)],
        "aetn_3_temperature": [(10, 2), (10, 7), (9, 7)],
        "oxygen_pressure": [(29, 4), (28, 4), (28, 3)],
        "hydrogen_pressure": [(32, 8), (32, 7), (30, 7), (30, 9)],
        "battery_low_charge": [(5, 38), (5, 39), (7, 39)],
        "reservoir_low_fill": [(40, 1), (43, 1), (43, 42), (11, 42), (11, 40)],
        "reservoir_high_fill": [(10, 40), (7, 40)],
        "generator_enabled": [(8, 39), (8, 37), (1, 37), (1, 38)],
    }
    logic = {}
    for name, route in logic_routes.items():
        net = _Network(name)
        net.path(route)
        logic[name] = net
    logic_conflicts = network_conflicts(logic)
    if logic_conflicts:
        raise AssertionError({"logic_conflicts": logic_conflicts})
    for net in logic.values():
        for p in sorted(net.nodes, key=lambda z: (z[1], z[0])):
            build("power", IDS["logic_wire"], p, "Copper")
        for p, mask in sorted(net.masks().items(), key=lambda item: (item[0][1], item[0][0])):
            stages["power"].append({"kind": "connect", "id": IDS["logic_wire"],
                                    **pos(p), "connections": mask})
    stages["power"].sort(key=lambda op: op["kind"] == "connect")

    for n in (1, 2, 3):
        set_member("fuel_limit_" + str(n), "Valve", "CurrentFlow", 0.01)
        set_member("cold_sensor_" + str(n), "LogicTemperatureSensor", "Threshold", 298.15)
        set_member("cold_sensor_" + str(n), "LogicTemperatureSensor", "ActivateAboveThreshold", True)
    set_member("service_water_limit", "Valve", "CurrentFlow", 0.5)
    for name in ("oxygen_pressure", "hydrogen_pressure"):
        set_member(name, "LogicPressureSensor", "Threshold", 0.5)
        set_member(name, "LogicPressureSensor", "ActivateAboveThreshold", True)
    for name in ["core_battery"] + ["battery_" + str(n) for n in range(1, 6)]:
        set_member(name, "BatterySmart", "ActivateValue", 80.0)
        set_member(name, "BatterySmart", "DeactivateValue", 20.0)
    # SmartReservoir uses the reverse naming of BatterySmart: green below
    # the low threshold, red above the high threshold.  The NOT gate below
    # turns that into the required high-fill fuel-burning request.
    set_member("hydrogen_buffer", "SmartReservoir", "ActivateValue", 20.0)
    set_member("hydrogen_buffer", "SmartReservoir", "DeactivateValue", 80.0)

    if PENDING_CATALOG["gas_filter_configuration"] is not None:
        component, member, value = PENDING_CATALOG["gas_filter_configuration"]
        set_member("hydrogen_filter", component, member, value)

    def paint(element, mass, temp, bounds):
        x0, y0, x1, y1 = bounds
        stages["seed"].append({
            "kind": "paint", "element": element, "massKg": mass,
            "temperatureK": temp, "skipSolids": True,
            "x0": ox + x0, "y0": oy + y0,
            "x1": ox + x1, "y1": oy + y1,
        })

    paint("Hydrogen", 2.0, 298.15, (1, 1, 14, 4))
    paint("Water", 937.5, 368.15, (18, 1, 25, 4))  # 32 cells = 30 tonnes.
    paint("Oxygen", 1.5, 298.15, (28, 1, 36, 7))
    paint("Hydrogen", 1.0, 298.15, (28, 8, 36, 9))
    paint("Oxygen", 1.5, 298.15, (38, 1, 42, 12))
    paint("Oxygen", 1.5, 298.15, (12, 8, 14, 11))
    for name, item, mass, temp in (
            ("hydrogen_buffer", "Hydrogen", 50.0, 298.15),
            ("fresh_buffer", "Water", 500.0, 298.15),
            ("core_refrigerator", "BerrySludge", 7.0, 274.15)):
        d = equipment[name]
        stages["seed"].append({"kind": "store", "id": d["id"],
                                "x": d["x"], "y": d["y"],
                                "item": item, "massKg": mass, "temperatureK": temp})

    # Prime only coolant-owned cells.  Bridge middle cells owned by clean or
    # waste pipes must never be included, even though the route crosses them.
    ordered_coolant = []
    seen = set()
    for p in _expand(coolant_route):
        if p in coolant.nodes and p not in seen:
            ordered_coolant.append(p)
            seen.add(p)
    primed = ordered_coolant[:int(len(ordered_coolant) * 0.90)]
    for p in primed:
        stages["seed"].append({"kind": "fill_pipe", "conduit": "liquid",
                               "element": "DirtyWater", "massKg": 10.0,
                               "temperatureK": 298.15, **pos(p)})
    offset = PENDING_CATALOG["geyser_origin_from_lower_left"]
    stages["seed"].append({"kind": "spawn", "id": IDS["geyser"],
                            **pos((20 + offset[0], 6 + offset[1])),
                            "temperatureK": 368.15})

    def describe_network(net, domain):
        return {
            "element": net.element,
            "members": [pos(p) for p in sorted(net.nodes, key=lambda z: (z[1], z[0]))],
            "connections": [{**pos(p), "id": pipe_ids[domain][p], "connections": mask}
                            for p, mask in sorted(net.masks().items(), key=lambda item: (item[0][1], item[0][0]))],
            "bridges": [b for b in bridge_metadata if b["network"] == net.name],
        }

    known_water_inputs = {(32, 2), (12, 8), (5, 9), (18, 2)}
    known_water_inputs |= {(x, 27) for x in list(range(1, 7)) + list(range(20, 26))}
    known_water_inputs |= {p for _, _, p in SANITARY}
    if coolant.nodes & known_water_inputs or waste.nodes & known_water_inputs:
        raise AssertionError("Wrong-liquid network touches a verified clean-water input")
    if (10, 27) not in waste.nodes or (10, 27) in fresh.nodes | coolant.nodes:
        raise AssertionError("Reed supply is not exclusively on the consumptive waste network")

    # New main-layer machinery must not overlap another newly placed machine.
    occupancy = defaultdict(list)
    for name, d in equipment.items():
        if d["existing"] or d["id"] == "GasVent":
            continue
        x, y = d["relative"]
        for p in _rect(x, y, x + d["width"] - 1, y + d["height"] - 1):
            occupancy[p].append(name)
    equipment_overlaps = [{**pos(p), "names": names} for p, names in occupancy.items() if len(names) > 1]
    if equipment_overlaps:
        raise AssertionError({"equipment_overlaps": equipment_overlaps})

    required_ids = sorted(required_existing_ids | {
        op["id"] for operations in stages.values() for op in operations if "id" in op})
    required_elements = sorted({op[k] for operations in stages.values() for op in operations
                                for k in ("element", "material") if k in op})
    pending = [key for key, value in PENDING_CATALOG.items() if value is None]
    if any(b["input"]["y"] != b["output"]["y"] for b in bridge_metadata):
        pending += ["Live-confirm vertical bridge orientation"]
    pending += candidates
    return {
        "origin": {"x": ox, "y": oy},
        "bounds": {"x0": ox, "y0": oy, "x1": ox + 43, "y1": oy + 46},
        "coordinate_convention": "build lower-left; spawn native origin",
        "stages": stages,
        "required_ids": required_ids,
        "required_elements": required_elements,
        "required_item_ids": ["BerrySludge"],
        "equipment": equipment,
        "ports": ports,
        "liquid_networks": {name: describe_network(net, "liquid") for name, net in liquid.items()},
        "gas_networks": {name: describe_network(net, "gas") for name, net in gas.items()},
        "logic_networks": {
            name: {
                "members": [pos(p) for p in sorted(net.nodes, key=lambda z: (z[1], z[0]))],
                "connections": [{**pos(p), "id": IDS["logic_wire"], "connections": mask}
                                for p, mask in sorted(net.masks().items(), key=lambda item: (item[0][1], item[0][0]))],
            }
            for name, net in logic.items()
        },
        "bridges": bridge_metadata,
        "checks": {
            "gas_network_conflicts": gas_conflicts,
            "liquid_network_conflicts": liquid_conflicts,
            "logic_network_conflicts": logic_conflicts,
            "equipment_overlaps": equipment_overlaps,
            "bridge_endpoint_conflicts": bridge_endpoint_conflicts,
            "verified_clean_water_inputs_on_fresh_network": all(p in fresh.nodes for p in known_water_inputs),
            "coolant_primed_cells": len(primed),
            "coolant_primed_mass_kg": len(primed) * 10.0,
            "coolant_empty_cells": len(coolant.nodes) - len(primed),
            "bridge_count": len(bridge_metadata),
            "coolant_is_one_unbranched_cycle": coolant_single_cycle,
            "pipe_masks_follow_all_pipe_and_bridge_builds": True,
            "all_bridges_use_confirmed_horizontal_orientations": all(
                b["orientation"] in ("Neutral", "FlipH") for b in bridge_metadata),
            "existing_core_structure_modified": False,
            "geyser_native_spawn_anchor_confirmed": True,
        },
        "pending_checks": pending,
        "plan_validated": not pending,
        "applied": False,
        "native_verified": False,
        "automation_requirements": [
            {"source": "cold_sensor_1", "target": "fuel_gate_1"},
            {"source": "cold_sensor_2", "target": "fuel_gate_2"},
            {"source": "cold_sensor_3", "target": "fuel_gate_3"},
            {"source": "oxygen_pressure", "target": "oxygen_pump"},
            {"source": "hydrogen_pressure", "target": "hydrogen_pump"},
            {"sources_or": ["core_battery_low_charge", "hydrogen_buffer_high_fill"],
             "target": "core_generator"},
        ],
        "water_valve_requirement": {
            "network": "fresh", "reserved_column": ox + 18,
            "reserved_y0": oy + 1, "reserved_y1": oy + 2,
            "flow_kg_s": 0.5,
            "note": "Native FlipV LiquidValve; its adjacent external input/output have no bypass edge.",
        },
        "verification_points": {
            "fresh_chiller_out": pos((9, 4)),
            "fresh_buffer": pos((4, 7)),
            "oxygen_pump_out": pos((29, 3)),
            "coolant_chiller_out": pos((14, 4)),
            "coolant_return": pos((16, 2)),
            "reed_input": pos((10, 27)),
            "hot_sump": pos((21, 2)),
        },
    }


def main(argv=None):
    """Generate locally; writing requires --output and never applies a plan."""
    import argparse
    import json
    from pathlib import Path

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--origin-x", type=int, default=58)
    parser.add_argument("--origin-y", type=int, default=112)
    parser.add_argument("--output", type=Path, help="explicit path for the generated JSON plan")
    args = parser.parse_args(argv)
    plan = make_mechanical_plan(args.origin_x, args.origin_y)
    summary = {
        "origin": plan["origin"], "plan_validated": plan["plan_validated"],
        "applied": False, "native_verified": False,
        "stage_operations": {name: len(operations) for name, operations in plan["stages"].items()},
        "checks": plan["checks"],
    }
    if args.output is not None:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(json.dumps(plan, ensure_ascii=False, indent=2), encoding="utf-8")
        summary["output"] = str(args.output.resolve())
    print(json.dumps(summary, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
