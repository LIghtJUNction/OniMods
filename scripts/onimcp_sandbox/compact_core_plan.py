"""Pure plan generator for the adopted 27 by 31 ONI living core.

No game, filesystem, network, or repository operations occur on import or call.
All returned coordinates are absolute after applying (ox, oy), and all build
coordinates identify the lower-left occupied cell, not a native prefab anchor.
Room names are RoomTypes field names; resolve their current .Id at runtime.
Native IDs, dimensions, tags, and material choices require live-catalog checks.
"""


# Explicit choices from the current native config material categories. Keep
# this map exhaustive: DefaultElements can choose a material that melts at
# construction temperature (for example SolidViscoGel for a LuxuryBed).
BUILD_MATERIALS = {
    **dict.fromkeys(("Bed", "ExteriorWall", "FlowerVase", "ItemPedestal",
                     "Ladder", "MassageTable", "MedicalCot", "ParkSign",
                     "Refrigerator", "Tile", "WashBasin", "WaterCooler"), "Granite"),
    **dict.fromkeys(("AdvancedResearchCenter", "CeilingLight", "CookingStation",
                     "DiningTable", "Door", "FarmStation", "FlushToilet",
                     "GasPermeableMembrane", "Headquarters", "HydrogenGenerator",
                     "HydroponicFarm", "RanchStation", "ResearchCenter",
                     "SpiceGrinder", "WashSink"), "CopperOre"),
    "BatterySmart": "Iron",
    "InsulationTile": "SuperInsulator",
    "LuxuryBed": "Polypropylene",
    "MultiMinionDiningTable": "WoodLog",
}


def _rectangles(cells):
    """Partition a set of one-cell positions into disjoint rectangles."""
    remaining = set(cells)
    while remaining:
        x0, y0 = min(remaining, key=lambda p: (p[1], p[0]))
        x1 = x0
        while (x1 + 1, y0) in remaining:
            x1 += 1
        y1 = y0
        while all((x, y1 + 1) in remaining for x in range(x0, x1 + 1)):
            y1 += 1
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                remaining.remove((x, y))
        yield x0, y0, x1, y1


def make_core_plan(ox, oy):
    """Return structure/furniture/plants stages and verification metadata.

    Supported operations use the agreed native-tool schema:
      build: kind, id, x/y or inclusive rectangle, explicit material
      paint: kind, element, massKg, temperatureK, rectangle, skipSolids
      plant: kind, id, x/y of the native PlantablePlot container
      spawn: kind, id, x/y of the spawned plant's bottom occupied cell

    The mechanical basement, utility piping, wiring, external access, initial
    duplicant relocation, actual critters, and pedestal deposit are separate.
    """
    if (not isinstance(ox, int) or isinstance(ox, bool)
            or not isinstance(oy, int) or isinstance(oy, bool)):
        raise TypeError("ox and oy must be integer grid coordinates")

    stages = {"structure": [], "furniture": [], "plants": []}

    def build(stage, prefab, x, y, material=None):
        op = {"kind": "build", "id": prefab, "x": ox + x, "y": oy + y}
        op["material"] = material if material is not None else BUILD_MATERIALS[prefab]
        stages[stage].append(op)

    def build_cells(stage, prefab, cells, material=None):
        for x0, y0, x1, y1 in _rectangles(cells):
            op = {"kind": "build", "id": prefab}
            if x0 == x1 and y0 == y1:
                op.update(x=ox + x0, y=oy + y0)
            elif y0 == y1:
                op.update(x0=ox + x0, x1=ox + x1, y=oy + y0)
            elif x0 == x1:
                op.update(x=ox + x0, y0=oy + y0, y1=oy + y1)
            else:
                op.update(x0=ox + x0, y0=oy + y0,
                          x1=ox + x1, y1=oy + y1)
            op["material"] = material if material is not None else BUILD_MATERIALS[prefab]
            stages[stage].append(op)

    def paint(stage, element, mass, x0, y0, x1, y1, skip_solids):
        stages[stage].append({
            "kind": "paint", "element": element,
            "massKg": mass, "temperatureK": 298.15,
            "x0": ox + x0, "y0": oy + y0,
            "x1": ox + x1, "y1": oy + y1,
            "skipSolids": skip_solids,
        })

    # The natural planting supports must never receive a Tile first.
    dirt_cells = {(8, 0), (10, 0), (12, 3), (14, 8), (12, 13), (14, 18)}
    hydro_food = {(x, 15) for x in range(1, 7)}
    hydro_food.update((x, 15) for x in range(20, 26))
    hydro_reed = {(10, 15)}
    hydro_cells = hydro_food | hydro_reed
    membrane_cells = {(x, 0) for x in range(12, 15)}

    door_bases = [(x, y) for y in (1, 6, 11, 16, 21, 26)
                  for x in (11, 15)]
    door_bases += [(7, 1), (22, 1), (6, 6), (19, 6), (7, 26), (20, 26)]
    door_cells = {(x, y + dy) for x, y in door_bases for dy in (0, 1)}

    outer = {(x, y) for y in range(31) for x in (0, 26)}
    outer.update((x, y) for x in range(27) for y in (0, 30))
    outer -= dirt_cells | membrane_cells

    inner = {(x, y) for x in (11, 15) for y in range(1, 30)}
    for y in (5, 10, 15, 20, 25):
        inner.update((x, y) for x in range(1, 12))
        inner.update((x, y) for x in range(15, 26))
    for wall_x, floor_y in ((7, 0), (22, 0), (6, 5), (19, 5), (7, 25), (20, 25)):
        inner.update((wall_x, y) for y in range(floor_y + 1, floor_y + 5))
    inner -= door_cells | dirt_cells | hydro_cells

    build_cells("structure", "InsulationTile", outer, "SuperInsulator")
    build_cells("structure", "Tile", inner, "Granite")
    build_cells("structure", "GasPermeableMembrane", membrane_cells)
    build_cells("structure", "HydroponicFarm", hydro_cells)
    for x, y in sorted(dirt_cells, key=lambda p: (p[1], p[0])):
        paint("structure", "Dirt", 1000.0, x, y, x, y, False)

    # Back every future air/door cell; omit solid front-layer foundations.
    # This includes the private bedroom and all cells exposed to space.
    solid_cells = outer | inner | dirt_cells | hydro_cells | membrane_cells
    backing = {(x, y) for y in range(1, 30) for x in range(1, 26)} - solid_cells
    build_cells("structure", "ExteriorWall", backing, "Granite")
    for x, y in door_bases:
        build("structure", "Door", x, y)
    build_cells("structure", "Ladder", {(13, y) for y in range(1, 30)})

    furniture = [
        # Ground floor: private bedroom, park, plumbed bathroom, barracks.
        ("LuxuryBed", 1, 1), ("FlowerVase", 5, 1), ("FlowerVase", 6, 1),
        ("ParkSign", 9, 1),
        ("WashSink", 16, 1), ("FlushToilet", 20, 1), ("Bed", 23, 1),
        # Bedroom/massage, and hospital with a separate mess/wash vestibule.
        ("LuxuryBed", 1, 6), ("FlowerVase", 5, 6),
        ("MassageTable", 7, 6), ("FlowerVase", 10, 6),
        ("WashSink", 16, 6), ("DiningTable", 18, 6),
        ("DiningTable", 20, 6), ("FlushToilet", 21, 6), ("MedicalCot", 23, 6),
        # Separate banquet and great halls.
        ("MultiMinionDiningTable", 1, 11), ("WaterCooler", 6, 11),
        ("FlowerVase", 8, 11), ("ItemPedestal", 9, 11),
        ("DiningTable", 16, 11), ("WaterCooler", 17, 11), ("FlowerVase", 19, 11),
        # Two six-plant greenhouses; the reed occupies the spare x10 column.
        ("FarmStation", 8, 16), ("FarmStation", 16, 16),
        ("CeilingLight", 4, 19), ("CeilingLight", 23, 19),
        # Kitchen and laboratory. Headquarters is a catalog-checked candidate.
        ("CookingStation", 1, 21), ("SpiceGrinder", 4, 21), ("Refrigerator", 6, 21),
        ("ResearchCenter", 16, 21), ("AdvancedResearchCenter", 18, 21),
        ("Headquarters", 22, 21),
        # Power/recreation, and latrine/ranch.
        ("HydrogenGenerator", 1, 26), ("BatterySmart", 5, 26),
        ("WaterCooler", 8, 26), ("FlowerVase", 10, 26),
        ("WashBasin", 16, 26), ("FlushToilet", 18, 26),
        ("RanchStation", 21, 26),
        # The central passage itself is the nature reserve.
        ("ParkSign", 12, 1),
    ]
    for prefab, x, y in furniture:
        build("furniture", prefab, x, y)

    # Oxygen is the first operation in the plant stage, after solid supports.
    paint("plants", "Oxygen", 1.5, 1, 1, 25, 29, True)
    for x, y in sorted(hydro_food, key=lambda p: (p[1], p[0])):
        stages["plants"].append({
            "kind": "plant", "id": "PrickleFlower", "x": ox + x, "y": oy + y,
        })
    stages["plants"].append({
        "kind": "plant", "id": "BasicFabricPlant", "x": ox + 10, "y": oy + 15,
    })
    pot_cells = [(x, y) for prefab, x, y in furniture if prefab == "FlowerVase"]
    for x, y in pot_cells:
        stages["plants"].append({
            "kind": "plant", "id": "PrickleGrass", "x": ox + x, "y": oy + y,
        })
    for x, y in sorted(dirt_cells, key=lambda p: (p[1], p[0])):
        stages["plants"].append({
            "kind": "spawn", "id": "PrickleGrass", "x": ox + x, "y": oy + y + 1,
        })

    # label, RoomTypes field, x0, y0, x1, y1, actual area, minimum, maximum.
    rooms = [
        ("PrivateBedroom", "PrivateBedroom", 1, 1, 6, 4, 24, 24, 64),
        ("Park", "Park", 8, 1, 10, 4, 12, 12, 64),
        ("PlumbedBathroom", "PlumbedBathroom", 16, 1, 21, 4, 24, 12, 64),
        ("Barracks", "Barracks", 23, 1, 25, 4, 12, 12, 64),
        ("Bedroom", "Bedroom", 1, 6, 5, 9, 20, 12, 64),
        ("MassageClinic", "MassageClinic", 7, 6, 10, 9, 16, 12, 64),
        ("MessHall", "MessHall", 16, 6, 18, 9, 12, 12, 64),
        ("Hospital", "Hospital", 20, 6, 25, 9, 24, 12, 96),
        ("BanquetHall", "BanquetHall", 1, 11, 10, 14, 40, 32, 120),
        ("GreatHall", "GreatHall", 16, 11, 25, 14, 40, 32, 120),
        ("FarmA", "Farm", 1, 16, 10, 19, 40, 12, 96),
        ("FarmB", "Farm", 16, 16, 25, 19, 40, 12, 96),
        ("Kitchen", "Kitchen", 1, 21, 10, 24, 40, 12, 96),
        ("Laboratory", "Laboratory", 16, 21, 25, 24, 40, 32, 120),
        ("PowerPlant", "PowerPlant", 1, 26, 6, 29, 24, 12, 120),
        ("RecRoom", "RecRoom", 8, 26, 10, 29, 12, 12, 96),
        ("Latrine", "Latrine", 16, 26, 19, 29, 16, 12, 64),
        ("CreaturePen", "CreaturePen", 21, 26, 25, 29, 20, 12, 96),
        ("NatureReserve", "NatureReserve", 12, 1, 14, 29, 83, 32, 120),
    ]
    expected = []
    for label, field, x0, y0, x1, y1, area, minimum, maximum in rooms:
        expected.append({
            "name": label, "expected_type": field, "room_type_field": field,
            "x0": ox + x0, "y0": oy + y0, "x1": ox + x1, "y1": oy + y1,
            "area_expected": area, "area_min": minimum, "area_max": maximum,
            "probe": {"x": ox + (x0 + x1) // 2, "y": oy + y1},
        })

    required_ids = sorted({op["id"] for ops in stages.values() for op in ops if "id" in op})
    required_elements = sorted({op[k] for ops in stages.values() for op in ops
                                for k in ("element", "material") if k in op})
    return {
        "applied": False,
        "native_verified": False,
        "origin": {"x": ox, "y": oy},
        "bounds": {"x0": ox, "y0": oy, "x1": ox + 26, "y1": oy + 30},
        "coordinate_convention": "occupied_footprint_lower_left",
        "stages": stages,
        "required_ids": required_ids,
        "required_elements": required_elements,
        "room_expected": expected,
        "door_bases": [{"x": ox + x, "y": oy + y} for x, y in door_bases],
        "natural_supports": [{"x": ox + x, "y": oy + y}
                             for x, y in sorted(dirt_cells, key=lambda p: (p[1], p[0]))],
        "population_capacity": 3,
        "domestic_food_plants": 12,
        "reed_plants": 1,
        "potted_decor_plants": len(pot_cells),
        "wild_plants": {"NatureReserve": 4, "Park": 2},
        "candidate_checks": [
            "Verify every required_id and native footprint before any build stage.",
            "Headquarters at (ox+22,oy+21) reserves 4x4; verify dimensions and NO_INDUSTRIAL compatibility.",
            "BatterySmart must satisfy the current second PowerBuilding predicate; otherwise revise that slot.",
            "Park's supplied plan has two wild plants; verify the current WILDPLANT predicate.",
            "FlushToilet plus WashBasin must remain Latrine, without an advanced sink.",
            "Set all WashSink/WashBasin travel directions toward decreasing x.",
            "ForceDeposit a valid Ornament into the BanquetHall ItemPedestal after construction.",
            "Confirm spawned PrickleGrass is wild and potted plants are healthy before room verification.",
            "Assign the three separate beds; do not depend on fertilizer or generator tuning for base output.",
            "Keep consumptive reed pwater, closed-loop coolant, and clean irrigation networks separate.",
        ],
    }


def main(argv=None):
    """Generate locally; only --output writes a plan, and nothing applies it."""
    import argparse
    import json
    from pathlib import Path
    from sandbox_plan_validation import validate_operations

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--origin-x", type=int, default=58)
    parser.add_argument("--origin-y", type=int, default=124)
    parser.add_argument("--output", type=Path, help="explicit path for the generated JSON plan")
    args = parser.parse_args(argv)
    plan = make_core_plan(args.origin_x, args.origin_y)
    operations = [operation for stage in plan["stages"].values() for operation in stage]
    report = validate_operations(operations)
    plan["plan_validated"] = report["plan_validated"]
    summary = {
        "origin": plan["origin"], "plan_validated": plan["plan_validated"],
        "applied": False, "native_verified": False,
        "stage_operations": {name: len(stage) for name, stage in plan["stages"].items()},
        "expected_rooms": len(plan["room_expected"]),
        "required_elements": plan["required_elements"],
    }
    if args.output is not None:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(json.dumps(plan, ensure_ascii=False, indent=2), encoding="utf-8")
        summary["output"] = str(args.output.resolve())
    print(json.dumps(summary, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
