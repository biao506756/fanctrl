# 交付物索引 (fanctrl v0.4)

> 庄主维护的单一事实源。指标以各角色实测为准，禁止自创数字。

| 文件 | Owner | 状态 | 关键指标 |
|------|-------|------|---------|
| src/FanTuner.Domain/ValueObjects/TemperatureSourceWeight.cs | 暗影(T1) | ✅ | 多源权重值对象 |
| src/FanTuner.Domain/ValueObjects/FanCurve.cs | 暗影(T1) | ✅ | +SourceMix 字段 |
| src/FanTuner.Domain/Services/FanCurveCalculator.cs | 暗影(T1) | ✅ | +多源 Evaluate/ResolveMixedTemperature |
| tests/FanTuner.Domain.Tests/FanCurveMultiSourceTests.cs | 暗影(T1) | ✅ | 5 用例 |
| src/FanTuner.HAL/Profiles/BoardProfile.cs | 铸脉(T2) | ✅ | 数据驱动主板映射值对象 |
| src/FanTuner.HAL/Profiles/BoardProfileLoader.cs | 铸脉(T2)+飙(C1修复) | ✅ | JSON加载+模糊匹配+schema校验+fail-safe(null跳过+兜底catch) |
| src/FanTuner.HAL/Profiles/BoardProfiles/msi_b550m_mortar.json | 铸脉(T2) | ✅ | 用户机器 MS-7C94 配置 |
| src/FanTuner.HAL/Profiles/BoardProfiles/example_asus_b550.json | 铸脉(T2) | ✅ | 示例板 |
| src/FanTuner.HAL/SuperIOAutoDetector.cs | 铸脉(T2) | ✅ | +TryResolveBoardProfile(未消费,M2标注) |
| src/FanTuner.HAL/Tach/FanTachService.cs | 铸脉(T2) | ✅ | +BoardProfile属性(M2标注未生效) |
| tests/FanTuner.HAL.Tests/BoardProfileLoaderTests.cs | 铸脉(T2)+飙 | ✅ | 9 用例(含C1回归) |
| tests/FanTuner.HAL.Tests/NuvotonNCTControllerTests.cs | 试金(T3) | ✅ | 控制器 mock 测试 |
| tests/FanTuner.HAL.Tests/IT87xxControllerTests.cs | 试金(T3) | ✅ | 控制器 mock 测试 |
| tests/FanTuner.HAL.Tests/Fakes/FakeFanHardware.cs | 试金(T3) | ✅ | 共享测试替身 |
| src/FanTuner.Presentation/Models/SourceMixItem.cs | 疾风(T4) | ✅ | UI 可编辑混合项 |
| src/FanTuner.Presentation/ViewModels/FanChannelViewModel.cs | 疾风(T4) | ✅ | +SourceMixItems/混合源编辑 |
| src/FanTuner.Presentation/Controls/FanCurveEditorControl.xaml(.cs) | 疾风(T4) | ✅ | +混合温度源卡片 |
| src/FanTuner.Presentation/MainWindow.xaml(.cs) | 疾风(T4) | ✅ | +混合温度源勾选框 |
| src/FanTuner.Application/ControlLoop/ControlPolicyEngine.cs | 暗影(M1接线) | ✅ | +多源分支 BuildSourceTemps + 5参Evaluate |
| src/FanTuner.Application/SourceMix/FanCurveSourceMixMapper.cs | 疾风(T4重构) | ✅ | 框架无关纯逻辑 helper(AddSource/ToWeights/FromCurve)，VM 委托 |
| tests/FanTuner.Application.Tests/ControlPolicyEnginePerChannelTests.cs | 暗影(M1) | ✅ | +2 多源用例 |
| CODE_REVIEW.md | 照骨 | ✅ | **IS_PASS** (C1闭环, M1/M2已知状态) |
| publish/win-x64/FanTuner.Presentation.exe | 飙(收口) | ✅ | 自包含单文件 168MB, v0.4 发布版 |

## 测试指标（庄主独立 `dotnet test` 核验，2026-07-24）
- Domain.Tests: **26 / 0**
- Application.Tests: **47 / 0**（含 M1 接线 2 用例）
- HAL.Tests: **64 / 0**（含 C1 回归 1 用例）
- 全方案：**137 / 0** 全绿

## 质量门禁
- 照骨 Code Review: **IS_PASS** ✅
- 庄主 Grep 抽检: dangerouslySetInnerHTML/eval = **0 命中** ✅；T4 新增片段硬编码色 = **0** ✅
- 历史遗留硬编码色（v0.3及更早，如 #FF6B35 优化按钮 / #40000000 overlay）: 非 v0.4 引入，登记 PLAYBOOK 待清理，不阻塞本次交付

## 已知状态（不阻断交付）
- **M1 已自发接线**: 控制循环消费 SourceMix，前后端键约定一致(枚举名+ignoreCase)，混合源端到端可用
- **M2 未消费**: BoardProfile JSON 已加载但控制器仍用 legacy MotherboardFanProfiles（已加 TODO 标注，排期 T6）
- **M3 性能**: 权重拖动整曲线重建，性能抖动非正确性，待优化
