# FanTuner v0.2.0 — 代码评审报告

> **评审方法**：Superpowers Phase 6 (Code Review)
> **评审人**：飙（庄主）
> **日期**：2026-07-24
> **范围**：全仓库 (117 src + 18 test + 3 测试工程 + 50 测试用例)

---

## 1. 项目概览

| 维度 | 评估 |
|------|------|
| **架构** | DDD 分层清晰（Domain → HAL → Application → Infrastructure → Presentation），依赖方向正确 |
| **代码量** | ~120 源文件，核心逻辑精简，无过度设计 |
| **测试覆盖** | 3 层测试工程，50+ 用例，覆盖核心 Domain + Application + HAL |
| **安全性** | 温度上限、风扇安全回退、写入失败累积阈值、退出恢复——多层兜底 |
| **可维护性** | 良好；命名一致，职责边界清晰 |
| **成熟度** | MVP 已达成，v0.2.0 功能完整度高 |

---

## 2. 问题分级

> **2026-07-24 更新**：3 个 Critical 已修复（详见下方各条目）。

### 🔴 Critical（阻塞 — 已修复 ✅）

#### C1. ✅ 已修复 — `HardwareSession.DisposeAsync()` 异步同步混用

**文件**：`src/FanTuner.HAL/HardwareSession.cs:61`

```csharp
public ValueTask DisposeAsync()
{
    foreach (var controller in _fanControllers)
        controller.DisposeAsync().AsTask().GetAwaiter().GetResult();  // ❌ 阻塞调用
    _computer.Close();
    return ValueTask.CompletedTask;
}
```

- **问题**：`GetAwaiter().GetResult()` 在有 `SynchronizationContext` 的上下文中（如 WPF UI 线程）会导致死锁。
- **修复**：改为 `await` 或使用 `Task.WhenAll`：

```csharp
public async ValueTask DisposeAsync()
{
    foreach (var controller in _fanControllers)
        await controller.DisposeAsync();
    _computer.Close();
}
```

---

#### C2. ✅ 已修复 — `LhmFanControllerBase.SetDutyAsync()` 硬编码 PWM 下限 20%

**文件**：`src/FanTuner.HAL/Controllers/LhmFanControllerBase.cs:249`

```csharp
var clamped = (float)Math.Clamp((int)dutyPercent, 20, 100);  // ❌ 硬编码 20%
```

- **问题**：与 `FanCurve.MinDuty` 用户配置脱节。用户将 `MinDuty` 设为 10%，但 HAL 层强制截断到 20%。两套规则打架。
- **修复**：最少应将 `MinDuty` 传入控制器，或至少改为常量 `SafetyPolicy.SafeFallbackDuty` 对齐。

---

#### C3. ✅ 已修复 — `PluginLoader` 静默吞掉所有异常

**文件**：`src/FanTuner.Infrastructure/PluginLoading/PluginLoader.cs:41-44`

```csharp
catch
{
    // Skip invalid plugin assemblies.  // ❌ 无日志、无记录
}
```

- **问题**：加载恶意 DLL 时的反射异常、类型不匹配、`FileLoadException` 等全部静默丢弃。生产环境中无法排查插件加载失败原因。
- **修复**：至少加 `ILogger` 警告日志；建议将异常消息写入诊断报告。

---

### 🟠 Major（重要 — 应在下一版修复）

#### M1. `MainViewModel` 职责过重（God Object）

**文件**：`src/FanTuner.Presentation/ViewModels/MainViewModel.cs`（~600 行）

当前包含：
- 控制引擎状态更新
- 风扇/传感器 UI 绑定
- Profile CRUD + 导入导出
- 温度曲线编辑
- 性能指标显示
- 安全横幅逻辑
- 快捷 PWM 预设

**建议**：拆分为：
- `DashboardViewModel` — 控制状态 + 安全横幅
- `ProfileManagementViewModel` — CRUD + 导入导出
- `FanChannelListViewModel` — 通道列表 + 曲线编辑

---

#### M2. `FanCurve` 可变值对象 — 违反 DDD 原则

**文件**：`src/FanTuner.Domain/ValueObjects/FanCurve.cs`

```csharp
public sealed class FanCurve  // class + public setters → 可变
{
    public List<CurvePoint> CurvePoints { get; set; } = [];
    public float Hysteresis { get; set; } = 2f;
    public byte MinDuty { get; set; } = 20;     // ← public setter
    public byte MaxDuty { get; set; } = 100;
    ...
}
```

- **问题**：Value Object 应当不可变；当前通过 `ProfileJsonSerializer.CloneCurve()` 复制，但运行时仍可能被意外修改。
- **建议**：改为 `record` 类型 + `init` only setters，或将修改操作封装为 `FanCurve WithPoint(CurvePoint)` 工厂方法。

---

#### M3. 线程安全缺失

**文件**：`src/FanTuner.Application/ControlEngine.cs`、`FanActuator.cs`

| 位置 | 问题 |
|------|------|
| `ControlEngine._zones` | `List<ThermalZone>` 无锁保护，1s loop 和 UI 可能并发读 |
| `FanActuator._consecutiveFailures` | `Dictionary` 无锁，多风扇并发写入风险 |
| `ControlEngine.StateUpdated` | EventHandler 在多线程下无保护 |

- **修复**：`_consecutiveFailures` → `ConcurrentDictionary`；`StateUpdated` 在 `TickAsync` 中已有顺序保障（await 串联），但建议加 volatile 或 lock。

---

#### M4. 缺少 XML 文档注释

所有公开 API 无 `<summary>` 文档。对开源项目，这会降低贡献者上手速度和 IDE 智能提示质量。

---

### 🟡 Minor（建议 — 可随日常迭代修复）

#### m1. 空行格式不规范

`LhmFanControllerBase.cs` 中 `using` 块和 `namespace` 间有连续空行（每行 3 个空行），不符合标准 C# 格式规范。

---

#### m2. 硬编码 UI 颜色

**文件**：`TemperatureChartControl.xaml:42-43`

```xml
<Polyline ... Stroke="#89B4FA" StrokeThickness="1.5"/>
<Polygon ... Fill="#2089B4FA" StrokeThickness="0"/>
```

- **建议**：使用 WPF-UI 主题的 `DynamicResource` 或项目级 Brush 资源，以支持暗色模式自适应。

---

#### m3. 温度历史缓冲区 O(n) 移除

**文件**：`MainViewModel.cs:591-592`

```csharp
while (TemperatureHistory.Count >= MaxTemperatureHistory)
    TemperatureHistory.RemoveAt(0);  // O(n) 每次移除头部
```

- **建议**：使用 `CircularBuffer<T>` 或 `Queue<T>` + `Dequeue()` 实现 O(1)。

---

#### m4. `.editorconfig` 缺失

无统一代码风格配置文件。建议添加 `.editorconfig` 并执行 `dotnet format` 统一风格。

---

#### m5. NuGet 版本跨代引用

`Microsoft.Extensions.*` 引用 v10.0.9，但项目目标 `net8.0`。v10.x 对应 .NET 10，与 net8.0 存在兼容风险。建议降级到 v8.x 系列。

---

## 3. 架构总结

```
┌─────────────────────────────────────┐
│     FanTuner.Presentation (WPF)     │  ← 视图 + ViewModel
├─────────────────────────────────────┤
│     FanTuner.Application            │  ← ControlEngine / Profile / Policies
├──────────────────┬──────────────────┤
│  FanTuner.HAL    │  FanTuner.Domain │  ← HAL 与 Domain 平级，不互相依赖 ✓
│  (硬件抽象)       │  (实体/值对象)    │
├──────────────────┴──────────────────┤
│     FanTuner.Infrastructure         │  ← DI / 持久化 / 插件
└─────────────────────────────────────┘
```

- **依赖方向**：Presentation → Application → Domain ← HAL；Infrastructure 桥接所有层。**严格单向，无循环依赖** ✓
- **控制循环**：TelemetrySampler → ControlPolicyEngine → FanActuator → ControlStateBuilder，四阶段清晰 ✓
- **安全层级**：SafetyPolicy (95°C) → PumpSafetyPolicy → ControlSuspension (5次写入失败) → ExitFallback，多重兜底 ✓

---

## 4. 测试评估

| 层 | 测试文件 | 覆盖范围 | 评分 |
|-----|---------|---------|------|
| Domain | 3 个 | FanCurveCalculator, FanCurveValidator, TelemetryMetricQueries | ✅ 良好 |
| Application | 13 个 | ControlEngine 策略、Safety、Profile、History、Export | ✅ 良好 |
| HAL | 2 个 | CpuTemperatureSelector, LhmSensorMapper | ⚠️ 偏少 |
| Infrastructure | 0 个 | — | ❌ 缺失 |
| **集成测试** | **0 个** | 控制循环端到端 | ❌ 缺失 |

---

## 5. 评审结论

| 指标 | 评分 |
|------|------|
| 架构设计 | ⭐⭐⭐⭐⭐ |
| 代码质量 | ⭐⭐⭐⭐ |
| 安全性 | ⭐⭐⭐⭐ |
| 测试覆盖率 | ⭐⭐⭐ |
| 可维护性 | ⭐⭐⭐⭐ |
| 文档完整性 | ⭐⭐⭐ |

**总体评价**：**PASS（有条件）**

FanTuner 是一个架构扎实、安全机制完善的 Windows 风扇控制工具。DDD 分层执行到位，控制循环设计合理，多重安全兜底体现了对硬件控制类应用的负责任态度。

**放行条件**：修复 C1（DisposeAsync 死锁）和 C2（PWM 硬编码下限），其余 Major/Minor 可在后续迭代中逐步解决。

---

## 6. 优化路线图

| 优先级 | 任务 | 预估工作量 |
|--------|------|-----------|
| 🔴 P0 | 修复 C1/C2/C3 | 2h |
| 🟠 P1 | M1: 拆分 MainViewModel | 4h |
| 🟠 P1 | M2: FanCurve 不可变化 | 2h |
| 🟠 P1 | M3: 线程安全加固 | 2h |
| 🟡 P2 | NuGet 版本降级 + .editorconfig | 1h |
| 🟡 P2 | 补 HAL/Infrastructure 层测试 | 3h |
| 🟡 P2 | 集成测试 | 4h |
| 🟡 P2 | XML 文档注释 | 2h |
