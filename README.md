# FanTuner

Windows desktop fan control application for ASRock motherboards (MVP), built on layered DDD architecture.

**完整技术文档（方案评估用）：** [docs/PROJECT_OVERVIEW.md](docs/PROJECT_OVERVIEW.md)

## Documentation map

### Start here for AI-assisted implementation

1. [CLAUDE.md](CLAUDE.md) — 仓库工作入口、实现边界、禁止事项、推荐推进顺序
2. [docs/PROJECT_OVERVIEW.md](docs/PROJECT_OVERVIEW.md) — 当前已实现行为与已验证硬件事实（as-built）
3. [docs/PRODUCT_DESIGN_SPEC.md](docs/PRODUCT_DESIGN_SPEC.md) — 目标产品方案（target-state）
4. [docs/ARCHITECTURE_CONTRACTS.md](docs/ARCHITECTURE_CONTRACTS.md) — 分层边界、控制循环、状态归属
5. [docs/SAFETY_INVARIANTS.md](docs/SAFETY_INVARIANTS.md) — 安全底线与 fallback 规则
6. [docs/HARDWARE_COMPATIBILITY.md](docs/HARDWARE_COMPATIBILITY.md) — 已验证 / fallback / 未知硬件边界
7. [docs/CONFIG_AND_PROFILE_SCHEMA.md](docs/CONFIG_AND_PROFILE_SCHEMA.md) — 配置、Profile、schema 与迁移约束
8. [docs/IMPLEMENTATION_ROADMAP.md](docs/IMPLEMENTATION_ROADMAP.md) — 推荐实现顺序与阶段拆分
9. [docs/VERIFICATION_PLAN.md](docs/VERIFICATION_PLAN.md) — build/test/人工硬件验证与发布门禁
10. [docs/AI_IMPLEMENTATION_PROMPTS.md](docs/AI_IMPLEMENTATION_PROMPTS.md) — 给其他 AI/代码生成工具的任务模板

### Reading rule

- 想知道**现在代码已经做到什么**：先看 [docs/PROJECT_OVERVIEW.md](docs/PROJECT_OVERVIEW.md)
- 想知道**产品最终希望做到什么**：看 [docs/PRODUCT_DESIGN_SPEC.md](docs/PRODUCT_DESIGN_SPEC.md)
- 想知道**实现时绝不能破坏什么**：看 [docs/SAFETY_INVARIANTS.md](docs/SAFETY_INVARIANTS.md) 和 [docs/ARCHITECTURE_CONTRACTS.md](docs/ARCHITECTURE_CONTRACTS.md)
- 想让其他 AI 生成代码：按 [docs/IMPLEMENTATION_ROADMAP.md](docs/IMPLEMENTATION_ROADMAP.md) + [docs/AI_IMPLEMENTATION_PROMPTS.md](docs/AI_IMPLEMENTATION_PROMPTS.md) 分阶段推进

## Stack

- .NET 8 WPF + CommunityToolkit.Mvvm
- DDD layered architecture (Presentation → Application → Domain ← Infrastructure/HAL)
- LibreHardwareMonitor for Super I/O sensor and fan control
- NLog for file logging

## Build

```bash
dotnet build FanTuner.slnx
dotnet test
```

## Run

```bash
dotnet run --project src/FanTuner.Presentation
```

Requires administrator privileges for hardware access on most systems.

## Package (installer)

Build a Windows **Setup.exe** installer (choose install folder, desktop shortcut, uninstaller). Output goes to the sibling `releases/` directory:

```powershell
cd C:\Users\Administrator\Desktop\code\fanctrl
.\scripts\build-installer.ps1
```

Output example:

```
C:\Users\Administrator\Desktop\code\releases\FanTuner_Setup_v0.2.0_2026-07-06_15-30-00.exe
C:\Users\Administrator\Desktop\code\releases\FanTuner_Setup_latest.exe
```

- First run installs **Inno Setup 6** via winget if it is not already present.
- Default install path: `C:\Program Files\FanTuner` (user can change during setup).
- Pre-install readme covers admin rights, PawnIO, and config location.
- Uninstall asks whether to delete `%AppData%\FanTuner` (profiles are kept by default).
- Optional startup task registers with `--minimized` (tray-only launch).
- Release checklist: [docs/RELEASE_SMOKE_CHECK.md](docs/RELEASE_SMOKE_CHECK.md)
- Optional tasks: desktop shortcut, run at logon (scheduled task, highest privileges).
- Smaller installer (requires .NET 8 runtime on the target machine):

```powershell
.\scripts\build-installer.ps1 -SelfContained:$false
```

### Portable folder (no installer)

For a timestamped folder build without setup wizard:

```powershell
.\scripts\package.ps1
```

Each run creates `FanTuner_v{version}_{yyyy-MM-dd_HH-mm-ss}\`; `releases\latest` points to the newest folder.

## Project layout

```
src/
  FanTuner.Domain/          # Entities, value objects, curve calculator
  FanTuner.HAL/             # Hardware abstraction (LHM wrappers)
  FanTuner.Application/     # ControlEngine, ControlLoop, ProfileManager
  FanTuner.Infrastructure/  # Config, plugins, DI wiring
  FanTuner.Presentation/    # WPF UI + system tray
tests/
docs/
```

> 说明：当前插件加载路径是 `%AppData%\FanTuner\plugins\`，不是仓库根目录下固定的 `plugins/` 文件夹。根目录 `plugins/` 如未来出现，应被视为可选开发/分发辅助目录，而不是当前运行时事实。

## MVP status

- [x] Solution scaffold and layered architecture
- [x] Nuvoton / ITE fan controller wrappers via LibreHardwareMonitor
- [x] Control engine loop (1s) with curve + manual modes + safety fallback
- [x] Four-stage control loop (TelemetrySampler / ControlPolicyEngine / FanActuator / ControlStateBuilder)
- [x] Performance metrics (CPU clock/load/power, GPU power, motherboard voltage)
- [x] Profile persistence (mode, manual duty, curves) in `%AppData%\\FanTuner\\config.json`
- [x] WPF dashboard + system tray + performance overlay
- [x] CCD dual-die average temperature for curve control
- [x] Super I/O tach via LHM reflection + motherboard fan profiles
- [x] Config persistence (UI settings) + startup via scheduled task
- [x] Inno Setup installer
- [x] Per-channel fan policies (CPU curve / pump fixed 70% min 60% / chassis MaxCpuGpu)
- [x] Visual curve editor + multi-profile management + JSON import/export
- [x] Telemetry history, CSV export, hardware diagnostics page
- [x] First-run welcome wizard (admin / PawnIO / hardware status)
- [x] PawnIO install detection + guided download link
- [x] Installer: Chinese UI, pre-install readme, config preservation on uninstall
- [x] Startup scheduled task with `--minimized` + failure feedback
- [ ] Plugin system wired into ControlEngine
- [ ] RTSS / MSI Afterburner shared-memory integration
