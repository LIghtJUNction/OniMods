## 2026-12-12 — 0.4.28

- 搬运候选按标签和优先级分组。结果严格有序时跳过排序，回调插入同分项时仍走原排序。4 项以内的状态机列表直接扫描，保留首项命中和列表变化时的原有行为。
- 资源栏复用字段访问器，液体材质复用流速数组。半速和四分之一速管道动画在流向滤镜切换时立即刷新，模拟、音效和绘制次数不变。
- OniSim 按 8 行分块清空 GPU 气体输入。保留混入非气体后的逐格清空，覆盖缓存残留及不足 8 行的尾块。

### 2026-12-12 本地验证

- Linux x64、.NET 10、Release。与 0.4.27 的取货代码交替测量 7 对样本，4,096 个不同且已排序的候选耗时比中位数下降 61.2%，低位相同的标签下降 24.8%。共用格子的场景增加 3.8%。1,024 件物品预热后，每次高亮再移出的托管分配从 192 字节降到 0。
- Linux x64 原生 Release 使用打包脚本相同的目标和构建目录，8 个工作线程。736×304 区域复用缓冲区时，16 通道准备耗时中位数从 0.883 ms 降至 0.736 / 0.644 ms。4 通道从 0.962 ms 变为 1.087 / 0.428 ms，未证实稳定提速。
- Steam U60-766861，第 1,641 周期测试档，三倍速，预热 18 秒。使用原版模拟器时，0.4.27 每秒执行 37.12 次 Game.Update，候选构建两段为 36.26 和 36.92 次。试验性接入 OniSim 时系统频繁换页，仅测得 18.74 次，故未扩大原生模拟器默认支持范围。该次实机试验早于气体分块清零改动。
- 最终构建按默认配置使用原版模拟器，两段各 20 秒分别推进约 57 和 58 秒。去掉首尾不完整的窗口后，平均每秒更新 32.22 和 33.09 次，36 个窗口中有 9 个低于每秒 30 次，最低 5.72 次。期间仍有系统换页，无法单独归因。实测未证实整局提速。

## 2026-12-12 — 0.4.27

- 减少同类物品反复比较时的字典写入。保留寻路成本、品质、新鲜度和同分时的原有选择顺序。
- 修复退出拾取高亮时部分物品颜色未恢复的问题。配合 Jlib 0.3.12，修复火箭改挂后移回原星球的物品可能被漏选的问题。
- 13 组局部基准中，重复替换候选的耗时减少 52.3%，全部不可达时增加 1.8%。未测量整局帧率。

## 2026-12-12 — 0.4.26

- 复制人在评估取货和选择任务之间切换寻路网格时，丢弃旧网格的取货成本，下轮重新计算。达到跳过刷新次数上限后，记录本次计算使用的格子。
- 本地检查现在包含 Steam 启动链和 FSR 缩放参数的五个回归用例。

## 2026-11-20 — 0.4.25

- 为 Linux U60（763796）补齐经过实机验证的原生 ABI 与贴图回调适配；Windows、macOS 继续使用原有严格版本范围，不把跨平台编译成功当成实机兼容证明。
- 多组分存档保存完整组分清单，并在尾部校验通过后一次性接收；只有单一正质量组分的世界继续使用原 v15 字节格式。Linux U60 的自然氧气/二氧化碳场景已通过存档、重载与继续运行检查。
- 用保守的区域面积上界跳过注定达不到门槛的热预处理；去除工作线程未使用的驻留网格和寻路 GPU 初始化，保留公开按需寻路接口。
- 修复液体填充率始终为零的问题；未计算的压力明确标为不可用，未知填充率保留原版 Vent 判断。调用这些字段的消费者最低要求 Jlib 0.3.10。
- 贴图读取按帧复用有界批次，发布修订号避免重复解码；保留视图、世界和生命周期失效边界。
- 与 OniOnline 同时启用时，通过正式声明接口将 CycleTrim 标为必需内容，并声明随包 JSON 元数据；继续严格比较版本与完整内容摘要。
- 更新使用文档、兼容范围与封面。帧率对照尚未完成，本版本不承诺特定 FPS 提升。

## 2026-11-16 — 0.4.24

- 修复多组分气体和液体区域遗漏世界最后一行、最后一列的问题，边缘物质现在完整参与 CPU/GPU 输运。
- 同步气体物种发现、批处理与休眠快照、扩散归属掩码和热传导区域映射；保留世界外部保护格。
- 新增真实尺寸世界的边缘与角点回归，检查质量守恒、休眠唤醒以及已处理边的重复扩散。

## 2026-11-15 — 0.4.23

- 液体渲染按行分块并行更新并惰性分配临时行缓冲，消除单线程热路径瓶颈。
- 气泡上升改由 CPU 64 格跨度跳过路径处理，避免每帧 GPU 打包上传与同步读回往返。
- 气体 CPU 输运外提四邻几何与速度夹紧、合并非扩散密度/导热扫描、引入位掩码稀疏跳过并并行化最终有限性校验；`Cells::copy_from` 大缓冲改用 Rayon 并行拷贝。
- 流体压力发现阶段直接复用 `simulation_step_fluid` 并行收集的含液单元格，消除全图二次单线程扫描。
- 多组分打包、投影与发布热路径外提 `extra_mixtures` 空检查并跳过真空格冗余零填充与回写，原生测试 221 项通过。

## 2026-11-14 — 0.4.22

- 液体 GPU 批次裁剪到有效液体范围，保留邻格并按 32 格分块稳定缓冲尺寸，减少无效上传与读回。
- 引入单进程协程调度：CPU 气体任务复用现有线程池，等待期间推进 GPU 液体读回，仍按原顺序发布结果。
- 开发性能计数器按线程分片记录，减少并发记录争用，保留零临时分配与一致计数元组。

- 修复微量气体输运变化被绝对阈值吞掉、计算归零后恢复旧质量的问题；零质量槽转为真空或提升剩余组分。
- 复用液体输入、掩码和投影缓冲区，以及跨区域气体/液体掩码，减少重复分配。
- 气体 CPU 输运复用邻居速度，跳过固体格计算；细菌扩散使用驻留 CPU 数组，避免 GPU 往返。
- 原生加载统一复用 Jlib，最低要求 Jlib 0.3.8。旧仿真参考路径只参与测试。
- 原生回归 219 项通过；整机帧率收益仍需受控对照，不承诺特定 FPS。

## 2026-11-12 — 0.4.21

- 流动贴图与日照、液体贴图并行生成，液体颜色计算在日照完成后执行。
- 使用现有有界任务池，等待流动贴图完成后发布整批数据。
- 混合区域按气体遮罩跳过已完成输运的整行内部扩散检查，按原顺序处理边界。
- 合并独立任务的浮点状态，保留调用线程执行液体计算和 errno 的行为。
- 新增大图、四种舍入模式、信号 NaN 和调用线程 errno 回归。

## 2026-11-12 — 0.4.20

- 多组分气体和热处理按行推进坐标，消除逐格整数除法与取模。
- 多组分气体和温度计算任务细分为两行块，改善混合核心 CPU 的任务分配。
- 混合区域逐行检查气体空操作，保留液体处理、升华邻域与随机事件顺序。
- 气体输运诊断增加准备、计算、回写及休眠检查的分段计时。

## 2026-11-11 — 0.4.19

- 导航脏格邻域按位图成批扩展，跳过已标记格子的重复补丁调用。
- 日常导航连边通过游戏任务系统分块并行。校验完成后开始连边，完成全部工作后再通知调用者。
- 小批次、重复目标和已有任务内的调用保持串行，工作线程异常回传调用线程。
- 要求 Jlib 0.3.7。局部导航断言、宿主配对计时和生产引用编译单独记录。

## 2026-11-11 — 0.4.18

- 重写液体自由表面输运，按体积同步向下流动和置换气体，落地后再横向铺展。
- 所有液体组分按同一比例通过流动面，保留气液共存和任意数量组分。
- 横向流量统一读取本轮液位快照，消除更新顺序造成的左右偏向，跨区域继续传递压力。
- GPU 双字段液体扩散跳过多组分格，完整组分由体积输运处理。

## 2026-11-11 — 0.4.17

- 修复液体移动、相变和消耗后，格内仍有物质却显示真空的问题。启动时一次性修复旧存档中的空显示字段。
- 对混合气体休眠检查、液体种类发现、动画可见区域和压力纹理执行增量更新。
- 按实际 freshness 变化唤醒任务搜索，忙碌复制人的移动刷新保持成对执行。
- 要求 Jlib 0.3.6，增加主线程 CPU 时间诊断，用于辨认计算、等待和停顿。
- 局部回归与整帧验收数据见 [性能记录](../../docs/cycletrim-gas-batch-20261111.md)。

## 2026-11-11 — 0.4.16

- 将多个世界的气体计算合并提交，统一等待结果。同尺寸世界保留独立缓冲区，所有气体组分完整参与。
- 保留原区域、相变、建筑及事件顺序。应用前精确核对输入，发生变化的世界重新计算，稳态世界继续休眠。
- 批内任一结果校验失败时不发布整批输出，并释放所有映射。
- 新增跨世界一致性、重叠区域、输入失效、休眠唤醒和批量错误恢复测试，以及交替执行的八世界性能基准。实测与验收范围见 [合批记录](../../docs/cycletrim-gas-batch-20261111.md)。

## 2026-11-10 — 0.4.15

- Require Jlib 0.3.5 and use an atomic native completion signal to avoid waiting for unfinished simulation on the render thread. Overlap managed sub-ticks with native work while retaining the existing publication ownership barrier.
- Replace repeated per-cell mixture hashing with indexed sparse component lists. Retain every species and component order.
- Retain settled gas snapshots for all active worlds; ignore blocked solid heat changes that do not affect gas transport.
- Run gas density-driven transport in one GPU submission. Remove the incompressible projection and intermediate velocity readback; bounded face flux advances the whole interval, while non-finite device results still fail before publication.
- Run environmental radiation directly on the CPU. Paired sparse/dense benchmarks favor visiting actual emitters over packing every cell, gathering 25 neighbors twice on the GPU, and reading every world back.
- Recognize both Vacuum and 65535 as absent space backwalls. Limit space loss by elapsed time and phase amount, so small gas/liquid parcels survive initial exposure; apply the same phase fraction to every species.
- Local and runtime validation are documented separately in the synchronization report. This does not make Unity-dependent gameplay fully asynchronous.

## 2026-11-10 — 0.4.14

- Require Jlib 0.3.4 for parent-world pickup indexes, event-driven offset refresh, ordered tag candidates and bounded navigation selection. Retain native eligibility, reservation and priority checks; incompatible fetch owners retain their pipeline.
- Scope fetch/chore invalidation to parent worlds, with global invalidation for unknown scopes and the periodic freshness hook.
- Check settled gas inputs before dense staging; wake on species, temperature or geometry changes. Reuse unchanged publication records and grid blocks, and grow species storage instead of dropping records when the initial allocation fills.
- Pin immutable native publications independently of mutable simulation state. Add monotonic content revisions and reuse gas colours when publication and rendering context are unchanged.
- Distinguish fetch/offset/chore jobs and mixed-thread fetch timings in optional diagnostics.
- Validation: 5,903 fetch assertions / 1,462 differential cases; 602 Jlib assertions; production Harmony hooks and native lease concurrency checks; 140 native tests passed, 9 ignored; optimization/render/loader regressions and Release builds passed. Full ONI performance acceptance was stopped at the user's request; no FPS improvement is claimed. See [validation record](../../docs/cycletrim-cpu-rewrite-20261110.md).

## 2026-11-10 — 0.4.13

- Transport gas through equal species channels, including a single gas expanding into vacuum; preserve more than two gas components during transport.
- Settle small residual changes and reuse unchanged settled regions; changed inputs wake calculation. Blocked faces no longer create artificial pressure gradients beside walls.
- Apply space loss to all species using phase totals instead of only the Grid compatibility slot. Actual open-space gas/liquid acceptance remains pending.
- Require Jlib 0.3.3 for batched overlay reads and total breathable-mass oxygen colours. Separate texture and overlay job timings in optional diagnostics.
- Validation: 136 native tests passed, 9 ignored; targeted hardware Vulkan wall-gradient test and managed host regressions passed. Running gameplay FPS, complete liquid species equality and full mixture save persistence remain unverified or incomplete.

## 2026-11-09 — 0.4.12

- Trace 22 managed phases across the complete interval between consecutive `Game.Update` entries, including state-machine simulation/render callbacks, native prepare, job dispatch/wait, textures, animation, navigation, UI, camera, terrain and audio. Report inclusive and self time separately, track uncovered intervals and GC collection-count deltas, and discard incomplete lifecycle boundaries. Diagnostics remain off by default.
- Unify managed and native diagnostics under `--cycletrim-perf-probe`, preserving explicit native profiling settings. Add a strict JSON log analyzer with bounded-window and schema checks; callback cadence and host timings are not presented game FPS.
- Keep a manual native harness covering submission, worker execution, publication and complete state/image/event snapshots across 19 scenarios. Preserve the existing 0.4.11 simulation and publication behavior.
- Withdraw this iteration's liquid-scan shortcut, alternating idle identity changes, optional native presentation metadata, managed texture-upload gate and boxed worker payloads after their complete candidate combinations failed the original performance controls. No failed optimization remains in the production upload or worker path. Candidate source and tests remain pinned at their immutable commits, including the final rejected candidate `d374cff01fd2df4b958ef3c08beabdbe15605b33`.
- Record all four native matrices and four upload ablations, including failed controls and tail timings. The second upload ablation passed only for its frozen native library; it does not validate later combinations or establish whole-game FPS. The retained release adds diagnostics, not a newly accepted frame-rate optimization. Actual ONI and hardware GPU validation remain unavailable: [whole-chain report](../../docs/cycletrim-whole-chain-20261109.md).

## 2026-11-09 — 0.4.11

- Prepare energy and velocity for small regions that use CPU transport while a GPU is available, preserving the selected backend's inputs.
- Generate sunlight images in contiguous row tiles and reuse material coefficients within each update. Preserve per-column arithmetic, byte output and floating-point exception behavior, including overlapping worlds and override spans.
- Reuse gas transport staging capacity per GPU device, pack sparse rows directly, and find active gases through indexed membership instead of repeated linear searches. Refresh all inputs for every region, omit unused host velocity buffers on GPU paths, and preserve diffusion-mask ownership.
- Omit unused host velocity validation when GPU operators generate velocity. CPU transport retains its full validation, and generated device velocities still pass the existing CFL check before results reach world state.
- Extend the existing GPU diagnostic launch argument with sampled batch timings for simulation and waits, grid publication, textures and species publication, plus GPU activation state and the liquid-flow phase. Report elapsed time explicitly; clock reads remain disabled when profiling is off.

## 2026-11-09 — 0.4.10

- Read multicomponent texture data in bounded batches of up to 128 contiguous cells. Copy native records under one publication lease, release it, then resolve elements and compute the existing colors. This removes per-cell native lock acquisition from the batch path without holding the lock across game callbacks.
- Reuse liquid gradients already calculated for the next row, preserving the original image bytes and exceptional floating-point behavior. Scratch storage is bounded by the world width and is reused after warmup.
- Require Jlib 0.3.2 for the optional batch-provider interface. The standalone dependency bootstrap rejects older providers before loading the CycleTrim implementation and tells the player to update Jlib.
- Preserve the existing single-cell path for other providers and batch failures. Host tests cover copied-data lifetime, invalid data, nested reads, exceptions and concurrent texture workers; Unity/Mono and save-specific FPS remain separate acceptance work.

## 2026-11-09 — 0.4.9

- Reuse the existing SIMD element-ID validator before texture publication.
- Reuse unchanged grid fields after both idle publication buffers are warm, while copying accumulated flow before its periodic reset.
- Pool resource-hover traversal collections and clear object references on success or failure. Measurements and verification are recorded in [the 0.4.9 report](../../docs/cycletrim-performance-20261109.md).

## Unreleased — simulation time and complete frame measurements (2026-11-08)

- Preserve the original `SimEveryTick` input and accumulated simulation time; remove the frame patch's unconditional `2/60` second truncation.
- Measure consecutive `Game.Update` entry intervals with a monotonic clock, including the Update-to-LateUpdate gap. Derive FPS, mean, p50/p95/p99 and maximum from the same bounded window; label callback cadence and unattributed time explicitly.
- Keep inclusive method timings separate from the frame total, close re-entrant and exceptional scopes safely, reset captures across game lifetimes and frame discontinuities, and report GC collection-count deltas. Timing-only hooks remain absent when diagnostics are disabled.
- Extend real Harmony host regressions for time preservation and capture behavior. All optimization host families and the managed onim reference build pass; Steam liquid and graphical FPS acceptance remain pending.

## Unreleased — source review fixes (2026-11-08)

- Preserve the game's evaluated chore costs by removing the automatic GPU recosting patch and its unused managed bridge. The standalone jump-flood API is documented as a geometric-distance experiment; its estimates can cross walls and must not replace navigation costs.
- Accumulate the actual elapsed time of deferred far-zoom animation updates per controller. Consume it once when an update runs, including zoom and movement transitions; clear it when a stationary animation is culled.
- Make frame timing, GC sampling and periodic FPS reports obey the existing performance-diagnostics option. Timing-only patches and stopwatches are absent when diagnostics are off; the existing frame and simulation policies remain active.
- Remove the ignored target-frame-rate option. Rendering retains the existing uncapped policy instead of presenting a setting with no effect.
- Add host regressions for animation timing and diagnostic patch behavior, and refresh the multicomponent hover fixtures against the pinned Jlib implementation. Release binary checks reject the removed automatic GPU recosting types.
- Repair the pinned-reference build by supplying Jlib's asset/audio modules from the existing verified Unity package, and return the GPU submission index through the public context API instead of accessing its private queue across crates.
- Update the performance-probe source contract for synchronous reporting while retaining scheduler-ownership and generation checks.
- Restore element, disease and backwall ID validation in release simulation steps. Reuse the existing batched validators and cover invalid writes without activity flags, plus the supported empty-value sentinels.

## Unreleased — GPU simulation data flow (2026-11-08)

Committed on `main`:

- Wire wgpu/Vulkan `GpuSimulation` into the OniSim tick, on by default; `CYCLETRIM_ONISIM_GPU=0` disables it and initialization failures fall back to CPU with a log line.
- Whole-grid GPU thermal diffusion and species sensible-enthalpy conversion; reuse resident temperatures across steps, compress mixture-presence uploads and profile upload block density.
- Chain regional gas pressure projection, transport and thermal work between GPU buffers; optimize multicomponent stencil isolation.
- Sparse GPU liquid multicomponent diffusion overlapped with the CPU gas-pressure pass; limit diffusion snapshots to the active region.
- Bubbles skip empty spans, liquid droplets settle, and both share one sparse scan.
- Reuse the previous publication for idle zero-time frames (with debug-update diagnostics).
- `--cycletrim-gpu-profile` Steam launch argument sets `CYCLETRIM_GPU_PROFILE=1` for sampled GPU timing logs.
- Far-zoom render throttling retuned (static-object animation stride up to 30 frames, overlay update interval up to 30 frames; duplicants stay at stride 1–2); Jlib texture-lerper and timelapse-camera optimizations applied; frame-setting repair logs once.
- Patch installation failures are written to the console before rethrowing.

Working tree (uncommitted; compiles with `cargo check --release`, no in-game acceptance yet):

- New WGSL operators wired behind the GPU path: bubble/droplet movement, phase-transition selection, gas pressure faces with liquid hydraulic head, liquid flow, disease diffusion and growth, radiation regions, inactive-cell mass decay; shared resident SoA buffers for operator chaining.

Still pending: per-step upload/readback remains, pressure/partial-pressure publication, three or more species, full save/load, and whole-game FPS acceptance.

## Unreleased — pickup and liquid-overlay hot paths

- Preserve resource-panel semantics: enumerate the same `WorldInventory.GetPickupables(tag)` collection as vanilla, but cache `Pickupable` → `KAnimControllerBase` references with weak keys and clear only controllers highlighted by the current UI element.
- If the optimized hover pass fails after partial work, roll back its partial highlights and let vanilla own both pointer-enter and pointer-exit, preventing stuck highlights.
- Cache `KBatchedAnimController` lookup in `OverlayModes.Mode.UpdateHighlightTypeOverlay`; unsupported IL shapes retain the original call.
- Optimize `PropertyTextures.UpdateLiquid` without changing cell order or output bytes: read invariant `LiquidMaxMass` once per update and remove the overwritten `LiquidAmountOffset` calculation.
- The original `HighlightColour` setter already suppresses unchanged values; no duplicate equality guard was added.
- Pinned-reference compile and release safety checks are required; ONI runtime and before/after colony benchmarks remain pending.

## 2026-11-07 — 0.4.8

- Promote the GPU multicomponent operator's CPU upwind flux into the native tick: dense 8-channel gas tensor, pack/unpack through legacy Grid + mixture, run after `gas_phase`.
- Still no in-process Vulkan handoff (upload/readback was slower than CPU on the flow bench); Poisson pressure remains research-only. Save ABI still stores dominant element + runtime mixture overlay.

## 2026-11-07 — 0.4.7

- Aggressive multicomponent: publish `FLAG_MULTICOMPONENT_COEXISTENCE`, allow a second gas species per cell when classic `displace_gas` fails, lower parallel gate to 1024 cells / up to 16 workers. Managed shims can leave the LEGACY fail-closed path.
- Does not yet replace the full Grid ABI or GPU Poisson solver; save format still stores the dominant element only.

## 2026-11-07 — 0.4.6

- Force Unity VSync off and uncapped `targetFrameRate` at load / Game.OnSpawn / graphics apply; re-assert if something restores the default. Default `CYCLETRIM_ONISIM_WORKERS=8` when unset.

## 2026-11-07 — 0.4.5

- Always map OniSim at startup. Remove the PLib `EnableOniSimExperimental` toggle and the official-SimDLL runtime fallback. `CYCLETRIM_ONISIM_ENABLE=0` remains an emergency kill switch only.

## 2026-11-07 — 0.4.4

- Package `OniSim.Compatibility.dll` beside `implementation/CycleTrim.dll`. Without it the Jlib bootstrap failed with FileNotFoundException and the dialog misleadingly pointed at Jlib.
- Merge the Rust SimDLL toggle and GPU multicomponent acceleration toggle into a single unified option ("OniSim 仿真与 GPU 加速 / OniSim simulation & GPU acceleration").

## 2026-11-07 — 0.4.3

- Fix severe frame drop (1-2 FPS) in late-game saves caused by AsyncPathProber.Manager loop starvation: reset penalty score on throttled navigators (navigators[nav] = 0) to prevent permanent ordering priority monopolization, and bound per-tick skips.
- Optimize stationary critter navigation probe check by directly querying cached CreaturePathFinderAbilities.canTraverseSubmered, eliminating repeated database and attribute lookups.
- Disable experimental animation symbol optimization by default to avoid Mono JIT unaligned read overhead on Linux x64.
- Disable OniSim runtime mapping by default in CycleTrim and the standalone
  loader. The official SimDLL remains active unless the experimental option is
  explicitly enabled.
- Rename the PLib opt-in key to `EnableOniSimExperimental`; do not reuse the
  old persisted `EnableOniSim` key, preventing upgrades from silently
  retaining the previous default-true takeover.
- Keep the native library packaged for opt-in testing; this changes runtime
  activation policy, not the shipped native artifact.

# Changelog / 更新日志

Generated from `git log -- mods/CycleTrim`.

## Unreleased — 2026-10-30

- Add restart-required Full / Half / Quarter conduit display refresh. Full remains
  the default; reduced modes sample geometry and sprite phase while preserving
  simulation calls, the outer animation clock, audio and every-frame drawing.
- Invalidate display reuse on simulation/topology changes, visible bounds, world,
  style and resource changes. Empty returns, partial failures, reentry and cleanup
  cannot publish old or incomplete meshes; incompatible rendering patches fall back.
- Validate real Harmony dispatch, late patches and failure paths. Retain complete
  paired synthetic measurements, including slower controls and failed iterations;
  game performance and Unity/Mono acceptance still require Steam-launched testing.

- Guard transformer circuit-resolution callbacks before reusing power-overlay
  answers. Real Harmony dependency patches now retain original per-query
  results and callback counts, including physical and virtual circuits.
- Create conveyor index scopes lazily, pass the lease through the rewritten
  call site, and preserve nested cleanup with an injected finally. Short and
  early-return paths avoid the former unconditional Harmony wrappers; nested
  calls retain an isolated barrier and invalidate their parent's index.
- Stop animation comparisons after the first changed field and retain the
  original remaining stores. Use an exact stack-local float bitcast to avoid
  explicit-layout union temporaries; pointer access is limited to value parameters.
- Add paired prior/current regression-recovery measurements, exact-bit property
  checks, and exception/control-flow regressions. Preserve unsuccessful trials
  and distinguish controlled JIT measurements from default-runtime checks.
- Add opt-in conveyor membership indexing scoped to one path-construction call.
  Build only after repeated scans, retain first positions, and discard the index
  on list edits, nested calls and exceptional exits.
- Add opt-in animation override field comparison using exact float bits. Keep
  original writes and errors in order, coalesce redundant version increments,
  and preserve original dirty behavior after a partial-write failure.
- Extend the real-Harmony host suite and paired benchmarks with short/early-hit
  conveyor controls and changing/unchanged animation workloads. The new options
  require a restart; runtime acceptance remains separate from host evidence.

- Independently implement save type metadata reuse inspired by oni-moono: cache
  only immutable CLR type metadata, preserve other reflection queries, and use
  weak keys so collectible types are not retained.
- Reuse circuit demand only inside each power overlay update, with manager
  identity, thread-local scopes, nested-update invalidation, exception cleanup
  and bounded storage. Unknown electricity interface implementations and
  conflicting Harmony callbacks retain original queries.
- Add separate restart-required settings (metadata on, power reuse opt-in), real Harmony host regressions, exact
  synthetic output checks and paired performance measurements. These do not
  establish Unity/Mono save/load, DLC compatibility or game FPS improvements.

## 2026-10-22 — 0.4.0

- Bundle the OniSim Rust core for Windows x64, macOS x64 and Linux x64 in one
  Workshop ZIP. The PLib option defaults to enabled on each platform; restart is
  required after changing it. Unsupported game profiles retain the original core.
- Build and test each native target on its own CI runner, including native export
  binding, initialization and shutdown through the production platform loader.
  CI/host tests do not establish Windows or macOS ONI runtime compatibility.
- Require all three binaries, matching source fingerprints and matching binary
  checksums before the Steam publisher accepts a CycleTrim release.

- Retain the queued navigation stamp when a worker dequeues just
  before the main thread advances its tick. Linked production-patch regressions
  cover that interleaving and late callbacks after unregistering a navigator.
- Store validated OniSim thermal commands inline and append energy batches
  directly, removing per-command payload allocations while preserving ABI bytes
  and processing order. The Release native suite passes 47 tests; whole-game and
  four-worker performance acceptance remain separate.
- Install Harmony patches once through the native mod loader. The previous extra
  `PatchAll` duplicated callbacks, probe samples and invalidation work, and tried
  to rewrite the already-rewritten path-probe queue limit.
- Accept explicit `--cycletrim-perf-probe` for Steam-launched diagnostics, keeping
  profiling off by default. Use OniHarness for bounded headless steps and inspect
  native progress, CPU cost and paging separately from rendering/control latency.

## 2026-09-19 — compatibility correction

- Stop patching `SmartReservoir.OnSpawn` and `SmartReservoir.UpdateLogicCircuit(object)`. Pinned 744825 source shows repeated equal-value `SendSignal` calls remain observable through `LogicEventSender.SetValue` / `LogicValueChanged`, so suppressing them is not behavior-equivalent.
- Restore vanilla `SmartReservoir` signal/event behavior for stock reservoirs and third-party buildings that reuse the component. This is a correctness/compatibility correction, not a performance gain; real ONI runtime acceptance is still required before merge.

## 2026-09-12 — 0.3.2

- Invalidate path-probe results when replacement work is queued, discarded, unsupported, or fails; invalidate cached navigation state when the `NavGrid` object changes.
- Preserve immediate fallback for unsupported critter abilities and invalid cells, and avoid integer overflow when calculating worker admission limits.
- Add six executable policy regression groups. Game assembly compatibility and in-game performance still require release validation.

## 2026-08-23

- CycleTrim 现在识别 ONI 的非空回退差事 `IdleChore`，空闲复制人的拾取和差事刷新直接走原版即时路径。
- `Manager.TickFrame()` 的 IL 不匹配时，CycleTrim 只跳过异步路径探针配额优化，不再让整个 Mod 加载失败。
- CycleTrim now recognizes ONI's non-null fallback `IdleChore`; idle pickup and chore refreshes use the vanilla immediate path.
- When `Manager.TickFrame()` IL does not match, CycleTrim skips the async path-probe quota patch instead of aborting the whole mod.

## 2026-07-17

- [a81b712](https://github.com/LIghtJUNction/OniMods/commit/a81b7122177b73a8d4866168192251c5463e9e68): `fix(cycletrim): guard reservoir spawn signal`
- [c328e0e](https://github.com/LIghtJUNction/OniMods/commit/c328e0eb009cceacdcbf2e0e1558bb660cde2bb8): `perf(cycletrim): optimize busy duplicant chore updates`
