using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FanTuner.Application;
using FanTuner.Application.Diagnostics;
using FanTuner.Domain.Enums;
using FanTuner.HAL;
using FanTuner.Infrastructure.Export;
using FanTuner.Presentation.Models;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;

namespace FanTuner.Presentation.ViewModels;

public sealed partial class HardwareDiagnosticsViewModel : ObservableObject
{
    private readonly ControlEngine _controlEngine;
    private readonly IHardwareSession _hardwareSession;
    private readonly HardwareDiagnosticsBuilder _builder;
    private ControlEngineState? _lastState;

    public HardwareDiagnosticsViewModel(
        ControlEngine controlEngine,
        IHardwareSession hardwareSession,
        HardwareDiagnosticsBuilder builder)
    {
        _controlEngine = controlEngine;
        _hardwareSession = hardwareSession;
        _builder = builder;
        _controlEngine.StateUpdated += (_, state) => _lastState = state;
    }

    public ObservableCollection<ChannelDiagnosticViewModel> Channels { get; } = [];
    public ObservableCollection<string> AlertLines { get; } = [];
    public ObservableCollection<string> SensorLines { get; } = [];

    [ObservableProperty]
    private string _mappingTierText = "—";

    [ObservableProperty]
    private string _motherboardText = "—";

    [ObservableProperty]
    private string _superIoText = "—";

    [ObservableProperty]
    private string _adminText = "—";

    [ObservableProperty]
    private string _pwmControlText = "—";

    [ObservableProperty]
    private string _rpmReadText = "—";

    [ObservableProperty]
    private string _capabilitySummary = "—";

    [ObservableProperty]
    private string _generatedAtText = "—";

    [RelayCommand]
    private void Refresh() => RefreshFromState();

    public void RefreshFromState()
    {
        var state = _lastState;
        if (state is null)
        {
            CapabilitySummary = "控制引擎尚未产生状态，请稍候…";
            return;
        }

        var snapshot = _builder.Build(state, _hardwareSession, _controlEngine.Capability);
        GeneratedAtText = snapshot.GeneratedAt.ToString("yyyy-MM-dd HH:mm:ss");

        var capability = snapshot.Capability;
        if (capability is not null)
        {
            MappingTierText = capability.MappingTier switch
            {
                HardwareMappingTier.Verified => "已验证 (Verified)",
                HardwareMappingTier.Fallback => "Fallback 映射",
                _ => "未知 (Unknown)"
            };
            MotherboardText = capability.MotherboardName ?? "未知";
            SuperIoText = capability.SuperIoChipName ?? "未知";
            PwmControlText = capability.CanWriteFanPwm ? "可用" : "不可用";
            RpmReadText = capability.CanReadFanRpm
                ? capability.UsesReflectionForTach ? "可用（反射读取）" : "可用"
                : "不可用";
            CapabilitySummary = capability.Summary;
        }

        AdminText = snapshot.IsAdministrator ? "是" : "否（需要管理员权限）";

        Channels.Clear();
        foreach (var channel in snapshot.Channels)
        {
            Channels.Add(new ChannelDiagnosticViewModel
            {
                PwmIndex = channel.PwmIndex,
                TachIndex = channel.TachIndex,
                ControllerId = channel.ControllerId,
                SensorName = channel.SensorName,
                DisplayName = channel.DisplayName,
                RoleDisplay = FanRoleDisplay.Format(channel.Role),
                VerifiedDisplay = channel.IsVerified ? "Yes" : "No",
                SpeedDisplay = channel.SpeedRpm > 0 ? $"{channel.SpeedRpm:F0}" : "—",
                DutyDisplay = $"{channel.DutyPercent}%",
                TachQuality = channel.TachQuality
            });
        }

        AlertLines.Clear();
        if (snapshot.Alerts.Count == 0)
            AlertLines.Add("无活动告警");
        else
            foreach (var alert in snapshot.Alerts)
                AlertLines.Add($"[{alert.Severity}] {alert.Message}");

        SensorLines.Clear();
        foreach (var sensor in snapshot.RawTemperatureSensors.Take(30))
            SensorLines.Add($"{sensor.HardwareName} / {sensor.Name}: {sensor.Value:F1}°C");

        _lastSnapshot = snapshot;
    }

    private HardwareDiagnosticsSnapshot? _lastSnapshot;

    [RelayCommand]
    private void ExportReport()
    {
        if (_lastSnapshot is null)
        {
            RefreshFromState();
        }

        if (_lastSnapshot is null)
        {
            System.Windows.MessageBox.Show("暂无诊断数据可导出。", "导出诊断", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "导出诊断报告",
            Filter = "文本报告 (*.txt)|*.txt",
            FileName = $"fantuner-diagnostics-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
        };

        if (dialog.ShowDialog() != true)
            return;

        File.WriteAllText(dialog.FileName, DiagnosticsReportExporter.Export(_lastSnapshot));
    }
}

public sealed class ChannelDiagnosticViewModel
{
    public int PwmIndex { get; init; }
    public int TachIndex { get; init; }
    public required string ControllerId { get; init; }
    public required string SensorName { get; init; }
    public required string DisplayName { get; init; }
    public required string RoleDisplay { get; init; }
    public required string VerifiedDisplay { get; init; }
    public required string SpeedDisplay { get; init; }
    public required string DutyDisplay { get; init; }
    public required string TachQuality { get; init; }
}
