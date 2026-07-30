# Review Safety Fixes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fix the four P1 review findings while preserving the verified X570 mapping and existing control-loop safety behavior.

**Architecture:** Add a trust gate between loaded board-profile data and controller construction, then correct three existing data-flow boundaries: plugin attachment to capability evaluation, raw tach conversion to telemetry, and custom-source resolution to safety planning. Each boundary gets a focused regression test before its production change.

**Tech Stack:** .NET 8, C#, xUnit, LibreHardwareMonitor abstractions, Microsoft.Extensions.Logging.

## Global Constraints

- Preserve `TelemetrySampler -> ControlPolicyEngine -> FanActuator -> ControlStateBuilder`.
- All PWM writes remain behind `FanActuator`.
- Preserve the ASRock X570 Steel Legend legacy mapping.
- Existing JSON profiles default to unverified and cannot drive hardware.
- GPU fans remain read-only.
- Do not add UI authorization flows or unrelated refactors.
- Run each test in RED before editing its production code.
- Runtime verification uses `DOTNET_ROLL_FORWARD=Major` because this machine has the .NET 10 runtime but builds `net8.0`.

---

### Task 1: Gate Board Profiles by Verification and Chip

**Files:**
- Modify: `src/FanTuner.HAL/Profiles/BoardProfile.cs`
- Modify: `src/FanTuner.HAL/SuperIOAutoDetector.cs`
- Modify: `tests/FanTuner.HAL.Tests/BoardProfileControllerMappingTests.cs`
- Modify: `src/FanTuner.HAL/Profiles/BoardProfiles/example_asus_b550.json`
- Modify: `src/FanTuner.HAL/Profiles/BoardProfiles/msi_b550m_mortar.json`

**Interfaces:**
- Consumes: `IFanTachService.ResolvedBoardProfile`, detected `IHardware.Name`.
- Produces: `BoardProfile.Verified` with safe default `false`, and `BoardProfile.IsTrustedFor(string detectedChip)`.

- [ ] **Step 1: Add failing trust-gate tests**

Add these tests to `BoardProfileControllerMappingTests`:

```csharp
[Fact]
public void Unverified_profile_is_not_trusted_for_control()
{
    var profile = new BoardProfile(
        "Example", "Nuvoton NCT6797D", [], Verified: false);

    Assert.False(profile.IsTrustedFor("Nuvoton NCT6797D"));
}

[Fact]
public void Verified_profile_requires_matching_chip()
{
    var profile = new BoardProfile(
        "Example", "Nuvoton NCT6797D", [], Verified: true);

    Assert.True(profile.IsTrustedFor("Nuvoton NCT6797D"));
    Assert.False(profile.IsTrustedFor("ITE IT8688E"));
}
```

- [ ] **Step 2: Run the focused tests and verify RED**

Run:

```powershell
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet test tests/FanTuner.HAL.Tests/FanTuner.HAL.Tests.csproj --filter "Unverified_profile_is_not_trusted_for_control|Verified_profile_requires_matching_chip"
```

Expected: compilation fails because `Verified` and `IsTrustedFor` do not exist.

- [ ] **Step 3: Implement the minimal trust model**

Change `BoardProfile` to:

```csharp
public sealed record BoardProfile(
    string BoardModel,
    string Chip,
    IReadOnlyList<FanChannelMap> Channels,
    bool Verified = false)
{
    public bool IsTrustedFor(string detectedChip)
    {
        if (!Verified || string.IsNullOrWhiteSpace(Chip) || string.IsNullOrWhiteSpace(detectedChip))
            return false;

        var declared = NormalizeChip(Chip);
        var detected = NormalizeChip(detectedChip);
        return declared.Contains(detected, StringComparison.OrdinalIgnoreCase)
            || detected.Contains(declared, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeChip(string value)
        => new(value.Where(char.IsLetterOrDigit).ToArray());
}
```

In `SuperIOAutoDetector.TryCreateController`, select:

```csharp
var boardProfile = tachService.ResolvedBoardProfile;
var trustedProfile = boardProfile?.IsTrustedFor(hardware.Name) == true
    ? boardProfile
    : null;
```

Pass `trustedProfile` to the Nuvoton/ITE controller constructors. Add `"verified": false` to both committed JSON files.

- [ ] **Step 4: Run focused and mapping tests**

Run:

```powershell
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet test tests/FanTuner.HAL.Tests/FanTuner.HAL.Tests.csproj --filter "BoardProfileControllerMappingTests"
```

Expected: all tests pass; tests that directly construct a controller with a profile remain explicit unit seams, while production auto-detection is gated.

- [ ] **Step 5: Commit Task 1**

```powershell
git add src/FanTuner.HAL/Profiles/BoardProfile.cs src/FanTuner.HAL/SuperIOAutoDetector.cs src/FanTuner.HAL/Profiles/BoardProfiles/example_asus_b550.json src/FanTuner.HAL/Profiles/BoardProfiles/msi_b550m_mortar.json tests/FanTuner.HAL.Tests/BoardProfileControllerMappingTests.cs
git commit -m "fix: gate board profiles before hardware control"
```

### Task 2: Recompute Control Availability after Plugin Attachment

**Files:**
- Modify: `src/FanTuner.HAL/HardwareSession.cs`
- Modify: `tests/FanTuner.HAL.Tests/HardwareSessionPluginAttachTests.cs`

**Interfaces:**
- Consumes: `IPluginLoader.LoadPluginsAsync`, `IFanTunerPlugin.GetFanControllers`.
- Produces: `HardwareSession.IsControlAvailable == true` whenever the final controller list is non-empty.

- [ ] **Step 1: Add a failing plugin-only session test**

Add a loader stub and test:

```csharp
[Fact]
public async Task Plugin_only_controller_enables_control_after_initialization()
{
    var controller = new TrackingDisposeController();
    var loader = new StubPluginLoader(
        [new StubPlugin([], [controller])]);
    await using var session = new HardwareSession(
        loader,
        openComputer: _ => { });

    await session.InitializeAsync();

    Assert.Contains(controller, session.FanControllers);
    Assert.True(session.IsControlAvailable);
}

private sealed class StubPluginLoader(
    IReadOnlyList<IFanTunerPlugin> plugins) : IPluginLoader
{
    public Task<IReadOnlyList<IFanTunerPlugin>> LoadPluginsAsync(
        CancellationToken cancellationToken = default)
        => Task.FromResult(plugins);
}
```

- [ ] **Step 2: Run the test and verify RED**

Run:

```powershell
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet test tests/FanTuner.HAL.Tests/FanTuner.HAL.Tests.csproj --filter "Plugin_only_controller_enables_control_after_initialization"
```

Expected: assertion fails because `IsControlAvailable` is calculated before plugins attach.

- [ ] **Step 3: Move the final capability calculation**

Remove `_controlAvailable = _fanControllers.Count > 0;` from the LHM `try` block. After the plugin-load `try/catch` in `finally`, assign:

```csharp
_controlAvailable = _fanControllers.Count > 0;
```

This assignment must run whether LHM initialization succeeds or degrades.

- [ ] **Step 4: Run plugin and degraded-session tests**

Run:

```powershell
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet test tests/FanTuner.HAL.Tests/FanTuner.HAL.Tests.csproj --filter "HardwareSessionPluginAttachTests|HardwareSessionDegradedTests"
```

Expected: all selected tests pass.

- [ ] **Step 5: Commit Task 2**

```powershell
git add src/FanTuner.HAL/HardwareSession.cs tests/FanTuner.HAL.Tests/HardwareSessionPluginAttachTests.cs
git commit -m "fix: include plugin controllers in control availability"
```

### Task 3: Apply RPM Multipliers on the Tach Reading Path

**Files:**
- Modify: `src/FanTuner.HAL/Controllers/LhmFanControllerBase.cs`
- Modify: `tests/FanTuner.HAL.Tests/NuvotonNCTControllerTests.cs`

**Interfaces:**
- Consumes: `FanChannelProfile.RpmMultiplier`, raw RPM from `IFanTachService`.
- Produces: consistent scaled RPM from `GetSpeedAsync` and `GetTachReadingAsync`.

- [ ] **Step 1: Add a failing tach multiplier test**

Add a test using `FanControllerHarness` and a `BoardProfile` whose channel has `RpmMultiplier: 2`:

```csharp
[Fact]
public async Task GetTachReadingAsync_applies_board_profile_rpm_multiplier_before_classification()
{
    var profile = new BoardProfile(
        "Test", "Nuvoton NCT6797D",
        [new FanChannelMap("CPU_FAN", null, 20, 100, 2d, 0, 0, FanRole.Cpu)],
        Verified: true);
    var (controller, _, _, _) = FanControllerHarness.Build(
        (hw, chip, ts) => new NuvotonNCTController(hw, chip, ts, profile),
        channels: 1,
        rpmByTach: _ => 120f);

    var reading = await controller.GetTachReadingAsync(0);

    Assert.Equal(240f, reading.Rpm);
    Assert.Equal(FanTachQuality.Valid, reading.Quality);
}
```

- [ ] **Step 2: Run the test and verify RED**

Run:

```powershell
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet test tests/FanTuner.HAL.Tests/FanTuner.HAL.Tests.csproj --filter "GetTachReadingAsync_applies_board_profile_rpm_multiplier_before_classification"
```

Expected: RPM assertion reports `120` instead of `240`.

- [ ] **Step 3: Apply the multiplier before classification**

In `GetTachReadingAsync`, after reading raw RPM:

```csharp
if (rpm is { } value && channel?.RpmMultiplier is { } multiplier)
    rpm = value * (float)multiplier;

var duty = _bindings[fanIndex].Control.SoftwareValue;
var dutyByte = (byte)Math.Clamp((int)Math.Round(duty), 0, 100);
var quality = FanSpeedValidator.Classify(rpm, dutyByte);
```

- [ ] **Step 4: Run all controller tests**

Run:

```powershell
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet test tests/FanTuner.HAL.Tests/FanTuner.HAL.Tests.csproj --filter "NuvotonNCTControllerTests|IT87xxControllerTests"
```

Expected: all selected tests pass.

- [ ] **Step 5: Commit Task 3**

```powershell
git add src/FanTuner.HAL/Controllers/LhmFanControllerBase.cs tests/FanTuner.HAL.Tests/NuvotonNCTControllerTests.cs
git commit -m "fix: scale rpm on the main tach path"
```

### Task 4: Treat Missing Custom Sensors as Invalid

**Files:**
- Modify: `src/FanTuner.Application/Policies/TemperatureSourceResolver.cs`
- Modify: `tests/FanTuner.Application.Tests/TemperatureSourceResolverTests.cs`
- Modify: `tests/FanTuner.Application.Tests/ControlPolicyEnginePerChannelTests.cs`

**Interfaces:**
- Consumes: `TemperatureSourceMode.CustomSensor`, `FanChannelPolicy.CustomSensorId`.
- Produces: invalid `TemperatureResolution` and `SafetySensorLost` target duty when the source is missing.

- [ ] **Step 1: Change the existing resolver expectation to RED**

Replace `Resolve_CustomSensor_falls_back_when_missing` with:

```csharp
[Fact]
public void Resolve_CustomSensor_is_invalid_when_missing()
{
    var snapshot = CreateMultiSensorSnapshot();

    var result = _resolver.Resolve(
        TemperatureSourceMode.CustomSensor, snapshot, "missing");

    Assert.False(result.IsValid);
    Assert.Equal(0f, result.Value);
    Assert.Equal("自定义传感器不可用", result.SourceLabel);
}
```

Add the same expectation for an empty ID.

- [ ] **Step 2: Run resolver tests and verify RED**

Run:

```powershell
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet test tests/FanTuner.Application.Tests/FanTuner.Application.Tests.csproj --filter "Resolve_CustomSensor_is_invalid"
```

Expected: `IsValid` is `true` because the resolver currently returns CPU temperature.

- [ ] **Step 3: Implement invalid custom-source results**

Use one explicit invalid value:

```csharp
private static readonly TemperatureResolution MissingCustomSensor =
    new(0f, false, "自定义传感器不可用");
```

Return it when the ID is blank or the matching sensor is absent/invalid. Preserve the current successful match behavior.

- [ ] **Step 4: Add and verify the control-policy regression**

Add a per-channel test with a valid CPU snapshot, a curve policy using `CustomSensor`, and a nonexistent `CustomSensorId`. Assert:

```csharp
Assert.Equal(SafetyPolicy.SafeFallbackDuty, target.TargetDuty);
Assert.Equal(ControlDutyReason.SafetySensorLost, target.Reason);
Assert.True(target.ShouldWrite);
```

Run:

```powershell
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet test tests/FanTuner.Application.Tests/FanTuner.Application.Tests.csproj --filter "CustomSensor"
```

Expected after implementation: all selected tests pass.

- [ ] **Step 5: Commit Task 4**

```powershell
git add src/FanTuner.Application/Policies/TemperatureSourceResolver.cs tests/FanTuner.Application.Tests/TemperatureSourceResolverTests.cs tests/FanTuner.Application.Tests/ControlPolicyEnginePerChannelTests.cs
git commit -m "fix: fail safe when custom temperature source is missing"
```

### Task 5: Documentation and Full Verification

**Files:**
- Modify: `docs/HARDWARE_COMPATIBILITY.md`
- Modify: `docs/SAFETY_INVARIANTS.md`

**Interfaces:**
- Consumes: completed behavior from Tasks 1–4.
- Produces: accurate compatibility and fallback documentation.

- [ ] **Step 1: Update compatibility wording**

Document that:

- JSON board profiles carry an explicit verification flag;
- unverified or chip-mismatched profiles are diagnostic-only and do not alter control mapping;
- no new board was promoted to verified in this change;
- X570 Steel Legend continues through the verified legacy mapping.

- [ ] **Step 2: Update custom-sensor safety behavior**

Document that an absent or invalid `CustomSensorId` produces `SafetySensorLost` and the existing safe fallback duty instead of silently using CPU temperature.

- [ ] **Step 3: Run formatting and repository checks**

Run:

```powershell
git diff --check
git status --short
```

Expected: no whitespace errors; only intended files are modified.

- [ ] **Step 4: Run full restore, build, and test verification**

Run:

```powershell
dotnet restore FanTuner.slnx -p:RestoreFallbackFolders=
dotnet build FanTuner.slnx --no-restore
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet test FanTuner.slnx --no-restore --no-build
```

Expected:

- restore succeeds;
- build exits with 0 errors;
- Domain, HAL, and Application test assemblies report 0 failures.

- [ ] **Step 5: Commit documentation**

Because `docs/` is intentionally ignored, stage only the two explicit tracked documentation files:

```powershell
git add -f docs/HARDWARE_COMPATIBILITY.md docs/SAFETY_INVARIANTS.md
git commit -m "docs: record board profile and custom sensor safety"
```

- [ ] **Step 6: Record manual hardware validation requirement**

In the final handoff, explicitly state that automated verification does not replace:

- checking X570 channel identity and PWM/Tach mapping on the verified machine;
- confirming unverified JSON profiles do not change detected channels;
- confirming exit fallback still writes the safe duty after active control.
