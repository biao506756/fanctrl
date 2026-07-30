# Review Safety Fixes Design

## Goal

Correct the four P1 findings from the `90ac4c3..b3154a1` review without changing unrelated UI or control-loop behavior:

1. Unverified board-profile JSON must not drive hardware control.
2. Plugin-provided fan controllers must enable the control engine.
3. Board-profile RPM multipliers must affect the main tach sampling path.
4. A missing custom temperature sensor must trigger the existing sensor-loss fallback.

## Constraints

- Preserve the four-stage control loop and keep all PWM writes behind `FanActuator`.
- Preserve the verified ASRock X570 Steel Legend legacy mapping.
- Treat every existing JSON board profile as unverified until its verification status is explicitly recorded and its declared Super I/O chip matches the detected controller.
- Keep GPU fans read-only.
- Do not add a user-authorization workflow or redesign the UI in this change.
- Every production change must be preceded by a failing regression test.
- Update hardware compatibility documentation when board-profile trust behavior changes.

## Design

### Board-profile trust gate

`BoardProfile` will carry an explicit verification status whose safe default is unverified. JSON profiles may still be loaded and resolved by motherboard model for diagnostics, but `SuperIOAutoDetector` will only pass a profile into an LHM fan controller when both conditions hold:

- the profile is explicitly verified;
- the profile's declared `Chip` matches the detected Super I/O hardware name using a case-insensitive normalized comparison.

If either condition fails, the controller receives no data-driven profile and continues through the existing `MotherboardFanProfiles` legacy path. This preserves the verified X570 behavior and prevents the current ASUS example and MSI profile from becoming authoritative merely because their model names match.

Tests will cover unverified rejection, verified-and-matching acceptance, and chip-mismatch rejection.

### Plugin control availability

`HardwareSession.InitializeAsync` currently computes `_controlAvailable` before `AttachPluginsAsync`. The calculation will move to the end of initialization, after plugin attachment, so any attached controller contributes to availability. A plugin-only session must report `IsControlAvailable == true`.

The existing degraded behavior remains unchanged when neither LHM nor plugins provide controllers.

### RPM multiplier consistency

`LhmFanControllerBase.GetTachReadingAsync` will apply the resolved channel's `RpmMultiplier` immediately after reading raw RPM and before calling `FanSpeedValidator.Classify`. The returned RPM and its quality classification will therefore describe the same scaled value.

`GetSpeedAsync` keeps the same multiplier behavior. Tests will verify both APIs return the same scaled RPM.

### Missing custom temperature source

`TemperatureSourceResolver.ResolveCustom` will return an invalid `TemperatureResolution` when the configured ID is empty, absent, invalid, or outside the accepted temperature range. It will not silently substitute CPU temperature.

`ControlPolicyEngine` already maps an invalid channel temperature to `SafetySensorLost` and the configured safe fallback duty. Regression tests will cover both resolver output and the resulting control target.

Other predefined temperature modes retain their existing CPU fallback behavior; broadening this change to all source modes is outside the reviewed finding.

## Error handling

- Invalid or malformed board-profile files continue to be logged and skipped.
- Unverified or chip-incompatible profiles fall back to legacy mapping without throwing.
- Plugin load failures retain the existing warning-and-continue behavior.
- Missing custom sensors use the established safe-duty path rather than raising an exception.

## Verification

The implementation must run:

```powershell
dotnet restore FanTuner.slnx -p:RestoreFallbackFolders=
dotnet build FanTuner.slnx --no-restore
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet test FanTuner.slnx --no-restore --no-build
```

Expected automated result:

- build exits successfully;
- all existing and new tests pass;
- no tracked build artifacts remain.

Because these changes affect hardware mapping and control gating, release validation must additionally confirm on real hardware that:

- the X570 Steel Legend still uses its verified legacy mapping;
- an unverified JSON profile does not change channel names, PWM indices, tach indices, or duty limits;
- exit fallback remains active after normal control has started.

## Scope exclusions

- No new motherboard is declared verified.
- No interactive UI for trusting a profile is added.
- No profile schema migration beyond the new safe-default verification field is introduced.
- No changes are made to curve calculation, overlay layout, system information collection, or installer behavior.
