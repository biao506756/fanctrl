# FanTuner

Windows desktop fan control application for ASRock motherboards (MVP), built on layered DDD architecture.

> 内部设计文档（`docs/`、`CLAUDE.md`）仅本地保留，不纳入公开仓库。  
> 文档导航总入口见 [`docs/README.md`](docs/README.md)。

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
.\scripts\build-installer.ps1
```

Output example:

```
..\releases\FanTuner_Setup_v0.4_2026-07-24_09-41-39.exe
..\releases\FanTuner_Setup_latest.exe
```

- First run installs **Inno Setup 6** via winget if it is not already present.
- Default install path: `C:\Program Files\FanTuner` (user can change during setup).
- Pre-install readme covers admin rights, PawnIO, and config location.
- Uninstall asks whether to delete `%AppData%\FanTuner` (profiles are kept by default).
- Optional startup task registers with `--minimized` (tray-only launch).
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

Each run creates `FanTuner_v{version}_{yyyy-MM-dd_HH-mm-ss}\` under `..\releases\`; `releases\latest` points to the newest folder.

## Icons

Source assets live in `assets/`. Regenerate the `.ico` from the PNG:

```powershell
.\scripts\generate-icon.ps1
```

## Project layout

```
assets/                     # App icon source (PNG + ICO)
src/
  FanTuner.Domain/          # Entities, value objects, curve calculator
  FanTuner.HAL/             # Hardware abstraction (LHM wrappers)
  FanTuner.Application/     # ControlEngine, ControlLoop, ProfileManager
  FanTuner.Infrastructure/  # Config, plugins, DI wiring
  FanTuner.Presentation/    # WPF UI + system tray
tests/
installer/                  # Inno Setup script + language files
scripts/                    # build-installer.ps1, package.ps1, generate-icon.ps1
```

> 插件加载路径为 `%AppData%\FanTuner\plugins\`，不是仓库内的固定目录。

## Documentation

- **文档地图（总入口）**：[`docs/README.md`](docs/README.md) — 按类别列出全部文档与状态。
- **当前实现快照**：[`docs/PROJECT_OVERVIEW.md`](docs/PROJECT_OVERVIEW.md)
- **规范四件套**：[架构契约](docs/ARCHITECTURE_CONTRACTS.md) · [安全底线](docs/SAFETY_INVARIANTS.md) · [硬件兼容](docs/HARDWARE_COMPATIBILITY.md) · [配置 Schema](docs/CONFIG_AND_PROFILE_SCHEMA.md)
- **v0.5 规划**：[`DEV_PLAN_V05.md`](DEV_PLAN_V05.md)
- 历史交付物（v0.2 / v0.4）已移至 [`docs/archive/`](docs/archive/)。

## MVP status

- [x] Solution scaffold and layered architecture
- [x] Nuvoton / ITE fan controller wrappers via LibreHardwareMonitor
- [x] Control engine loop (1s) with curve + manual modes + safety fallback
- [x] Four-stage control loop (TelemetrySampler / ControlPolicyEngine / FanActuator / ControlStateBuilder)
- [x] Performance metrics (CPU clock/load/power, GPU power, motherboard voltage)
- [x] Profile persistence (schema v3, per-channel policies + global mode/manual PWM/curves) in `%AppData%\FanTuner\config.json`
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
- [x] Plugin system wired into ControlEngine
- [ ] RTSS / MSI Afterburner shared-memory integration
