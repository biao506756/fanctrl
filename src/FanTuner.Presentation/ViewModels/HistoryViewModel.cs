using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FanTuner.Application.History;
using FanTuner.Infrastructure.Export;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;

namespace FanTuner.Presentation.ViewModels;

public sealed partial class HistoryViewModel : ObservableObject
{
    private readonly TelemetryHistoryBuffer _historyBuffer;
    private TimeSpan _selectedWindow = TimeSpan.FromMinutes(30);

    public HistoryViewModel(TelemetryHistoryBuffer historyBuffer)
    {
        _historyBuffer = historyBuffer;
        _historyBuffer.Changed += (_, _) => Refresh();
    }

    public ObservableCollection<float> CpuTemperatureSeries { get; } = [];
    public ObservableCollection<float> FanRpmSeries { get; } = [];
    public ObservableCollection<float> FanDutySeries { get; } = [];
    public ObservableCollection<float> CpuPowerSeries { get; } = [];
    public ObservableCollection<float> GpuPowerSeries { get; } = [];

    public IReadOnlyList<HistoryWindowOption> WindowOptions { get; } =
    [
        new HistoryWindowOption(TimeSpan.FromMinutes(5), "近 5 分钟"),
        new HistoryWindowOption(TimeSpan.FromMinutes(10), "近 10 分钟"),
        new HistoryWindowOption(TimeSpan.FromMinutes(30), "近 30 分钟")
    ];

    [ObservableProperty]
    private HistoryWindowOption? _selectedWindowOption;

    [ObservableProperty]
    private string _summaryText = "等待采样…";

    [ObservableProperty]
    private int _sampleCount;

    public void Initialize()
    {
        SelectedWindowOption = WindowOptions.Last();
        Refresh();
    }

    partial void OnSelectedWindowOptionChanged(HistoryWindowOption? value)
    {
        if (value is null)
            return;

        _selectedWindow = value.Duration;
        Refresh();
    }

    public void Refresh()
    {
        var samples = _historyBuffer.GetSamples(_selectedWindow);
        SampleCount = samples.Count;

        ReplaceSeries(CpuTemperatureSeries, samples.Select(s => s.CpuTemperatureCelsius));
        ReplaceSeries(FanRpmSeries, samples.Select(s => s.AverageFanSpeedRpm));
        ReplaceSeries(FanDutySeries, samples.Select(s => (float)s.AverageFanDutyPercent));
        ReplaceSeries(CpuPowerSeries, samples.Where(s => s.CpuPowerWatts.HasValue).Select(s => s.CpuPowerWatts!.Value));
        ReplaceSeries(GpuPowerSeries, samples.Where(s => s.GpuPowerWatts.HasValue).Select(s => s.GpuPowerWatts!.Value));

        if (samples.Count == 0)
        {
            SummaryText = "等待采样…";
            return;
        }

        var first = samples[0].Timestamp;
        var last = samples[^1].Timestamp;
        var cpuMin = samples.Min(s => s.CpuTemperatureCelsius);
        var cpuMax = samples.Max(s => s.CpuTemperatureCelsius);
        SummaryText = $"{first:HH:mm:ss} – {last:HH:mm:ss} · CPU {cpuMin:F0}–{cpuMax:F0}°C · {samples.Count} 个样本";
    }

    [RelayCommand]
    private void ExportSummaryCsv()
    {
        var samples = _historyBuffer.GetSamples(_selectedWindow);
        if (samples.Count == 0)
        {
            System.Windows.MessageBox.Show("暂无历史数据可导出。", "导出 CSV", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "导出历史 CSV",
            Filter = "CSV 文件 (*.csv)|*.csv",
            FileName = $"fantuner-history-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
        };

        if (dialog.ShowDialog() != true)
            return;

        File.WriteAllText(dialog.FileName, TelemetryCsvExporter.Export(samples));
    }

    [RelayCommand]
    private void ExportDetailedCsv()
    {
        var samples = _historyBuffer.GetSamples(_selectedWindow);
        if (samples.Count == 0)
        {
            System.Windows.MessageBox.Show("暂无历史数据可导出。", "导出 CSV", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "导出风扇明细 CSV",
            Filter = "CSV 文件 (*.csv)|*.csv",
            FileName = $"fantuner-fans-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
        };

        if (dialog.ShowDialog() != true)
            return;

        File.WriteAllText(dialog.FileName, TelemetryCsvExporter.ExportDetailed(samples));
    }

    private static void ReplaceSeries(ObservableCollection<float> target, IEnumerable<float> values)
    {
        target.Clear();
        foreach (var value in values)
            target.Add(value);
    }
}

public sealed record HistoryWindowOption(TimeSpan Duration, string Title);
