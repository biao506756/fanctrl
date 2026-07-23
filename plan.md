# FanCtrl v0.4 实施计划 (Phase 3: Implementation Planning)

> 基于 design.md (已 sign-off: 全做)。TDD 优先，Subagent 并行。
> 质量门禁：每个模块 lint+type+test 绿，照骨 Code Review IS_PASS，庄主抽检硬编码色/危险性。

## 任务拆分（每个 2-5 分钟粒度，含文件 + 验证）

### T1 — FanCurve 多源混合（Domain，TDD 先行）
- 文件：`src/FanTuner.Domain/ValueObjects/FanCurve.cs`（加 `SourceMix` 可选字段）
- 文件：`src/FanTuner.Domain/Services/FanCurveCalculator.cs`（Evaluate 支持混合温度合成）
- 测试：`src/FanTuner.Domain.Tests/FanCurveCalculatorTests.cs`（Red→Green：单源、双源加权、权重归一、无源回退）
- 验证：`dotnet test` 全绿

### T2 — 数据驱动主板 Profile 体系（HAL，TDD 先行）
- 新增：`src/FanTuner.HAL/Profiles/BoardProfile.cs`（值对象：BoardModel, Chip, Channels[]）
- 新增：`src/FanTuner.HAL/Profiles/BoardProfileLoader.cs`（JSON 加载 + schema 校验 + 未知回退）
- 新增：`src/FanTuner.HAL/Profiles/BoardProfiles/msi_b550m_mortar.json`（用户机器端到端）
- 新增：`src/FanTuner.HAL/Profiles/BoardProfiles/example_asus_b550.json`（示例）
- 测试：`src/FanTuner.HAL.Tests/BoardProfileLoaderTests.cs`（解析、未知回退、非法拒绝）
- 接线：`SuperIOAutoDetector` 匹配 BoardModel → 选 Profile；失败回退 LHM 自动探测
- 验证：`dotnet test` + 手动 validate JSON schema

### T3 — 控制器 mock 测试补齐（HAL 工程化）
- 测试：`src/FanTuner.HAL.Tests/NuvotonNCTControllerTests.cs`（mock sensor provider → 占空比写入校验）
- 测试：`src/FanTuner.HAL.Tests/IT87xxControllerTests.cs`（同上）
- 验证：覆盖率 ≥ 80% 控制器层

### T4 — UI 混合曲线编辑器增强（Presentation）
- 文件：`src/FanTuner.Presentation/Controls/FanCurveEditorControl.xaml(.cs)`
- 新增：混合源勾选 + 权重滑块（仅当曲线 SourceMix 非空时显示）
- 接线：`FanChannelViewModel` 暴露 SourceMix 编辑
- 验证：XAML 编译通过 + 手动 UI 自检

### T5 — 集成验证 + 发布（收口）
- 重新 `dotnet publish` 自包含 exe
- 庄主抽检：Grep 硬编码色 / dangerouslySetInnerHTML / 类名风格
- 照骨 Code Review IS_PASS
- 更新 INDEX.md / final_report.md

## 派发映射（庄主 §A 能力画像）
- T1（Domain 算法）→ 铁算(Tech Architect) 指导 + 暗影(Backend Dev) 写 + 试金(Test Dev) TDD
- T2（HAL 数据驱动）→ 铸脉(Backend Architect) 设计 + 暗影 写 + 试金 测试
- T3（HAL 测试）→ 试金 主导
- T4（UI）→ 画影(UI) + 龙骨(Frontend Arch) + 疾风(Frontend Dev)
- T5（收口）→ 飙(庄主) 调度 + 千炼(QA) + 出鞘(Release)

## 并行顺序
1. T1 / T2 / T3 可并行启动（Domain、HAL、测试互不依赖编译）
2. T4 等 T1 的 SourceMix 字段稳定后启动
3. T5 等 T1-T4 全 IS_PASS
