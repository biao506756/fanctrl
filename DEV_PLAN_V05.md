# FanTuner 开发计划 v0.5 — 地基重构 + UI 重做

> 本文档由庄主（飙）基于 3 路架构审计 + 3 路 UI 审计的 MoA 收敛合成。
> 审计来源：`参考/` 与 `参考项目/` 下的 LibreHardwareMonitor / nbfc / LenovoLegionToolkit / Universal-x86-Tuning-Utility / g-helper / SidebarDiagnostics。

---

## 0. 决策摘要（MoA 收敛结论）

**地基策略：不推倒重来，精准移植。** 现有 DDD 分层骨架（Domain/Application/HAL/Presentation + `Infrastructure.ServiceCollectionExtensions` 组合根）是健康的，缺陷集中在启动降级、数据驱动半吊子、UI 结构。

**可直接照搬的项目（按价值排序）：**

| 维度 | 照搬对象 | 理由 |
|------|---------|------|
| **UI 骨架** | **LenovoLegionToolkit.WPF** | 与 fanctrl **同为 WPF-UI (lepo.co) v2.1.0**，零栈差异；自带 `FanCurveControl.xaml`（Canvas 曲线编辑器）、`NavigationStore`+`Frame` 左导航、`TrayHelper`、`SensorsControl` Card 仪表盘 → **直接改造成风扇界面代价最小** |
| **MVVM 架构** | Universal-x86-Tuning-Utility | 最干净的 MVVM：`Generic Host` + `PageService`/`INavigationService`（比 LLT 的手写 Autofac 导航更规范），且**天然是风扇领域**（`FanControl.xaml` 页 + `Fan Configs\*.json`） |
| **交互范式** | g-helper | "性能预设档（静音/平衡/性能）为一级交互、曲线编辑为进阶" + 托盘常驻 + 右击快捷切换，经海量用户验证 |
| **数据驱动** | nbfc | 210 个 XML 板型配置（`FanControlConfigV2`）+ `Timer+温度滤波+阈值曲线+CriticalMode` 控制循环 |
| **硬件后端** | LibreHardwareMonitor | 已用；改走 `IControl.SetSoftware(0–100)` 正道，别自己包寄存器 |
| **设置写盘** | g-helper `AppConfig` | 原子 `File.Replace` 写 + 正则恢复 + 双备份 |

**明确不搬：** g-helper 的 WinForms 结构（全局 static，反面教材）；FanControl（参考目录只有二进制，无源码）；SidebarDiagnostics 仅借其 OxyPlot 实时折线思路。

---

## 1. Phase 0 — 地基修复（先决，不依赖 UI 重做）

> 目的：先消除会让程序崩/让"数据驱动"名不副实的缺陷，给后续 UI 与配置重构打底。

| # | 任务 | 来源 | 验收 |
|---|------|------|------|
| P0-1 | **启动期 HAL 初始化包 try/catch，优雅降级**：`HardwareSession.InitializeAsync:51` 的 `_computer.Open()` 加保护，失败不冒泡到 `App.OnStartup:140`(async void) 崩溃，改为禁用风扇控制 + 提示 | 架构 D1 | 模拟 LHM 初始化抛异常时，进程不崩、UI 进入"只读监控"态 |
| P0-2 | **BoardProfile 限幅/换算真正消费**（兑现 v0.4 承诺）：`LhmFanControllerBase.GetSpeedAsync:196` 乘 `RpmMultiplier`；`SetDutyAsync:268` 用每通道 JSON `MinDuty/MaxDuty` 替代仅全局 `FanDutyLimits.Clamp`；`SensorId` 接到温度源解析 | 架构 D2 | MS-7C94 档设 MinDuty=20 时，占空比不被压到 0；RPM 按倍率换算正确 |
| P0-3 | **清死代码**：`SuperIOAutoDetector.TryResolveBoardProfile`（全局无调用）删或接入；统一解析入口到 `FanTachService.ResolvedBoardProfile` | 架构 D3 | grep 无孤儿方法 |
| P0-4 | **曲线图硬编码 Catppuccin 调色板清理**：`FanCurveEditorControl.xaml.cs:211,264,284,292,307` 的 `0x89B4FA` 等改为 `DynamicResource`；`App.xaml:33-35` 半透明红危险色改为 token | UI D8/D9 | Grep 业务代码硬编码色归零（含曲线编辑器） |
| P0-5 | **芯片识别字符串嗅探增强**：`SuperIOAutoDetector:34-43` 的 `Name.Contains("NCT"/"ITE")` 加 fallback 列表，防双品牌固件名漏判 | 架构 D10 | — |

**Phase 0 出口门禁：** build 0 错 + HAL/Application/Domain 测试全绿 + 启动降级有测试覆盖。

---

## 2. Phase 1 — UI 结构重做（核心，照搬 LLT 骨架）★ 用户重点

> 审计结论：当前 UI 需**结构重做**（非小修），但曲线编辑器/浮窗/托盘组件质量尚可、保留。
> 直接以 **LenovoLegionToolkit.WPF** 为骨架（同 WPF-UI 栈），吸收 UXTU 的干净导航架构。

| # | 任务 | 照搬来源（file:line） | 验收 |
|---|------|----------------------|------|
| P1-1 | **主窗体改 NavigationStore + Frame 左导航**：导航项=设备列表/曲线/监控/设置，右侧 Frame 承载详情。`LenovoLegionToolkit.WPF/Windows/MainWindow.xaml:85`（`wpfui:NavigationStore` + `custom:NavigationItem`） | LLT:85 | 左导航可切换四个页面，无整窗重建 |
| P1-2 | **左导航"风扇/设备列表"**：选中风扇 → 右主区显示该风扇详情（曲线+实时仪表）。解决"无设备导航、编辑区拥挤" | UI D4 / LLT SensorsControl | 切换风扇 1 次点击，无需在 DataGrid 找下方区 |
| P1-3 | **复用并强化 `FanCurveControl.xaml`**（LLT 现成 Canvas 曲线编辑器）：加实时 temp/duty 数值标签、网格吸附、防温度点倒置（`UpdatePoint` 排序索引改点导致反转）、放大命中区（当前仅 8-10px）。解决"曲线不好拖、可倒置" | UI D5 / LLT `Controls/FanCurveControl.xaml` | 拖动有数值反馈、不能拖出顺序反转、命中区 ≥16px |
| P1-4 | **主区可滚动**：根容器包 `ScrollViewer`，解决小屏裁切（当前 `MainWindow.xaml:21` DockPanel 无滚动、MinHeight=580 内容超长被截） | UI D2 | 低分辨率下底部 Tab/通道曲线可滚动查看 |
| P1-5 | **Card 仪表盘（转速/温度/占空比一眼可见）**：复用 LLT `Controls/Dashboard/SensorsControl.xaml` 的 Card 列表范式 | LLT SensorsControl | 关键读数首屏可见，不与"实时概览"Tab 重复（去冗余 UI D7） |
| P1-6 | **托盘常驻 + 开机自启**：用 UXTU 式 `ui:TitleBar.Tray` 内嵌 `ui:NotifyIcon`（`Universal x86 Tuning Utility/Views/Windows/MainWindow.xaml:90`）+ `App.xaml.cs:229` 互斥单实例；右击菜单镜像导航项（LLT `Utils/TrayHelper.cs:43`）；自启用任务计划（g-helper `Startup.cs:177-214` LogonTrigger） | UXTU:90 / LLT TrayHelper / g-helper Startup | 关闭=最小化托盘有气泡提示（修 UI D10）；右键可切页面/性能档 |
| P1-7 | **增量更新替代全量重建**：`MainViewModel.cs:468-590` 的 `Fans.Clear()+重加` / `SensorGroups.Clear()` / `PerformanceMetrics.Clear()` 改为 diff 增量更新 + 异步 `Dispatcher`（当前同步阻塞主线程导致闪烁） | UI D3 | 高频刷新无列表闪烁、主线程不卡 |
| P1-8 | **混合温度源表达清晰化**：入口从超长复选框改为独立导航项/页面，权重滑块旁实时显示"有效混合结果温度"，说明归一化语义 | UI D6 | 用户能看懂"加权"含义、看到混合结果 |

**Phase 1 出口门禁：** 主窗体可导航 + 可滚动 + 托盘常驻；曲线编辑器可用；无闪烁；暗色模式统一（无硬编码色）；**Presentation 首次有单元测试**（当前缺口）。

---

## 3. Phase 2 — 数据驱动配置（nbfc 模式）

> 解决"加新主板要改代码" + 让 P0-2 的限幅真正可配置。

| # | 任务 | 照搬来源 | 验收 |
|---|------|---------|------|
| P2-1 | **XML 板型配置体系**替代 `MotherboardFanProfiles` 硬编码 + 与现有 `BoardProfile` JSON 合并：采用 nbfc `FanControlConfigV2` 结构（`Configs/*.xml`，每风扇含 `ReadRegister/WriteRegister/MinSpeedValue/MaxSpeedValue/TemperatureThresholds/FanSpeedPercentageOverrides`） | nbfc `Configs/ASUS Vivobook X580VD.xml` | 新增主板只需加 XML，零代码改动 |
| P2-2 | **配置加载/校验/容错**：参考 nbfc `FanControlConfigManager` + fanctrl 已有 `BoardProfileLoader` fail-safe（C1 已修） | nbfc / fanctrl 现有 | XML 损坏不崩、给出可读错误 |
| P2-3 | **温度源可配置**：把 `TemperatureSourceWeight` 的来源绑定到 LHM 传感器（已在 v0.4 有运行时支持，Phase 1 解决 UI 表达） | v0.4 + nbfc | — |

**Phase 2 出口门禁：** 用一份新 XML 即可驱动一块未在代码里登记的主板；P0-2 限幅从 XML 读取生效。

---

## 4. Phase 3 — 控制循环（nbfc 模板）

| # | 任务 | 照搬来源 | 验收 |
|---|------|---------|------|
| P3-1 | **Timer 驱动控制循环**：`FanControl.cs` 的 `Timer`(`EcPollInterval`≈3000ms) → `UpdateEc`：读温 → `ArithmeticMeanTemperatureFilter` 平滑 → 每风扇 `SetTargetSpeed(temp)` | nbfc `FanControl.cs` | 循环稳定、温度抖动不引发占空比抖动 |
| P3-2 | **CriticalMode 超温全速保护**：超 `CriticalTemperature` 强制全速 | nbfc `Fan.cs` CriticalMode | 超温立即全速，不卡阈值 |
| P3-3 | **去冗余 Update()**：合并 `FanTachService.RefreshRecursive:70` 与 `LhmFanControllerBase` 内重复 `_hardware.Update()`（架构 D5） | 架构 D5 | 每 tick 每风扇只 Update 一次 |

**Phase 3 出口门禁：** 控制循环单测覆盖（温度滤波 + 阈值曲线 + CriticalMode）。

---

## 5. Phase 4 — 预设档交互（g-helper 范式）

> 让大多数用户零学习成本上手，曲线编辑作为进阶。

| # | 任务 | 照搬来源 | 验收 |
|---|------|---------|------|
| P4-1 | **性能预设档为一级交互**：静音/平衡/性能，每档内置默认曲线（`g-helper AppConfig.cs:304-335 GetDefaultCurve`），在左导航/托盘右键可直接切换 | g-helper Fans/AppConfig | 一键切档，曲线随之切换 |
| P4-2 | **曲线编辑进阶化**：高级用户可逐档改曲线（复用 P1-3 强化后的 `FanCurveControl`） | g-helper Fans.cs:1496-1687 | — |
| P4-3 | **Staged Apply**：改动暂存、`Apply` / `auto-apply` 勾选才生效（避免误改即应用） | g-helper Fans.cs:967-975 | 改动不立即应用，确认后生效 |

**Phase 4 出口门禁：** 预设档切换端到端可用；staged apply 行为正确。

---

## 6. Phase 5（可选）— CLI（LLT IPC 模式）

| # | 任务 | 照搬来源 | 验收 |
|---|------|---------|------|
| P5-1 | **薄 CLI 客户端经 IPC 与后台 WPF 通信**：`LenovoLegionToolkit/CLI/Program.cs` 仅 `System.CommandLine` 解析，全调 `IpcClient.*Async`；WPF `App.xaml.cs:140` 起 `IpcServer`。硬件逻辑零重复 | LLT CLI/IPC | CLI 查/设风扇不重复硬件访问 |

---

## 7. 质量门禁 / 测试补强

- **新增 `FanTuner.Presentation.Tests`**（当前全无）：覆盖 P1-7 增量更新、P1-3 曲线防倒置、导航 VM。
- **新增启动/DI 装配测试**：覆盖 P0-1 降级路径、`Infrastructure.ServiceCollectionExtensions` 组合根。
- 延续既有 xUnit 标准（Domain/Application/HAL 已 141/0 绿）。

---

## 8. 风险与"不做的事"

- ❌ 不搬 g-helper 的 WinForms 结构（全局 static 反面教材），只借其交互决策与设置写盘逻辑。
- ❌ 不搬 FanControl（无源码，仅方向参考）。
- ⚠️ SidebarDiagnostics 框架老旧（.NET Framework 4.7.2 + 非 Fluent），仅借 OxyPlot 实时折线绘制思路做转速/温度趋势窗。
- ⚠️ LLT/UXTU 均为笔记本控制，fanctrl 是台式机 SuperIO 控制——照搬 UI 骨架与导航，但硬件抽象层仍走 LHM `IControl`，不搬其 ACPI/WMI 后端。
- ⚠️ 曲线图组件从 LLT 搬来后需强化（实时数值/防倒置/大命中区），LLT 原版较简。

---

## 9. 建议执行顺序

```
Phase 0（地基修复，约 2-3 天）
   ↓ 门禁：不崩 + 数据驱动真生效
Phase 1（UI 重做，约 3-5 天）★ 用户重点
   ↓ 门禁：可导航/可滚动/托盘/无闪烁
Phase 2（数据驱动配置）
Phase 3（控制循环）
Phase 4（预设档交互）
Phase 5（CLI，可选）
```

**最小验证闭环（若想先看到效果）**：先只做 **Phase 0 的 P0-1（启动降级）+ P0-2（限幅生效）**，把 v0.4 "半吊子数据驱动"补全，再启动 Phase 1 UI 重做。
