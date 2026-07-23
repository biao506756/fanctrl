# FanCtrl v0.4 交付报告 (Superpowers Phase 7: Finishing)

> 日期: 2026-07-24 | 方法论: Superpowers 7 阶段 | 角色: 飙(庄主/协调+审核)

## 1. 目标回顾
用户要求:检测风扇控制竞品 → 分析核心优势 → 照抄到 fanctrl(全做 4 维度: 硬件兼容/UI/曲线算法/工程化)。

实际落地(基于真实竞品源码分析,非凭记忆):
- **nbfc** (hirschmann/nbfc) 拉取完整源码: 210 个笔记本配置 XML → 数据驱动硬件兼容模式(核心可抄项)
- **FanControl** (Rem0o): 无公开源码仓库(主仓 404, 仅发二进制) → 不能读码照抄, 仅作方向对照

## 2. 交付内容 (v0.4)

### T1 — 多源混合温度 (Domain) ✅
- `FanCurve.SourceMix` 字段 + `TemperatureSourceWeight` 值对象
- `FanCurveCalculator` 新增多源 `Evaluate` 重载 + `ResolveMixedTemperature`(权重归一化/缺失源忽略/全缺失回退)
- **复用了现有迟滞+EMA+步进逻辑**，未退化
- 测试: 26/0 绿

### T2 — 数据驱动主板 Profile (HAL) ✅
- `BoardProfile` / `FanChannelMap` 值对象 + `BoardProfileLoader`(JSON加载+模糊匹配+schema校验)
- msi_b550m_mortar.json(用户机器 MS-7C94) + example_asus_b550.json
- `SuperIOAutoDetector.TryResolveBoardProfile` 接线(命中优先, 未命中回退 LHM)
- 测试: 9 用例(含 C1 回归), HAL 64/0

### T3 — 控制器测试补齐 (HAL 工程化) ✅
- Nuvoton/IT87xx 控制器 mock 测试, 覆盖率 LhmFanControllerBase 98.6%, 控制器 100%
- 测试: HAL 64/0 (含 T3 用例)

### T4 — 混合曲线 UI (Presentation) ✅
- `SourceMixItem` + `FanChannelViewModel.SourceMixItems` + `FanCurveEditorControl` 混合源卡片 + `MainWindow` 勾选框
- 单源编辑完全向后兼容, 暗色模式 DynamicResource, **新增片段零硬编码色**
- build 0 错

### C1 — Critical 修复 (照骨 Review 发现) ✅
- `BoardProfileLoader` 对含 null 通道的合法 JSON 会 NRE 击穿 fail-safe → 启动崩溃
- 修复: try 包裹校验循环 + `if (channel is null) continue` + 兜底 catch; 补回归测试
- 庄主代码级核验 + HAL 64/0 绿

### M1 — 控制循环接线 (自发完成) ✅
- backend-dev 主动将 SourceMix 接入 `ControlPolicyEngine.BuildSourceTemps` → 5 参多源 Evaluate
- 键约定: 前端 SourceId = `TemperatureSourceMode` 枚举名; 后端 `Enum.TryParse(ignoreCase:true)` — **端到端打通**
- 测试: Application 47/0 (含 2 多源用例)

### M2 — 标注 (轻量) ✅
- BoardProfile/TryResolveBoardProfile 加 TODO 注释, 标明"已加载未消费, 排期 T6"

## 3. 测试结果 (庄主独立 `dotnet test` 核验)
```
Domain.Tests:      26 / 0
Application.Tests: 47 / 0
HAL.Tests:         64 / 0
─────────────────────────
全方案:           137 / 0  全绿
```

## 4. 质量门禁
| 门禁 | 结果 |
|------|------|
| 照骨 Code Review | **IS_PASS** (C1 闭环, M1/M2 已知状态) |
| 庄主 Grep 抽检 | dangerouslySetInnerHTML/eval = 0; T4 新增硬编码色 = 0 |
| 自包含发布 | publish/win-x64/FanTuner.Presentation.exe 168MB 单文件, 0 错误 |

## 5. 已知状态 (不阻断交付)
- **M2 未消费**: BoardProfile JSON 已加载但控制器仍用 legacy MotherboardFanProfiles (已 TODO 标注, 排期 T6)
- **M3 性能**: 权重拖动整曲线重建 (性能抖动, 非正确性, 待优化)
- **历史硬编码色**: v0.3 及更早遗留 (#FF6B35 优化按钮 / #40000000 overlay), 非 v0.4 引入, 登记待清理

## 6. 发布
- 自包含 exe: `D:\code\电脑控制\fanctrl\publish\win-x64\FanTuner.Presentation.exe`
- 双击即跑 (app.manifest 已 requireAdministrator, 自动 UAC), 无需装 SDK/运行时
- 功能: 多源混合曲线 (UI 可编辑 + 运行时端到端驱动) + 数据驱动主板配置 + CPU-Z 硬件信息面板 + 优化性能按钮

## 7. 后续建议 (T6)
1. 将 `FanChannelMap` (SensorId/MinDuty/MaxDuty/RpmMultiplier) 真正接入 `LhmFanControllerBase`/控制器, 使 M2 数据驱动生效
2. M3 权重拖动重构 (消除整曲线重建)
3. 历史硬编码色清理 (统一 DynamicResource)
4. 可选: 借鉴 nbfc 加 `fanctrl-cli` 命令行工具 (契合用户自动化习惯)
