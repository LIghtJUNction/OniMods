using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Config;
using UnityEngine;

namespace OniMcp.Tools
{
    // Deliberate sandbox-only operations. Normal construction routes remain native orders.
    internal static class SandboxControlTools
    {
        private static readonly Action<int, CellElementEvent, bool, bool> DestroyCellPreservingBackwall =
            SandboxClearCompatibility.Bind<CellElementEvent>(typeof(GameUtil));

        private static CallToolResult Result(object value) =>
            CallToolResult.Text(JsonConvert.SerializeObject(value));

        internal static CallToolResult Handle(JObject args)
        {
            try
            {
                string action = (args?["action"]?.ToString() ?? "").Trim().ToLowerInvariant();
                if (!CheatAccessPolicy.Validate("sandbox", action, OniMcpOptions.Current.EnableCheats, out string cheatError))
                    return CallToolResult.Error(cheatError);
                if (Game.Instance == null || SaveGame.Instance == null || ClusterManager.Instance?.activeWorld == null)
                    return CallToolResult.Error("Load a colony before using sandbox controls.");
                var payload = args?["payload"] as JObject ?? new JObject();
                switch (action)
                {
                    case "status": return Result(Status());
                    case "catalog": return Result(Catalog(payload));
                    case "rooms": return Result(Rooms(payload));
                    case "inspect": return Result(Inspect(payload));
                    case "enable":
                    case "batch": break;
                    default: return CallToolResult.Error("sandbox action must be status, catalog, rooms, inspect, enable, or batch.");
                }
                if (args?["confirm"]?.Type != JTokenType.Boolean || !args.Value<bool>("confirm"))
                    return CallToolResult.Error("Explicit sandbox mutations require the player's authorization and confirm=true.");
                if (SpeedControlScreen.Instance == null || !SpeedControlScreen.Instance.IsPaused)
                    return CallToolResult.Error("Pause the colony before sandbox mutations.");
                if (action == "enable")
                {
                    SaveGame.Instance.sandboxEnabled = true;
                    Game.Instance.SandboxModeActive = true;
                    if (SandboxToolParameterMenu.instance != null)
                        SandboxToolParameterMenu.instance.settings.InstantBuild = true;
                    return Result(Status());
                }
                if (!Game.Instance.SandboxModeActive || !SaveGame.Instance.sandboxEnabled)
                    return CallToolResult.Error("Enable the native sandbox mode explicitly before batch mutations.");
                var operations = payload["operations"] as JArray;
                if (operations == null || operations.Count == 0 || operations.Count > 4096)
                    return CallToolResult.Error("payload.operations must contain between 1 and 4096 bounded operations.");
                try
                {
                    if (operations.Any(token => token is JObject op && op.Value<string>("kind") == "clear")
                        && DestroyCellPreservingBackwall == null)
                        throw new NotSupportedException("This game API cannot explicitly preserve natural backwalls; clear is unavailable. No batch operations were applied.");
                    if (operations.All(token => token is JObject op && op.Value<string>("kind") == "connect"))
                        SandboxUtilityConnections.ValidateBatch(operations.Cast<JObject>().ToList());
                }
                catch (Exception error)
                {
                    return Result(new { ok = false, phase = "preflight", completedOperations = 0,
                        failedIndex = (int?)null, error = error.Message, receipts = new JArray(),
                        note = "No native sandbox changes were applied." });
                }
                var receipts = new JArray();
                for (int i = 0; i < operations.Count; i++)
                {
                    try
                    {
                        if (!(operations[i] is JObject op)) throw new ArgumentException("Operation must be an object.");
                        receipts.Add(JObject.FromObject(new { index = i, kind = op.Value<string>("kind"), affected = Apply(op) }));
                    }
                    catch (Exception ex)
                    {
                        return Result(new { ok = false, completedOperations = i, failedIndex = i,
                            error = ex.Message, receipts, note = "Earlier native operations remain applied; inspect before retrying." });
                    }
                }
                return Result(new { ok = true, completedOperations = operations.Count, receipts });
            }
            catch (Exception ex) { return CallToolResult.Error("Sandbox: " + ex.Message); }
        }

        private static object Status()
        {
            var world = ClusterManager.Instance.activeWorld;
            return new {
                worldId = world.id, name = world.name,
                offset = new { x = world.WorldOffset.x, y = world.WorldOffset.y },
                size = new { x = world.WorldSize.x, y = world.WorldSize.y },
                cheatsEnabled = OniMcpOptions.Current.EnableCheats,
                clearAvailable = DestroyCellPreservingBackwall != null,
                sandboxEnabled = SaveGame.Instance.sandboxEnabled,
                sandboxActive = Game.Instance.SandboxModeActive,
                paused = SpeedControlScreen.Instance != null && SpeedControlScreen.Instance.IsPaused,
                cycle = GameClock.Instance.GetCycle(), simulationSeconds = GameClock.Instance.GetTime(),
                duplicants = Components.LiveMinionIdentities.Items.Select((d, i) => new {
                    index = i, name = d.GetProperName(), cell = Grid.PosToCell(d),
                    x = Grid.CellToXY(Grid.PosToCell(d)).x, y = Grid.CellToXY(Grid.PosToCell(d)).y }),
                roomTypes = Db.Get().RoomTypes.resources.Select(r => new { id = r.Id, name = r.Name })
            };
        }

        internal static IEnumerable<int> Cells(JObject op)
        {
            var world = ClusterManager.Instance.activeWorld;
            bool all = SandboxOperationValues.Boolean(op, "all", false);
            int x0 = all ? world.WorldOffset.x : op["x0"] != null ? SandboxOperationValues.Integer(op, "x0") : SandboxOperationValues.Integer(op, "x");
            int y0 = all ? world.WorldOffset.y : op["y0"] != null ? SandboxOperationValues.Integer(op, "y0") : SandboxOperationValues.Integer(op, "y");
            int x1 = all ? world.WorldOffset.x + world.WorldSize.x - 1 : SandboxOperationValues.Integer(op, "x1", x0);
            int y1 = all ? world.WorldOffset.y + world.WorldSize.y - 1 : SandboxOperationValues.Integer(op, "y1", y0);
            if (x1 < x0 || y1 < y0 || x0 < world.WorldOffset.x || y0 < world.WorldOffset.y
                || x1 >= world.WorldOffset.x + world.WorldSize.x || y1 >= world.WorldOffset.y + world.WorldSize.y)
                throw new ArgumentException("Bounds must stay within the current asteroid.");
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (Grid.IsValidCell(cell) && Grid.WorldIdx[cell] == world.id) yield return cell;
                }
        }

        private static List<GameObject> At(int cell)
        {
            var found = new HashSet<GameObject>();
            for (int layer = 0; layer < (int)ObjectLayer.NumLayers; layer++)
                if (Grid.Objects[cell, layer] != null) found.Add(Grid.Objects[cell, layer]);
            return found.ToList();
        }

        internal static GameObject Target(JObject op)
        {
            int[] cells = Cells(op).Take(2).ToArray();
            if (cells.Length != 1) throw new ArgumentException("This operation requires one exact target cell.");
            int cell = cells[0];
            string id = op.Value<string>("id");
            var result = At(cell).FirstOrDefault(g => string.IsNullOrEmpty(id) || g.GetComponent<KPrefabID>()?.PrefabTag.Name == id);
            if (result == null) throw new ArgumentException("No matching native object at target cell.");
            return result;
        }

        private static int Apply(JObject op)
        {
            string kind = op.Value<string>("kind");
            if (kind == "simulation_speed")
            {
                float rate = SandboxOperationValues.Number(op, "rate", null, 1f, 30f);
                SpeedControlScreen.Instance.ultraSpeed = rate;
                return 1;
            }
            if (kind == "clean_debris")
            {
                int count = 0;
                foreach (int cell in Cells(op)) { GameUtil.ClearCell(cell, deleteMinions: false); count++; }
                return count;
            }
            if (kind == "clear")
            {
                if (DestroyCellPreservingBackwall == null)
                    throw new NotSupportedException("Native clear cannot guarantee natural-backwall preservation.");
                int count = 0;
                foreach (int cell in Cells(op))
                {
                    if (Grid.Element[cell].id == SimHashes.Void) continue;
                    bool keepPod = SandboxOperationValues.Boolean(op, "keepPrintingPod", true);
                    if (keepPod && At(cell).Any(g => g.GetComponent<KPrefabID>()?.PrefabTag.Name == "Headquarters")) continue;
                    DestroyCellPreservingBackwall(cell, CellEventLogger.Instance.SandBoxTool, false, false);
                    Grid.Reveal(cell, byte.MaxValue, forceReveal: true);
                    count++;
                }
                return count;
            }
            if (kind == "paint")
            {
                if (!Enum.TryParse(op.Value<string>("element"), true, out SimHashes element) || !Enum.IsDefined(typeof(SimHashes), element))
                    throw new ArgumentException("Unknown native element.");
                float mass = SandboxOperationValues.Number(op, "massKg", 0f, 0f, 100000f);
                float temperature = SandboxOperationValues.Number(op, "temperatureK", 298.15f, 1f, 10000f);
                int count = 0;
                foreach (int cell in Cells(op))
                {
                    if (SandboxOperationValues.Boolean(op, "skipSolids", true) && Grid.Solid[cell]) continue;
                    SimMessages.ReplaceElement(cell, element, CellEventLogger.Instance.SandBoxTool, mass, temperature);
                    Grid.Reveal(cell, byte.MaxValue, forceReveal: true);
                    count++;
                }
                return count;
            }
            if (kind == "build")
            {
                string id = op.Value<string>("id") ?? throw new ArgumentException("Building id is required.");
                var def = Assets.GetBuildingDef(id);
                if (def == null) throw new ArgumentException("Unknown native building: " + id);
                Orientation orientation = Orientation.Neutral;
                if (op["orientation"] != null && (!Enum.TryParse(op.Value<string>("orientation"), true, out orientation)
                    || !Enum.IsDefined(typeof(Orientation), orientation)))
                    throw new ArgumentException("Unknown orientation.");
                if (op["materials"] == null && op["material"] == null)
                    throw new ArgumentException("Specify material or materials explicitly; native defaults can select materials that melt at construction temperature.");
                int slots = def.DefaultElements().Count;
                List<Tag> materials;
                if (op["materials"] != null)
                {
                    if (op["material"] != null || !(op["materials"] is JArray array) || array.Count != slots
                        || array.Any(token => token.Type != JTokenType.String || string.IsNullOrWhiteSpace(token.Value<string>())))
                        throw new ArgumentException("materials must contain one explicit string per native material slot, without material.");
                    materials = array.Select(token => new Tag(token.Value<string>())).ToList();
                }
                else
                {
                    if (op["material"].Type != JTokenType.String || string.IsNullOrWhiteSpace(op.Value<string>("material")))
                        throw new ArgumentException("material must be a nonempty JSON string.");
                    materials = Enumerable.Repeat(new Tag(op.Value<string>("material")), slots).ToList();
                }
                if (materials.Count == 0 || materials.Any(t => ElementLoader.GetElement(t) == null))
                    throw new ArgumentException("Unknown building material or empty native material definition.");
                float temperature = SandboxOperationValues.Number(op, "temperatureK", 298.15f, 1f, 10000f);
                int count = 0;
                var offsets = def.PlacementOffsets.Select(o => Rotatable.GetRotatedCellOffset(o, orientation)).ToArray();
                int minX = offsets.Min(o => o.x), minY = offsets.Min(o => o.y);
                foreach (int anchorCell in Cells(op))
                {
                    var anchor = Grid.CellToXY(anchorCell);
                    int cell = Grid.XYToCell(anchor.x - minX, anchor.y - minY);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != ClusterManager.Instance.activeWorld.id)
                        throw new ArgumentException("Building anchor leaves the current asteroid.");
                    var existing = Grid.Objects[cell, (int)def.ObjectLayer];
                    if (existing != null)
                    {
                        if (existing.GetComponent<KPrefabID>()?.PrefabTag.Name == id) continue;
                        throw new ArgumentException("Building layer occupied at " + Grid.CellToXY(cell));
                    }
                    string conflict = null;
                    def.RunOnArea(cell, orientation, c => {
                        if (conflict != null) return;
                        if (!Grid.IsValidCell(c) || Grid.WorldIdx[c] != ClusterManager.Instance.activeWorld.id)
                            conflict = "Footprint leaves the active asteroid at cell " + c;
                        else if (Grid.Objects[c, (int)def.ObjectLayer] != null)
                            conflict = "Footprint cell " + Grid.CellToXY(c) + " on " + def.ObjectLayer
                                + " is occupied by " + Grid.Objects[c, (int)def.ObjectLayer].GetComponent<KPrefabID>()?.PrefabTag.Name;
                    });
                    if (conflict != null) throw new ArgumentException(conflict + " (requested " + id + " at " + anchor + ")");
                    var go = def.Build(cell, orientation, null, materials, temperature, null, false, GameClock.Instance.GetTime());
                    if (go == null) throw new InvalidOperationException("Native building creation failed: " + id);
                    count++;
                }
                return count;
            }
            if (kind == "spawn" || kind == "plant")
            {
                var prefab = Assets.GetPrefab(op.Value<string>("id"));
                if (prefab == null || prefab.HasTag(GameTags.BaseMinion))
                    throw new ArgumentException("A known non-duplicant prefab is required.");
                float? spawnMass = op["massKg"] == null ? (float?)null : SandboxOperationValues.Number(op, "massKg", null, 0f, 100000f);
                float spawnTemperature = SandboxOperationValues.Number(op, "temperatureK", 298.15f, 1f, 10000f);
                int count = 0;
                foreach (int cell in Cells(op))
                {
                    PlantablePlot plot = kind == "plant" ? At(cell).Select(g => g.GetComponent<PlantablePlot>()).FirstOrDefault(p => p != null) : null;
                    if (kind == "plant" && plot != null && plot.plant != null && plot.plant.PrefabTag.Name == op.Value<string>("id")) continue;
                    if (kind == "plant" && (plot == null || plot.plant != null))
                        throw new ArgumentException("Plant requires an empty native receptacle at target cell.");
                    int positionCell = plot == null ? cell : Grid.CellAbove(cell);
                    if (!Grid.IsValidCell(positionCell) || Grid.WorldIdx[positionCell] != ClusterManager.Instance.activeWorld.id)
                        throw new ArgumentException("Plant position leaves the current asteroid.");
                    var go = GameUtil.KInstantiate(prefab, Grid.CellToPosCBC(positionCell, Grid.SceneLayer.Creatures), Grid.SceneLayer.Creatures);
                    var primary = go.GetComponent<PrimaryElement>();
                    if (primary != null)
                    {
                        if (spawnMass.HasValue) primary.Mass = spawnMass.Value;
                        primary.Temperature = spawnTemperature;
                    }
                    go.SetActive(true);
                    if (plot != null) plot.ReplacePlant(go, false);
                    count++;
                }
                return count;
            }
            if (kind == "grant_skill")
            {
                int index = SandboxOperationValues.Integer(op, "index");
                string skillId = op.Value<string>("skill");
                if (index < 0 || index >= Components.LiveMinionIdentities.Count || Db.Get().Skills.TryGet(skillId) == null)
                    throw new ArgumentException("Unknown duplicant or native skill.");
                var duplicant = Components.LiveMinionIdentities.Items[index];
                if (duplicant.GetMyWorldId() != ClusterManager.Instance.activeWorld.id)
                    throw new ArgumentException("Duplicant is outside the active world.");
                duplicant.GetComponent<MinionResume>().GrantSkill(skillId);
                return 1;
            }
            if (kind == "teleport")
            {
                int index = SandboxOperationValues.Integer(op, "index");
                if (index < 0 || index >= Components.LiveMinionIdentities.Count) throw new ArgumentException("Unknown duplicant index.");
                int[] cells = Cells(op).Take(2).ToArray();
                if (cells.Length != 1) throw new ArgumentException("teleport requires one exact target cell.");
                int cell = cells[0];
                var duplicant = Components.LiveMinionIdentities.Items[index];
                if (duplicant.GetMyWorldId() != ClusterManager.Instance.activeWorld.id)
                    throw new ArgumentException("Duplicant is outside the active world.");
                var navigator = duplicant.GetComponent<Navigator>();
                if (navigator != null && navigator.IsMoving()) navigator.Stop();
                duplicant.transform.SetPosition(Grid.CellToPosCBC(cell, Grid.SceneLayer.Move));
                return 1;
            }
            if (kind == "connect")
                return SandboxUtilityConnections.Apply(op);
            if (kind == "fill_pipe")
            {
                string conduit = op.Value<string>("conduit");
                if (conduit != "gas" && conduit != "liquid") throw new ArgumentException("conduit must be gas or liquid.");
                bool gas = conduit == "gas";
                var flow = gas ? Game.Instance.gasConduitFlow : Game.Instance.liquidConduitFlow;
                if (!Enum.TryParse(op.Value<string>("element"), true, out SimHashes element) || !Enum.IsDefined(typeof(SimHashes), element)) throw new ArgumentException("Unknown native element.");
                float mass = SandboxOperationValues.Number(op, "massKg", gas ? 1f : 10f, float.Epsilon, gas ? 1f : 10f);
                float temperature = SandboxOperationValues.Number(op, "temperatureK", 298.15f, 1f, 10000f);
                int count = 0;
                foreach (int cell in Cells(op))
                {
                    if (!flow.HasConduit(cell)) throw new ArgumentException("Missing native conduit at cell " + cell);
                    flow.AddElement(cell, element, mass, temperature, byte.MaxValue, 0);
                    count++;
                }
                return count;
            }
            if (kind == "store")
            {
                var target = Target(op);
                var storage = target.GetComponent<Storage>();
                if (storage == null) throw new ArgumentException("Target has no native storage.");
                var prefab = Assets.GetPrefab(op.Value<string>("item"));
                if (prefab == null || prefab.HasTag(GameTags.BaseMinion)) throw new ArgumentException("Unknown non-duplicant item.");
                float? storedMass = op["massKg"] == null ? (float?)null : SandboxOperationValues.Number(op, "massKg", null, 0f, 100000f);
                float storedTemperature = SandboxOperationValues.Number(op, "temperatureK", 298.15f, 1f, 10000f);
                var go = GameUtil.KInstantiate(prefab, target.transform.position, Grid.SceneLayer.Ore);
                var primary = go.GetComponent<PrimaryElement>();
                if (primary != null)
                {
                    if (storedMass.HasValue) primary.Mass = storedMass.Value;
                    primary.Temperature = storedTemperature;
                }
                go.SetActive(true);
                var receptacle = target.GetComponent<SingleEntityReceptacle>();
                if (receptacle != null) receptacle.ForceDeposit(go);
                else storage.Store(go);
                return 1;
            }
            if (kind == "set")
            {
                var target = Target(op);
                string component = op.Value<string>("component"), member = op.Value<string>("member");
                if (!SandboxPropertyPolicy.IsAllowed(component, member))
                    throw new ArgumentException("Unsupported sandbox property. Topology and lifecycle fields require their dedicated native operations.");
                var value = target.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == component);
                if (value == null) throw new ArgumentException("Component not found.");
                var property = value.GetType().GetProperty(member, BindingFlags.Instance | BindingFlags.Public);
                if (property == null || property.GetSetMethod(false) == null)
                    throw new ArgumentException("The supported native property has no public setter in this game build.");
                Type type = property.PropertyType;
                var token = op["value"];
                if (token == null || token.Type == JTokenType.Null)
                    throw new ArgumentException("A non-null property value is required.");
                if (type == typeof(bool) && token.Type != JTokenType.Boolean)
                    throw new ArgumentException("Boolean properties require a JSON boolean.");
                if (type == typeof(Tag) && token.Type != JTokenType.String)
                    throw new ArgumentException("Tag properties require a JSON string.");
                if (type != typeof(bool) && type != typeof(Tag))
                {
                    if (token.Type != JTokenType.Integer && token.Type != JTokenType.Float)
                        throw new ArgumentException("Numeric properties require a JSON number.");
                    double number = token.Value<double>();
                    if (double.IsNaN(number) || double.IsInfinity(number))
                        throw new ArgumentException("Numeric properties must be finite.");
                }
                object converted = type == typeof(Tag) ? (object)new Tag(token.ToString()) : token.ToObject(type);
                if (converted is float number32 && (float.IsNaN(number32) || float.IsInfinity(number32)))
                    throw new ArgumentException("Numeric property value exceeds its native range.");
                property.SetValue(value, converted, null);
                return 1;
            }
            throw new ArgumentException("Unknown bounded sandbox operation: " + kind);
        }

        private static object Catalog(JObject payload)
        {
            string query = payload.Value<string>("query") ?? "";
            var ids = payload["ids"] is JArray array ? array.Select(x => x.ToString()).ToArray() : Array.Empty<string>();
            var definitions = Assets.BuildingDefs.Where(d => ids.Length > 0 ? ids.Contains(d.PrefabID) : d.PrefabID.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).Take(100);
            return new { prefabs = Assets.Prefabs.Where(p => p != null && (ids.Length > 0 ? ids.Contains(p.PrefabTag.Name) : p.PrefabTag.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)).Take(100).Select(p => p.PrefabTag.Name), buildings = definitions.Select(d => new {
                id = d.PrefabID, width = d.WidthInCells, height = d.HeightInCells, layer = d.ObjectLayer.ToString(),
                materials = d.DefaultElements().Select(t => t.Name),
                offsets = d.PlacementOffsets.Select(o => new { x = o.x, y = o.y }),
                power = new { x = d.PowerInputOffset.x, y = d.PowerInputOffset.y },
                powerOutput = new { x = d.PowerOutputOffset.x, y = d.PowerOutputOffset.y },
                watts = d.EnergyConsumptionWhenActive,
                input = new { x = d.UtilityInputOffset.x, y = d.UtilityInputOffset.y },
                output = new { x = d.UtilityOutputOffset.x, y = d.UtilityOutputOffset.y },
                components = d.BuildingComplete.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name)
            }) };
        }

        private static object Rooms(JObject payload)
        {
            var seen = new HashSet<CavityInfo>();
            foreach (int cell in Cells(payload.Count == 0 ? new JObject { ["all"] = true } : payload))
            {
                var cavity = Game.Instance.roomProber.GetCavityForCell(cell);
                if (cavity?.room != null) seen.Add(cavity);
            }
            return new { rooms = seen.Select(c => new {
                type = c.room.roomType.Id, area = c.NumCells,
                x0 = c.minX, y0 = c.minY, x1 = c.maxX, y1 = c.maxY,
                buildings = c.buildings.Where(b => b != null).Select(b => b.PrefabTag.Name),
                plants = c.plants.Where(p => p != null).Select(p => p.PrefabTag.Name)
            }), registeredTypes = Db.Get().RoomTypes.resources.Select(r => r.Id) };
        }

        private static object Inspect(JObject payload)
        {
            int cell = Cells(payload).First();
            return new { cell, x = Grid.CellToXY(cell).x, y = Grid.CellToXY(cell).y,
                element = Grid.Element[cell].id.ToString(), massKg = Grid.Mass[cell], temperatureK = Grid.Temperature[cell],
                objects = At(cell).Select(g => new {
                    id = g.GetComponent<KPrefabID>()?.PrefabTag.Name, instanceId = g.GetInstanceID(),
                    components = g.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name),
                    fields = ReadFields(g, payload.Value<string>("component")),
                    geyser = ReadGeyser(g),
                    storage = g.GetComponent<Storage>()?.items.Where(x => x != null).Select(x => new {
                        id = x.GetComponent<KPrefabID>()?.PrefabTag.Name, massKg = x.GetComponent<PrimaryElement>()?.Mass })
                }) };
        }

        private static object ReadGeyser(GameObject go)
        {
            var geyser = go.GetComponent<Geyser>();
            var config = geyser?.configuration;
            if (config == null) return null;
            return new {
                element = config.GetElement().ToString(),
                temperatureK = config.GetTemperature(),
                emissionKgPerSecond = config.GetEmitRate(),
                averageKgPerSecond = config.GetAverageEmission(),
                massPerCycleKg = config.GetMassPerCycle(),
                iterationSeconds = config.GetIterationLength(),
                eruptionSeconds = config.GetOnDuration(),
                idleSeconds = config.GetOffDuration(),
                yearSeconds = config.GetYearLength(),
                activeSeconds = config.GetYearOnDuration(),
                dormantSeconds = config.GetYearOffDuration()
            };
        }

        private static JObject ReadFields(GameObject go, string component)
        {
            var result = new JObject();
            if (string.IsNullOrEmpty(component)) return result;
            var value = go.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == component);
            if (value == null) return result;
            foreach (var field in value.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                if (field.FieldType.IsPrimitive || field.FieldType.IsEnum || field.FieldType == typeof(string))
                    result[field.Name] = field.GetValue(value) == null ? JValue.CreateNull() : JToken.FromObject(field.GetValue(value));
            foreach (var property in value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
                if (property.CanRead && property.GetIndexParameters().Length == 0
                    && (property.PropertyType.IsPrimitive || property.PropertyType.IsEnum || property.PropertyType == typeof(string)))
                    try { result[property.Name] = JToken.FromObject(property.GetValue(value, null)); } catch { }
            return result;
        }
    }
}
