[img]https://media.githubusercontent.com/media/LIghtJUNction/OniMods/main/.agents/skills/oni-workshop-description/assets/ai-generated-congratulations.png[/img]
[h1]恭喜！[/h1]
[b]这个 Mod 完全由 AI 生成！[/b]
第三方库与原版游戏素材各有原作者，继续适用其署名和许可。

[h1]高风险实验 · 只用可丢弃的测试档[/h1]
[b]先备份原档。不要用主基地试。[/b] CycleTrim 0.4.28 改动底层模拟，可能导致崩溃、物质丢失、流动异常、存档损坏或 Mod 冲突。
[img]https://images.steamusercontent.com/ugc/16577396228254920349/E0581ED77C159C8ABA71A6CA55B3B08007A9A918/[/img]
请新开测试世界，或另存一份副本，只在副本上实验。混合存档需要能读取专用格式的 OniSim。旧版可能拒绝读取，卸载或降级也未必能恢复。想继续原来的基地，请回到原配置并加载备份。

[h2]同一格里能有两种气体吗？[/h2]
[img]https://images.steamusercontent.com/ugc/14905546925537533009/9D7C0407DD68B8F21B448B3A56740705B52036DC/[/img]
放大两种气体相接的一格。青色是氧气，橙色是二氧化碳。CycleTrim 尝试分别记录它们的质量，追踪流动和混合。图中粒子用于示意，实拍在下方。

取货候选已按顺序排列时跳过排序，资源栏高亮和液体动画复用内存。切换流向滤镜时，管道材质会立即刷新。Linux U60-766861 仍使用原版模拟器。大基地测试中仍有卡顿，未测出整局提速。建议使用 Jlib 0.3.12。

[h2]怎样安装[/h2]
[img]https://images.steamusercontent.com/ugc/13371466658379578415/412929BE8740937097C604FDF5417B8D074FC3E9/[/img]
[url=https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839]订阅 Jlib[/url]（0.3.10 或兼容的新版本），再订阅本页。在「模组」里把 Jlib 排在 CycleTrim 上方，启用两者后重启游戏。
在模组选项中查看设置。遇到异常，先停止覆盖存档，再记录游戏版本、平台、复现步骤和去掉个人信息的日志。

[h2]哪些结果已经看到了？[/h2]
Linux x64 的 U60（763796）开发测试里，6 个氧气与二氧化碳混合格保存并重载后，质量与温度保持一致。Windows 和 macOS 原生适配仍限 744825，尚待实机验证。管道、建筑和长期存读档还在测试，GPU 实验也没有证明整局帧率提升。

[url=https://github.com/LIghtJUNction/OniMods/blob/main/docs/cycletrim-u60-multicomponent-live-20261120.json]测试记录[/url] · [url=https://github.com/LIghtJUNction/OniMods/blob/main/mods/CycleTrim/OniSim/docs/save-format.md]混合存档格式与 ONIMIX 扩展[/url]

下面是开发阶段的手绘图与实拍。旧信息卡上的分压 0 是占位值，目前压力和分压都不可用。

[url=https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/mods/CycleTrim/docs/images/handdrawn-gpu-explainer-zh.gif]GPU 手绘图[/url] · [url=https://media.githubusercontent.com/media/LIghtJUNction/OniMods/main/mods/CycleTrim/docs/images/experimental-gas-mix.png]气体[/url] · [url=https://media.githubusercontent.com/media/LIghtJUNction/OniMods/main/mods/CycleTrim/docs/images/experimental-liquid-mix.png]液体[/url] · [url=https://media.githubusercontent.com/media/LIghtJUNction/OniMods/main/mods/CycleTrim/docs/images/experimental-species-card.png]旧版信息卡[/url]

[url=https://github.com/LIghtJUNction/OniMods/blob/main/mods/CycleTrim/README.md]详细说明[/url] · [url=https://github.com/LIghtJUNction/OniMods/issues]反馈问题[/url]
