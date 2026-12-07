using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Config;

namespace OniMcp.Tools
{
    public static partial class GameControlTools
    {
        public static McpTool ControlGame()
        {
            return new McpTool
            {
                Name = "game_control",
                Group = "game",
                Mode = "execute",
                Risk = "dangerous",
                Tags = new List<string> { "game", "speed", "pause", "save", "launch", "dlc", "red-alert", "ui", "feedback", "achievements", "sandbox" },
                Description = "游戏控制：launch/speed/state/save/dlc/ui/achievements/sandbox。sandbox 与成就写入默认关闭，需先在本地配置或模组选项显式启用 EnableCheats。观察和下达指令时暂停；建造和工作由游戏完成。achievements 提供状态与 Steam 回执查询；unlock_all 是显式作弊，必须由玩家授权并传 confirm=true。",
                Parameters = new Dictionary<string, McpToolParameter>
                {
                    ["domain"] = new McpToolParameter { Type = "string", Description = "launch、speed、state、save、dlc、ui、achievements、sandbox", Required = true, EnumValues = new List<string> { "launch", "speed", "state", "save", "dlc", "ui", "achievements", "sandbox" } },
                    ["action"] = new McpToolParameter { Type = "string", Description = "sandbox=status/catalog/rooms/inspect/enable/batch（payload 提供查询或 operations）；achievements=status/refresh/unlock_all/victory（victory 播放已完成的 Thriving 原生结局）；launch=status/start/restart_load/restart_status/new_game/new_game_status/new_game_select；speed=time/pause/resume/set_speed/step_until/step_status/step_facts/step_cancel；state=red_alert_status/set_red_alert；save=list/save/load/quit；dlc=list/activate；ui 按 uiDomain 路由", Required = true },
                    ["payload"] = new McpToolParameter { Type = "object", Description = "sandbox 专用：ids/query 查询；x/y 或矩形范围；operations 批量原生操作。修改默认关闭，需本地 EnableCheats、暂停和 confirm=true；batch 还需原生沙盒已启用", Required = false },
                    ["kind"] = new McpToolParameter { Type = "string", Description = "ui action=list 的类型过滤", Required = false, EnumValues = new List<string> { "all", "management", "overlay", "build", "navigation" } },
                    ["uiDomain"] = new McpToolParameter { Type = "string", Description = "ui 子域：action、feedback；默认 action", Required = false, EnumValues = new List<string> { "action", "feedback" } },
                    ["speed"] = new McpToolParameter { Type = "integer", Description = "set_speed：0=暂停，1=正常，2=快进，3=超快", Required = false },
                    ["condition"] = new McpToolParameter { Type = "string", Description = "speed step_until 兼容条件；dupe_idle 为任一工作时段复制人空闲，all_dupes_idle 为全部；与 until 二选一", Required = false },
                    ["until"] = new McpToolParameter { Type = "object", Description = "speed step_until：fact 原子条件或 all/any 数组组合（深度≤4，节点≤32）。例 {fact:dupes_idle,quantifier:all,schedule:work,stableSeconds:2}；fact 还支持 orders_complete、cycle_end、alert、alarm、new_notification、notification、printing_pod_ready、research_complete；printing_pod_ready 已就绪时默认恢复前返回", Required = false },
                    ["maxGameSeconds"] = new McpToolParameter { Type = "number", Description = "step_until 最大游戏秒数，默认 60，范围 1–600", Required = false },
                    ["maxWallSeconds"] = new McpToolParameter { Type = "number", Description = "step_until 最大真实秒数，默认 15，范围 0.5–30", Required = false },
                    ["wait"] = new McpToolParameter { Type = "boolean", Description = "step_until 默认 true 等待自动暂停；false 后台运行，通过 step_status/step_cancel 管理", Required = false },
                    ["requestId"] = new McpToolParameter { Type = "string", Description = "step_status/step_cancel 的等待句柄；省略时查询当前等待或最近的完成结果", Required = false },
                    ["targetCells"] = new McpToolParameter { Type = "array", Description = "step_until/step_facts 选定格子；捕获已有挖掘、建筑及先挖后建流程，不传则当前世界；终态移出待办，失败/取消不证明建成", Items = new SchemaProperty { Type = "integer" }, Required = false },
                    ["enabled"] = new McpToolParameter { Type = "boolean", Description = "set_red_alert：true 开启，false 关闭", Required = false },
                    ["worldId"] = new McpToolParameter { Type = "integer", Description = "state/step_until/step_facts 的世界 ID；默认当前世界", Required = false },
                    ["allWorlds"] = new McpToolParameter { Type = "boolean", Description = "state 是否作用于全部已加载世界；默认 false", Required = false },
                    ["type"] = new McpToolParameter { Type = "string", Description = "存档位置；默认 both", Required = false, EnumValues = new List<string> { "local", "cloud", "both" } },
                    ["limit"] = new McpToolParameter { Type = "integer", Description = "读取结果上限", Required = false },
                    ["name"] = new McpToolParameter { Type = "string", Description = "另存为文件名（不能含目录）；speech_bubble 的复制人名称；new_game_select 的 choice id", Required = false },
                    ["overwrite"] = new McpToolParameter { Type = "boolean", Description = "另存为时是否覆盖已有文件", Required = false },
                    ["updateActiveSave"] = new McpToolParameter { Type = "boolean", Description = "保存后设为当前存档；默认 true", Required = false },
                    ["index"] = new McpToolParameter { Type = "integer", Description = "save list 返回的存档 index", Required = false },
                    ["path"] = new McpToolParameter { Type = "string", Description = "load/start 的完整存档路径；restart_load 使用当前存档", Required = false },
                    ["forceLoad"] = new McpToolParameter { Type = "boolean", Description = "start：已在游戏内时仍加载指定存档；默认 false", Required = false },
                    ["resume"] = new McpToolParameter { Type = "boolean", Description = "start 默认 true；restart_load 默认 false", Required = false },
                    ["jobId"] = new McpToolParameter { Type = "string", Description = "restart_status 的任务 ID", Required = false },
                    ["target"] = new McpToolParameter { Type = "string", Description = "quit 的退出目标；默认 menu", Required = false, EnumValues = new List<string> { "menu", "desktop" } },
                    ["saveFirst"] = new McpToolParameter { Type = "boolean", Description = "退出前保存；默认 false", Required = false },
                    ["includeCosmetic"] = new McpToolParameter { Type = "boolean", Description = "dlc list 是否包含装饰内容；默认 false", Required = false },
                    ["dlcId"] = new McpToolParameter { Type = "string", Description = "activate 的 DLC ID", Required = false },
                    ["uiAction"] = new McpToolParameter { Type = "string", Description = "ui trigger 的 Action 名称", Required = false },
                    ["screen"] = new McpToolParameter { Type = "string", Description = "open_management 的页面名", Required = false },
                    ["title"] = new McpToolParameter { Type = "string", Description = "notification 标题", Required = false },
                    ["message"] = new McpToolParameter { Type = "string", Description = "通知或提示正文", Required = false },
                    ["text"] = new McpToolParameter { Type = "string", Description = "popup/speech_bubble 文字", Required = false },
                    ["duration"] = new McpToolParameter { Type = "number", Description = "speech_bubble 秒数；默认 5，范围 0.5–30", Required = false },
                    ["markerAction"] = new McpToolParameter { Type = "string", Description = "marker 动作", Required = false, EnumValues = new List<string> { "create", "list", "clear" } },
                    ["x"] = new McpToolParameter { Type = "integer", Description = "UI 提示或标记的 X 坐标", Required = false },
                    ["y"] = new McpToolParameter { Type = "integer", Description = "UI 提示或标记的 Y 坐标", Required = false },
                    ["id"] = new McpToolParameter { Type = "integer", Description = "speech_bubble 的复制人 InstanceID", Required = false },
                    ["dryRun"] = new McpToolParameter { Type = "boolean", Description = "restart_load：只预览，不重启", Required = false },
                    ["confirm"] = new McpToolParameter { Type = "boolean", Description = "确认底层要求确认的写操作", Required = false }
                },
                Handler = args =>
                {
                    string domain = (args?["domain"]?.ToString() ?? string.Empty).Trim().ToLowerInvariant();
                    if (!CheatAccessPolicy.Validate(domain, args?["action"]?.ToString(),
                        OniMcpOptions.Current.EnableCheats, out string cheatError))
                        return CallToolResult.Error(cheatError);
                    // The explicit sandbox route also checks its own authorization and world-state guards.
                    if (domain == "sandbox")
                        return SandboxControlTools.Handle(args);
                    if (!GameplayRequestPolicy.Validate(args, out string policyError))
                        return CallToolResult.Error(policyError);
                    switch (domain)
                    {
                        case "launch":
                        case "start":
                        case "startup":
                            return GameLaunchTools.ControlGameLaunch().Handler(args);
                        case "speed":
                        case "time":
                            return ControlGameSpeed().Handler(args);
                        case "state":
                        case "red_alert":
                            return ControlGameState().Handler(args);
                        case "ui":
                        case "interface":
                            return ForwardUi(args);
                        case "save":
                        case "saves":
                        case "lifecycle":
                            return ControlGameSave().Handler(args);
                        case "achievements":
                            return AchievementControlTools.Handle(args);
                        case "dlc":
                        case "dlc_activation":
                            return ControlDlcActivation().Handler(args);
                        default:
                            return CallToolResult.Error("Unsupported domain. Use launch, speed, state, save, dlc, ui, achievements, or sandbox.");
                    }
                }
            };
        }

        private static CallToolResult ForwardUi(JObject args)
        {
            var forwarded = args == null ? new JObject() : (JObject)args.DeepClone();
            string uiDomain = (forwarded["uiDomain"]?.ToString() ?? string.Empty).Trim();
            bool uiDomainFromKind = false;
            if (string.IsNullOrWhiteSpace(uiDomain))
            {
                string kind = (forwarded["kind"]?.ToString() ?? string.Empty).Trim().ToLowerInvariant();
                switch (kind)
                {
                    case "action":
                    case "ui_action":
                    case "actions":
                    case "feedback":
                    case "hint":
                    case "hints":
                        uiDomain = kind;
                        uiDomainFromKind = true;
                        break;
                    default:
                        uiDomain = "action";
                        break;
                }
            }

            forwarded["domain"] = uiDomain;
            forwarded.Remove("uiDomain");
            if (uiDomainFromKind && !string.IsNullOrWhiteSpace(uiDomain))
                forwarded.Remove("kind");

            return UiControlTools.ControlUi().Handler(forwarded);
        }
    }
}
