# 显式沙盒开发工具

OniMcp 的即时世界修改默认关闭。`OniMcpOptions.EnableCheats` 的默认值是 `false`；普通建造和虚拟文件编辑继续提交原生施工命令。沙盒入口用于玩家明确授权的开发实验，不能作为生存玩法的隐式快捷路径。

## 开关与调用条件

| 动作 | 默认关闭时 | 开启后仍需满足 |
| --- | --- | --- |
| `status`、`catalog`、`rooms`、`inspect` | 可读取已载入殖民地 | 当前世界与查询边界有效 |
| `enable` | 拒绝 | 已载入殖民地、暂停、布尔值 `confirm=true` |
| `batch` | 拒绝 | 上述条件，加上当前存档的原生沙盒已启用 |

只有在确实需要作弊实验时，才通过本地 PLib 设置或 `OniMcpConfig.json` 显式开启 `EnableCheats`。请求中的 `confirm=true`、同名参数或 payload 都不能打开此开关。总路由与两个作弊处理器各自检查配置，未知动作在默认状态下也被拒绝。实现见 [CheatAccessPolicy](../mods/OniMcp/Tools/Impl/Core/CheatAccessPolicy.cs) 与 [OniMcpOptions](../mods/OniMcp/Config/OniMcpOptions.cs)。

`enable` 会设置当前存档的 `sandboxEnabled`；关闭 mod 的作弊开关不会撤销这个存档标记。工具不会自动保存、加载或创建殖民地。

```javascript
print(oni.call('game_control', {domain: 'sandbox', action: 'status'}));
// 仅在本地开关已显式开启、玩家已授权实验后执行：
oni.pause();
print(oni.call('game_control', {
  domain: 'sandbox', action: 'enable', confirm: true
}));
print(oni.call('game_control', {
  domain: 'sandbox', action: 'batch', confirm: true,
  payload: {operations: [
    {kind: 'build', id: 'Tile', material: 'Granite', x0: 100, x1: 110, y: 100}
  ]}
}));
```

## 操作语义

`payload.operations` 接受 1–4096 项操作。`x,y` 表示单格，`x0,y0,x1,y1` 表示含端点的矩形，也可混用单轴与另一轴的区间。坐标必须是 JSON 整数，范围必须位于当前星球。建造坐标是旋转后占格的左下角，与普通建造入口相同。

| 操作 | 约束与行为 |
| --- | --- |
| `build` | 必须显式给出 `material` 或 `materials`，二者不能同时出现；数组长度须匹配原生材料槽。检查元素、温度、边界和同层占用，通过 `BuildingDef.Build` 创建建筑。 |
| `connect` | 只接受一个已完成管线节点；`connections` 使用 `Left, Right, Up, Down` 或字符串 `0`。同时更新边的两端及其持久化字段。 |
| `clear`、`clean_debris` | 可使用当前星球的 `all=true`；始终保留复制人。`clear` 默认保留打印舱、自然背景墙和 Void 边界；`status.clearAvailable` 显示当前游戏 API 是否支持这些要求，不支持时整批在写入前拒绝。 |
| `paint` | 元素质量 0–100000 kg、温度 1–10000 K；默认跳过固体格。 |
| `spawn`、`plant` | 不生成复制人；`plant` 要求空的原生种植容器，已有同类植物时跳过。 |
| `fill_pipe` | 明确指定 `gas` 或 `liquid`，单次质量分别不超过 1 kg 或 10 kg，且须大于零。 |
| `store` | 单格、明确目标对象与物品；使用原生 Storage 或 SingleEntityReceptacle。 |
| `teleport`、`grant_skill` | 显式复制人索引，限当前星球；位移先停止原生导航。技能 ID 由原生数据库验证。 |
| `simulation_speed` | 仅设置原生快速档倍率，范围 1–30；不会跳过物理模拟。 |
| `set` | 仅调用下表列出的公开属性 setter，不写私有字段。 |

所有输入数值都须符合各操作的有限值与类型约束。原生材料类别、可用 prefab、实际占格、设备端口和模拟结果仍需对应游戏版本确认；离线计划不提供这些事实的证明。

`set` 的允许范围由 [SandboxPropertyPolicy](../mods/OniMcp/Tools/Impl/Core/SandboxPropertyPolicy.cs) 限定：

| 组件 | 公开属性 |
| --- | --- |
| `Valve` | `CurrentFlow` |
| `LogicTemperatureSensor`、`LogicPressureSensor` | `Threshold`、`ActivateAboveThreshold` |
| `BatterySmart`、`SmartReservoir` | `ActivateValue`、`DeactivateValue` |
| `Filterable` | `SelectedTag` |

布尔属性要求 JSON 布尔值，Tag 属性要求字符串，数值属性要求有限数字。当前游戏版本缺少公开 setter 时拒绝修改。拓扑、生命周期和连接管理器不在允许范围内。

## 管线修改与失败回执

原生连接管理器会自动补上邻格的反向位，但不会自动清除反向位。只修改一端，可能留下单向边；只修改管理器，又会遗漏组件保存的数据。因此 [SandboxUtilityConnections](../mods/OniMcp/Tools/Impl/Core/SandboxUtilityConnections.cs) 使用原生 `KAnimGraphTileVisualizer.UpdateConnections` 更新所有计划内端点，并读回物理掩码和组件字段。

写入前检查所有可能受影响的保留边与外侧邻格。已有单向边或互相矛盾的目标会被拒绝，不会扩大为整张管网的自动修复。纯 `connect` 批次先整体预检；包含 `clear` 的批次也会先检查原生 API 能否显式保留自然背景墙，旧的三参数接口不会被当作等价替代。预检失败返回 `phase=preflight`、`completedOperations=0`、空回执和空失败索引，表示整个被拒绝的批次没有写入。实际修改在同一次主线程处理内同步完成，不在两端之间主动让出帧；这仍需要游戏内模拟和保存重载验证。

建造流程不再额外调用旧的自动连接辅助方法。计划应为所有管线显式给出最终连接图。桥的原生端口占用检查继续保留，冲突信息会标明占格、层和已有 prefab。

普通批次按顺序执行并返回逐项回执。第 N 项失败时，之前已确认的操作保留；第 N 项内部可能已产生部分修改，不能把它当作未执行。连接或进程中断同样意味着当前批次结果未知。检查实际状态后再决定下一步，工具不自动重试未知写入。

## 默认离线的计划工具

[scripts/onimcp_sandbox](../scripts/onimcp_sandbox/) 包含两个纯计划生成器、离线验证器和带执行记录的 runner。它们属于 OniMods；不修改独立的 OniHarness 子模块。

```bash
# 默认仅打印摘要，不写文件、不连接游戏。
python3 scripts/onimcp_sandbox/compact_core_plan.py
python3 scripts/onimcp_sandbox/compact_mechanical_plan.py

# 只有显式 --output 才写出计划。
python3 scripts/onimcp_sandbox/compact_core_plan.py --output /tmp/oni-core.json
python3 scripts/onimcp_sandbox/sandbox_plan_runner.py /tmp/oni-core.json
python3 scripts/onimcp_sandbox/sandbox_plan_runner.py /tmp/oni-core.json furniture

# 玩家授权且现有游戏已开启作弊与沙盒时，显式 --apply 才连接。
python3 scripts/onimcp_sandbox/sandbox_plan_runner.py /tmp/oni-core.json furniture --apply
```

runner 校验操作类型、必要参数、建材、坐标、有限数值、管线邻接与显式最终掩码。执行时先读取已有游戏的状态，确认 `cheatsEnabled` 与 `sandboxActive`，必要时暂停；不会启动游戏，也不会自动开启作弊。阶段之前的计划只作为结构校验上下文，不能证明那些设备已经存在。

每次显式执行在 `artifacts/onimcp_sandbox/` 写入独立 JSON 记录，也可用 `--journal-dir` 指定目录。在发送批次之前先记录“不确定”，收到匹配回执后才改成已确认状态。记录区分已完成、失败项可能部分完成、当前结果未知和后续未执行；错误中的常见授权凭据会被脱敏。

| 字段 | 能证明什么 |
| --- | --- |
| `plan_validated` | 本地参数与计划结构检查通过 |
| `applied` | 目标操作都收到了完整、匹配的成功回执 |
| `native_verified` | 当前工具始终保留为 `false`；须另行观察游戏结果 |

核心计划为每个建筑指定材料，包括 `LuxuryBed=Polypropylene`，避免依赖会选出低熔点材料的默认值。机械计划避开了桥出口与洗手池入口共用原生端口格的问题。这些示例仍是开发候选计划，不能据此宣称房间识别、供电、温控或长期自给已经成功。

## 验证范围

```bash
python3 -m unittest discover -s scripts/onimcp_sandbox -p 'test_*.py'
python3 scripts/verify_onimcp_survival_only.py
python3 scripts/verify_bridge_endpoint_stomp_safety.py
dotnet run --project tests/OniMcp.Tools.Tests/OniMcp.Tools.Tests.csproj --configuration Release -p:ImportDirectoryBuildProps=false -p:TreatWarningsAsErrors=true
```

主机测试覆盖默认关闭策略、路由、纯连接规划、标量输入与客户端失败记录。源代码契约检查补充确认调用点边界。使用已安装游戏程序集的参考编译只证明接口与类型兼容。以上均不证明 Unity 运行、管网重建、植物/房间判定或存档重载正确；本次维护按要求不启动游戏，因此保留这些运行验证项。

一次性生成资源只是启动条件。若运行期间持续补充水、食物、电力或冷量，须记录为外部供给；自给与稳态需要完整周期的质量、电力和热量收支证据。
