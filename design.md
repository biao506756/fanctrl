# FanCtrl v0.4 — 参考竞品核心优势吸收设计

> Phase 1 (Brainstorming) + Phase 2 (Design Validation) 产出物
> 方法论：Superpowers 7 阶段。本文件需用户 sign-off 后进入 Phase 3 规划。

## 0. 背景与目标

用户要求：检测参考项目（风扇控制竞品），分析核心优势，照抄到 fanctrl。
参考项目选定：**NoteBook FanControl (nbfc)** 为主、**FanControl** 为辅（FanControl 无公开源码仓库，仅能从发布版/社区知识推断，故以 nbfc 硬证据为主）。

分析原则（Superpowers 证据优先）：
- 不凭记忆编造竞品实现，所有结论来自实际拉取的源码。
- 先盘点 fanctrl 现状，只抄 fanctrl **确实落后**的维度，不退化已有先进实现。

## 1. 参考项目核心优势（证据）

### 1.1 nbfc — 硬件兼容广度（核心可抄项）
- **证据**：`nbfc/Configs/` 下有 **210 个笔记本机型 XML 配置**，每个描述 EC 读写寄存器地址、风速值范围、温度阈值→风速映射、回差（Up/Down Threshold）。
- **模式**：数据驱动（Config-as-Data）。通用 EC 读写引擎 + 每机型一个 XML，**加新硬件 = 加一个配置文件，零代码改动**。
- **核心类**：
  - `StagWare.Configurations/FanControlConfigV2`（XML 反序列化目标）
  - `StagWare.FanControl/TemperatureThresholdManager`（双阈值回差状态机，见下）
  - 校验规则：`UpThresholdMayNotBeLowerThanDownThreshold`、`UpThresholdsMustBeLowerThanCriticalTemperature`

### 1.2 nbfc — 回差防抖（TemperatureThresholdManager）
- **证据**：`TemperatureThresholdManager.AutoSelectThreshold` 用 `DownThreshold`（降温回差）+ `UpThreshold`（升温触发）做双阈值状态机。
- **作用**：温度在阈值附近波动时不频繁跳档，避免风扇转速"抽搐"。
- **对照 fanctrl**：fanctrl `FanCurveCalculator` 已有 `ApplyTemperatureHysteresis`（温度迟滞死区）+ EMA 平滑 + 步进限幅（见 §2.2）。**fanctrl 此项已更先进，不抄 nbfc 的离散实现。**

### 1.3 FanControl（闭源，社区知识推断，非硬证据）
- 已知优势：曲线编辑器交互直观、插件生态（传感器源插件化）、混合曲线（多温度源加权平均）。
- **注意**：因无源码，本设计不将其作为"照抄"依据，仅作 fanctrl 已有能力的对照参考。fanctrl 已有 `FanCurveEditorControl` 与 `TemperatureSourceResolver`（多源解析），方向一致。

## 2. fanctrl 现状盘点（对照基准）

### 2.1 已强项（不退化）
- **曲线算法**：连续插值 + 温度迟滞 + EMA 平滑 + 步进限幅（`FanCurveCalculator.cs`）—— 领先 nbfc 离散阈值。
- **安全策略**：`PumpSafetyPolicy` / `SafetyPolicy` / `HardwareCapabilityEvaluator` —— 竞品普遍缺失。
- **架构**：DDD 分层（Domain/Application/HAL/Infrastructure/Presentation），清晰。
- **控制循环**：`ControlPolicyEngine` / `FanActuator` / `TelemetrySampler` 完整。

### 2.2 落后/缺口（可抄方向）
| 维度 | fanctrl 现状 | 竞品优势 | 缺口等级 |
|------|------------|---------|---------|
| 硬件兼容广度 | `MotherboardFanProfiles.cs` 硬编码主板→风扇映射；`IT87xx`/`NuvotonNCT` 控制器硬编码 | nbfc 数据驱动配置表（210 个） | **高** |
| 多温度源混合 | `TemperatureSourceResolver` 存在但仅单选 | FanControl 混合曲线（多源加权） | 中 |
| 插件生态 | `PluginLoader` + `IFanTunerPlugin` 已有，但无公开插件集 | FanControl 插件市场 | 中（非紧急） |
| 测试覆盖 | review.md 指出 HAL/Infrastructure 测试偏少 | nbfc 有 `Tests/` 目录 | **高**（工程化质量） |
| UI 信息密度 | 已有曲线编辑器/图表 | FanControl 实时叠加层更直观 | 低（已有 OverlayWindow） |

## 3. 吸收方案（只抄缺口，不退化强项）

### Chunk A — 数据驱动硬件兼容（抄 nbfc 模式）
**目标**：将 `MotherboardFanProfiles.cs` 的硬编码映射外置为 JSON 配置，新增主板只需加 JSON，不改代码。
**设计**：
- 新增 `src/FanTuner.HAL/Profiles/BoardProfiles/*.json`（schema: 主板型号、EC/SuperIO 芯片、风扇通道列表[名称, 读寄存器/写寄存器或 sensorId, 最小/最大占空比, 转速倍率]）。
- 新增 `BoardProfileLoader`：加载 JSON → `BoardProfile` 值对象；失败时回退到内置默认。
- `SuperIOAutoDetector` 匹配主板型号 → 选 Profile；匹配不上则走现有 LHM 自动探测。
- **不删除**现有 `IT87xxController`/`NuvotonNCTController`，它们仍是底层执行器；Profile 只描述"哪块板用哪个控制器 + 通道映射"。

### Chunk B — 多温度源混合曲线（对齐 FanControl 方向）
**目标**：允许一条风扇曲线绑定多个温度源并按权重混合（如 CPU 70% + GPU 30%）。
**设计**：
- `FanCurve` 新增可选 `SourceMix: List<(SourceId, Weight)>`。
- `FanCurveCalculator.Evaluate` 在混合模式下先对各源算 effectiveTemp 再加权求合成温度，再查曲线。
- UI：`FanCurveEditorControl` 增加"混合源"勾选 + 权重滑块。

### Chunk C — 补齐 HAL/Infrastructure 测试（工程化质量）
**目标**：将 review.md 指出的测试缺口补上，达到 Domain 层同等覆盖。
**设计**：
- `FanCurveCalculator` 单元测试：迟滞死区、EMA 收敛、步进限幅、零 RPM 启停边界（TDD 先行）。
- `BoardProfileLoader` 测试：JSON 解析、未知主板回退、非法配置拒绝。
- `NuvotonNCTController` / `IT87xxController` 用 mock sensor provider 做占空比写入校验测试。

### Chunk D — 不抄项（明确排除）
- nbfc 的离散阈值状态机：fanctrl 连续曲线 + 迟滞已更优，不退化。
- FanControl 闭源实现：无源码，不推测照抄。

## 4. 验收标准（用户 sign-off 用）

1. 新增一块主板支持 = 仅新增一个 JSON，无需改 C# 代码，且自动探测命中。
2. 混合曲线模式下，CPU+GPU 加权温度正确驱动占空比（有单元测试证明）。
3. `FanCurveCalculator` + `BoardProfileLoader` + 控制器 mock 测试全绿，覆盖率 ≥ 80%。
4. 现有功能（单源曲线、安全策略、系统信息面板）回归无破损。

## 5. 风险与权衡

- **风险 A**：JSON 配置格式错误导致风扇失控 → 缓解：`BoardProfileLoader` 严格 schema 校验 + 非法配置拒绝并回退默认 + `FanDutyLimits` 硬限幅保底。
- **风险 B**：混合曲线复杂度提升用户认知负担 → 缓解：混合为可选，默认仍单源；UI 明确权重含义。
- **权衡**：数据驱动增加一层抽象，但换来"加硬件零代码"，符合 nbfc 验证过的模式。

## 6. 待确认（Design Validation 需要用户回答）

- Q1：Chunk B（混合曲线）是否本期必须？还是先只做 Chunk A（硬件兼容）+ Chunk C（测试）？
- Q2：主板 JSON 配置，你希望我**先覆盖你自己的机器（MSI MAG B550M MORTAR）**做端到端验证，还是先建通用框架 + 几个示例？
- Q3：是否需要我同时把 nbfc 的 210 个配置思路借鉴（做一个"社区配置导入器"），还是仅建立自有 JSON 体系？
