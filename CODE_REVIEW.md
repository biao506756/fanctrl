# Code Review — fanctrl v0.4

> 审查角色：照骨（Code Reviewer）｜分层：.NET 8 WPF + DDD
> 审查范围：T1 多源混合(Domain) · T2 数据驱动主板 Profile(HAL) · T3 控制器测试(HAL.Tests) · T4 混合曲线 UI(Presentation)
> 编译/测试：项目级 `dotnet build` 全绿（0 错误，仅测试替身 2 个 CS0067 警告）；`dotnet test` Domain 26/26、HAL 64/64 全过。

## 结论：**IS_PASS**（复检于 v0.4 C1 修复后）

首轮（IS_FAIL）的唯一阻断项 **C1 已闭环**：`BoardProfileLoader.cs:143` 用 `try` 包裹校验循环，`:147` 以 `if (channel is null) continue;` 跳过 null 通道元素，`:182` 以 `catch (Exception ex)` 兜底仅跳过该文件；新增回归测试 `Null_channel_element_is_skipped_without_throwing`。复检已读源码确认（非仅信摘要），HAL.Tests 64/0 全绿（原 63/0 + 1 新回归）。

`dotnet build` 全绿（0 错误）；`dotnet test` Domain 26/26、HAL 64/0 全过。

M1/M2/M3 为**不阻断**项（"已实现未接线 / 优化"），不影响本次交付，但应排期 **T6 接线**（见下方标注）。

---

## Critical（必须修，否则 IS_FAIL）

### ~~C1（已闭环）~~ — BoardProfileLoader 对含 null 通道元素的坏 JSON 抛未处理异常 ✅ 已修复
- 原位置：`src/FanTuner.HAL/Profiles/BoardProfileLoader.cs:143-175`（`TryParse` 的 channel 校验循环；原 `:145` 直接访问 `channel.Name`）
- 原触发链：`FanTachService.cs:26` → `BoardProfileLoader.TryGet` → `LazyDefault` 工厂抛 → 启动崩溃。
- **修复（已核验，复检读源码确认）**：
  - `BoardProfileLoader.cs:143` 用 `try` 包裹整个 channel 校验循环；
  - `:147` `if (channel is null) continue;` 跳过 null 通道元素；
  - `:182` `catch (Exception ex) { logger?.LogWarning(...); return false; }` 兜底——任何意外异常只导致该文件被跳过、绝不冒泡。
  - 新增回归测试 `Null_channel_element_is_skipped_without_throwing`（BoardProfileLoaderTests.cs:168）。
- 复检结果：HAL.Tests 64/0 全绿（原 63/0 + 1 新回归），`dotnet build` 0 错误。C1 阻断项已消除。

---

## Major

### M1 — 控制循环未消费 SourceMix（已知状态：能力已实现未接线，不阻断，排期 T6）
- `src/FanTuner.Application/ControlLoop/ControlPolicyEngine.cs:99-122`，尤其 `:118` `FanCurveCalculator.Evaluate(policy.Curve, temperature.Value, prior)` 调的是单源 3 参重载。
- `src/FanTuner.Domain/ValueObjects/FanChannelPolicy.cs:12`（`Curve` 字段，无独立 `SourceMix`）。
- **事实**：全代码库只有 `Evaluate(curve, temp, sourceTemps, ...)` 多源重载的**定义**，Application 层**无任何调用点**（`sourceTemps` 仅出现于 Domain 注释）；`TemperatureSourceResolver.Resolve` 只产出单一温度，从不构造 `sourceTemps` 字典；`FanChannelPolicy` 也无 `SourceMix` 字段。
- **判断**：属"能力已实现但未接线"，**不是隐藏 bug 导致混合失效**。Domain 的 `ResolveMixedTemperature` 逻辑正确、单测充分（`FanCurveMultiSourceTests`）；UI 正确写入并经 `ProfileJsonSerializer`/`ProfileConfigurationNormalizer` 往返保留（已确认 `NormalizeCurve` 不剥离 `SourceMix`）。运行时风扇按 `policy.TemperatureSource`（单源）驱动，混合权重完全未被消费。
- **已知状态 / 排期**：此为本轮明确标注的"已实现未接线"项，**不影响 v0.4 交付**，但应排期 **T6 接线**。
- **接线时的集成契约（须记录）**：后端接线时，`sourceTemps` 字典键**必须**等于 `TemperatureSourceMode` 枚举名字符串（`mode.ToString()`，如 `"CpuCcdAverage"`/`"MaxCpuGpu"`），与 T4 UI 写入的 `SourceMixItem.SourceId` 完全一致（UI 在 `FanChannelViewModel.cs:285` 以 `mode.ToString()` 写入）。若后端误用传感器 Identifier（如 `"/amdcpu/0/temperature/0"`）做键，则 `TryGetValue` 全 miss → `ResolveMixedTemperature` 静默回退上一拍/单源温度 → **混合静默失效（无崩溃）**。另须确认 `ChannelPolicyResolver`/`DefaultFanPolicyFactory` 把 `FanCurve.SourceMix` 透传到 `policy.Curve`。

### M2 — 数据驱动 BoardProfile 已加载未消费（**T6① 已闭环：2026-07-24**）
- 原问题（v0.4）：`FanTachService.BoardProfile` 与 `SuperIOAutoDetector.TryResolveBoardProfile` 全库无消费方，`FanChannelMap` 字段在运行时未生效。
- **T6① 修复**：
  - `FanChannelMap` 增 `PwmIndex`/`TachIndex`/`FanRole Role` 字段；`BoardProfileLoader` 注册 `JsonStringEnumConverter`（否则 `"role":"Cpu"` 无法反序列化、profile 静默 null）；`msi_b550m_mortar.json` 补全三通道映射。
  - `IFanTachService` 暴露 `ResolvedBoardProfile`；`LhmFanControllerBase` 新增 `ResolveChannel(pwmIndex)` 优先查 `BoardProfile.Channels`、fallback legacy `MotherboardFanProfiles`；`SuperIOAutoDetector` 在创建控制器时传入 `tachService.ResolvedBoardProfile`。
  - 新增 `BoardProfileControllerMappingTests` 4 用例（BoardProfile 优先 + legacy 回退）。
- **验收**：HAL 68/0（原 64 + 4），Application 47/0，Domain 26/0，Presentation 0 错。**M2 已生效，用户 MS-7C94 主板数据驱动映射在运行时可用。**

### M3 — `PushSourceMixToCurve` 每次权重变更整体重建 FanCurve，引发 PropertyChanged 风暴
- `src/FanTuner.Presentation/ViewModels/FanChannelViewModel.cs:336-361`；触发点 `:319-323`（`OnMixItemPropertyChanged` 监听 `Weight`，每次 slider 拖动都调用）。
- **问题**：每次 `Weight` 微调都 `new FanCurve {...}` 并重设 `EditingCurve`（因 `FanCurve.SourceMix` 为 `init-only` 被迫重建），触发 `OnEditingCurveChanged` 发出约 11 个 `OnPropertyChanged` + 编辑器 `Redraw()`。拖动滑块时为高频事件，造成不必要的 UI 重绘/绑定刷新。属性能抖动，**非正确性问题**。
- **修复**：权重变更无需重建整条曲线——可把 `FanCurve.SourceMix` 改为可变集合并加 `UpdateSourceMix` 方法只替换该字段，或对 `Weight` 变更做轻量节流/仅在提交时重建。

---

## Minor

- **m1 UI 线程守卫缺失**：`FanChannelViewModel.cs:336` 等。`PushSourceMixToCurve` 与 `SourceMixItems` 变更均假设在 UI 线程；`ObservableCollection<SourceMixItem>` 与重设 `EditingCurve` 非线程安全。当前所有调用方（按钮、Weight slider、routed event）确在 UI 线程，风险低，但无 `Dispatcher`/断言守卫，未来若有后台线程（如实时预览刷新）改动会抛。建议加注释或守卫。
- **m2 硬编码绘图常量（非颜色）**：`FanCurveEditorControl.xaml.cs:197-200`（`minTemp=20f`/`maxTemp=100f`）与 `:430-441` `GetPlotRect` 中常量、`padLeft=30` 等重复散落多处，易漂移。建议提取为私有 `static readonly`。
- **m3 依赖版本一致性**：`src/FanTuner.HAL/FanTuner.HAL.csproj:9-10` 的 `Microsoft.Extensions.Logging.Abstractions 10.0.9` / `System.Management 10.0.2` 与 `LibreHardwareMonitorLib 0.9.6` 轨道混杂，版本号偏高。建议确认这些包在目标运行时可用。
- **m4 测试替身告警**：`tests/FanTuner.HAL.Tests/Fakes/FakeFanHardware.cs:113-114` `SensorAdded`/`SensorRemoved` 事件声明但从未使用 → CS0067。无害，建议移除或触发以消警告。
- **m5 解决方案文件 `.slnx` 与 .NET 8 SDK 不兼容**：`FanTuner.slnx` 用 `<Solution>` 新格式，需 .NET 9+ SDK（或 VS 17.12+）才能 `dotnet build FanTuner.slnx`；本地 `dotnet 8.0.423` 直接解析报错 `MSB4068`。已用项目级 `dotnet build *.csproj` 确认全部工程 0 错误。若 CI 仍用 .NET 8 SDK，需升级 SDK 或改回 `.sln`。

---

## 已知"裂隙"确认

**控制循环未消费 SourceMix — 判断：能力已实现但未接线，不是隐藏 bug。**
- 运行时混合权重被忽略（风扇按单源 `policy.TemperatureSource` 驱动）。Domain 多源求值正确（`ResolveMixedTemperature` 归一化/缺失源忽略/全缺失回退逻辑无误）且单测充分；UI 持久化正确（`ProfileJsonSerializer` camelCase 序列化 + `NormalizeCurve` 不剥离 `SourceMix`）。缺口仅在后端把 `sourceTemps` 接到 `Evaluate` 多源重载。
- ⚠️ 接线红线：字典键必须等于 `TemperatureSourceMode` 枚举名（否则静默失效，见 M1）。

**回退路径 — 保底不破 ✅（C1 已闭环，不再受牵制）**
- 未命中 BoardProfile 时，`FanTachService.ActiveProfile`（legacy `MotherboardFanProfiles`）仍是来源真相（`:25` 先于 `:26` 设置）；C1 修复后 `BoardProfileLoader.TryGet`（`:26`）不会再抛，构造函数可正常完成，回退保证成立。

---

## 可操作修复项（复检后）

1. ~~**C1（原阻断）**~~：已闭环。`BoardProfileLoader.TryParse` 的 channel 循环已加 `if (channel is null) continue;`（`:147`）并用 `try`/`catch (Exception)`（`:143`/`:182`）兜底仅跳过该文件；新增 `Null_channel_element_is_skipped_without_throwing` 回归测试。**无需再改。**
2. ~~**M1（T6 已闭环）**~~：控制循环已消费 `SourceMix`（详见 v0.4 收尾记录），端到端可用。
3. ~~**M2（T6① 已闭环）**~~：`FanChannelMap` 已接入 `LhmFanControllerBase`，数据驱动映射生效（见上方 M2 节）。
4. **M3（优化，v0.5 排期）**：按需重构 `SourceMix` 更新方式，消除权重拖动时的整曲线重建。

> **复检结论：IS_PASS。** C1 阻断项已闭环（HAL.Tests 64/0 → T6① 后 68/0）；M1/M2 均已接线并验证生效；仅 M3 优化项待 v0.5。
