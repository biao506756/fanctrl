using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.Presentation.Models;
using WpfPoint = System.Windows.Point;

namespace FanTuner.Presentation.Controls;

/// <summary>
/// 多温度源混合编辑相关的路由事件参数：携带要添加/移除的温度源信息。
/// </summary>
public sealed class MixSourceRoutedEventArgs : RoutedEventArgs
{
    public MixSourceRoutedEventArgs(RoutedEvent routedEvent, object source) : base(routedEvent, source)
    {
    }

    public TemperatureSourceMode Mode { get; init; }
    public SourceMixItem? Item { get; init; }
}

public partial class FanCurveEditorControl : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty CurveProperty =
        DependencyProperty.Register(
            nameof(Curve),
            typeof(FanCurve),
            typeof(FanCurveEditorControl),
            new PropertyMetadata(null, OnCurveChanged));

    public static readonly DependencyProperty PreviewTemperatureProperty =
        DependencyProperty.Register(
            nameof(PreviewTemperature),
            typeof(float),
            typeof(FanCurveEditorControl),
            new PropertyMetadata(0f, OnRedraw));

    public static readonly DependencyProperty MinimumDutyFloorProperty =
        DependencyProperty.Register(
            nameof(MinimumDutyFloor),
            typeof(byte),
            typeof(FanCurveEditorControl),
            new PropertyMetadata((byte)0, OnRedraw));

    /// <summary>参与混合的温度源集合（来自 FanChannelViewModel.SourceMixItems）。全局曲线编辑器不绑定 → 混合区域折叠。</summary>
    public static readonly DependencyProperty SourceMixItemsProperty =
        DependencyProperty.Register(
            nameof(SourceMixItems),
            typeof(IEnumerable),
            typeof(FanCurveEditorControl),
            new PropertyMetadata(null));

    /// <summary>可添加的混合源列表（来自 FanChannelViewModel.AvailableMixSources）。</summary>
    public static readonly DependencyProperty AvailableMixSourcesProperty =
        DependencyProperty.Register(
            nameof(AvailableMixSources),
            typeof(IEnumerable),
            typeof(FanCurveEditorControl),
            new PropertyMetadata(null));

    /// <summary>曲线是否已启用多温度源混合（有至少一个混合源）。仅在此为 true 时显示混合区域，保证未启用时与原单源 UI 完全一致。</summary>
    public static readonly DependencyProperty HasMixedSourceProperty =
        DependencyProperty.Register(
            nameof(HasMixedSource),
            typeof(bool),
            typeof(FanCurveEditorControl),
            new PropertyMetadata(false));

    public static readonly RoutedEvent CurveChangedEvent =
        EventManager.RegisterRoutedEvent(
            nameof(CurveChanged),
            RoutingStrategy.Bubble,
            typeof(RoutedEventHandler),
            typeof(FanCurveEditorControl));

    public static readonly RoutedEvent AddMixSourceRequestedEvent =
        EventManager.RegisterRoutedEvent(
            nameof(AddMixSourceRequested),
            RoutingStrategy.Bubble,
            typeof(RoutedEventHandler),
            typeof(FanCurveEditorControl));

    public static readonly RoutedEvent RemoveMixSourceRequestedEvent =
        EventManager.RegisterRoutedEvent(
            nameof(RemoveMixSourceRequested),
            RoutingStrategy.Bubble,
            typeof(RoutedEventHandler),
            typeof(FanCurveEditorControl));

    public static readonly RoutedEvent ClearMixRequestedEvent =
        EventManager.RegisterRoutedEvent(
            nameof(ClearMixRequested),
            RoutingStrategy.Bubble,
            typeof(RoutedEventHandler),
            typeof(FanCurveEditorControl));

    private int _dragIndex = -1;
    private bool _isDragging;

    public FanCurveEditorControl()
    {
        InitializeComponent();
        Loaded += (_, _) => Redraw();
        SizeChanged += (_, _) => Redraw();
    }

    public event RoutedEventHandler CurveChanged
    {
        add => AddHandler(CurveChangedEvent, value);
        remove => RemoveHandler(CurveChangedEvent, value);
    }

    public FanCurve? Curve
    {
        get => (FanCurve?)GetValue(CurveProperty);
        set => SetValue(CurveProperty, value);
    }

    public float PreviewTemperature
    {
        get => (float)GetValue(PreviewTemperatureProperty);
        set => SetValue(PreviewTemperatureProperty, value);
    }

    public byte MinimumDutyFloor
    {
        get => (byte)GetValue(MinimumDutyFloorProperty);
        set => SetValue(MinimumDutyFloorProperty, value);
    }

    public IEnumerable? SourceMixItems
    {
        get => (IEnumerable?)GetValue(SourceMixItemsProperty);
        set => SetValue(SourceMixItemsProperty, value);
    }

    public IEnumerable? AvailableMixSources
    {
        get => (IEnumerable?)GetValue(AvailableMixSourcesProperty);
        set => SetValue(AvailableMixSourcesProperty, value);
    }

    public bool HasMixedSource
    {
        get => (bool)GetValue(HasMixedSourceProperty);
        set => SetValue(HasMixedSourceProperty, value);
    }

    public event RoutedEventHandler AddMixSourceRequested
    {
        add => AddHandler(AddMixSourceRequestedEvent, value);
        remove => RemoveHandler(AddMixSourceRequestedEvent, value);
    }

    public event RoutedEventHandler RemoveMixSourceRequested
    {
        add => AddHandler(RemoveMixSourceRequestedEvent, value);
        remove => RemoveHandler(RemoveMixSourceRequestedEvent, value);
    }

    public event RoutedEventHandler ClearMixRequested
    {
        add => AddHandler(ClearMixRequestedEvent, value);
        remove => RemoveHandler(ClearMixRequestedEvent, value);
    }

    private static void OnCurveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((FanCurveEditorControl)d).Redraw();

    private static void OnRedraw(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((FanCurveEditorControl)d).Redraw();

    private void Redraw()
    {
        if (ChartCanvas is null || ChartHost is null)
            return;

        ChartCanvas.Children.Clear();

        var width = ChartHost.ActualWidth;
        var height = ChartHost.ActualHeight;
        if (width < 20 || height < 20)
            return;

        const double padLeft = 30;
        const double padRight = 10;
        const double padTop = 8;
        const double padBottom = 18;
        var plotW = width - padLeft - padRight;
        var plotH = height - padTop - padBottom;

        const float minTemp = 20f;
        const float maxTemp = 100f;
        const byte minDuty = 0;
        const byte maxDuty = 100;

        DrawGrid(padLeft, padTop, plotW, plotH, minTemp, maxTemp);

        var curve = Curve;
        if (curve is null || curve.CurvePoints.Count == 0)
            return;

        var points = curve.CurvePoints.OrderBy(p => p.TemperatureCelsius).ToList();
        var polyline = new Polyline
        {
            Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x89, 0xB4, 0xFA)),
            StrokeThickness = 2,
            StrokeLineJoin = PenLineJoin.Round
        };

        foreach (var point in points)
        {
            polyline.Points.Add(new WpfPoint(
                padLeft + MapTemp(point.TemperatureCelsius, plotW, minTemp, maxTemp),
                padTop + MapDuty(point.DutyPercent, plotH, minDuty, maxDuty)));
        }

        ChartCanvas.Children.Add(polyline);

        if (MinimumDutyFloor > 0)
        {
            var floorY = padTop + MapDuty(MinimumDutyFloor, plotH, minDuty, maxDuty);
            ChartCanvas.Children.Add(new Line
            {
                X1 = padLeft,
                Y1 = floorY,
                X2 = padLeft + plotW,
                Y2 = floorY,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(120, 0xFA, 0xB3, 0x87)),
                StrokeThickness = 1,
                StrokeDashArray = [4, 3]
            });
        }

        if (PreviewTemperature > minTemp)
        {
            var previewX = padLeft + MapTemp(PreviewTemperature, plotW, minTemp, maxTemp);
            ChartCanvas.Children.Add(new Line
            {
                X1 = previewX,
                Y1 = padTop,
                X2 = previewX,
                Y2 = padTop + plotH,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(96, 0xA6, 0xE3, 0xA1)),
                StrokeThickness = 1,
                StrokeDashArray = [3, 3]
            });
        }

        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            var x = padLeft + MapTemp(point.TemperatureCelsius, plotW, minTemp, maxTemp);
            var y = padTop + MapDuty(point.DutyPercent, plotH, minDuty, maxDuty);
            var ellipse = new Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xCB, 0xA6, 0xF7)),
                Stroke = System.Windows.Media.Brushes.White,
                StrokeThickness = 1,
                Tag = i
            };
            Canvas.SetLeft(ellipse, x - 5);
            Canvas.SetTop(ellipse, y - 5);
            ChartCanvas.Children.Add(ellipse);
        }
    }

    private void DrawGrid(double left, double top, double w, double h, float minTemp, float maxTemp)
    {
        var tempLabels = new[] { maxTemp, (maxTemp + minTemp) / 2, minTemp };
        for (var i = 0; i < tempLabels.Length; i++)
        {
            var y = top + h * i / (tempLabels.Length - 1);
            ChartCanvas.Children.Add(new Line
            {
                X1 = left, Y1 = y, X2 = left + w, Y2 = y,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(64, 0xCD, 0xD6, 0xF4)),
                StrokeThickness = 1
            });

            var label = new TextBlock
            {
                Text = $"{tempLabels[i]:F0}°",
                FontSize = 10,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x93, 0x99, 0xB2))
            };
            Canvas.SetLeft(label, 2);
            Canvas.SetTop(label, y - 7);
            ChartCanvas.Children.Add(label);
        }

        var dutyLabels = new[] { 100, 50, 0 };
        for (var i = 0; i < dutyLabels.Length; i++)
        {
            var x = left + w * i / (dutyLabels.Length - 1);
            var label = new TextBlock
            {
                Text = $"{dutyLabels[i]}%",
                FontSize = 10,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x93, 0x99, 0xB2))
            };
            Canvas.SetLeft(label, x - 10);
            Canvas.SetTop(label, top + h + 2);
            ChartCanvas.Children.Add(label);
        }
    }

    private void ChartHost_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Curve is null)
            return;

        var plot = GetPlotRect();
        var pos = e.GetPosition(ChartHost);
        var hitIndex = HitTestPoint(pos, plot);
        if (hitIndex >= 0)
        {
            _dragIndex = hitIndex;
            _isDragging = true;
            ChartHost.CaptureMouse();
            e.Handled = true;
            return;
        }

        if (e.ClickCount >= 2)
        {
            AddPointAt(pos, plot);
            e.Handled = true;
        }
    }

    private void ChartHost_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging || _dragIndex < 0 || Curve is null)
            return;

        var plot = GetPlotRect();
        var pos = e.GetPosition(ChartHost);
        var (temp, duty) = ScreenToCurve(pos, plot);
        UpdatePoint(_dragIndex, temp, duty);
        RaiseCurveChanged();
        Redraw();
    }

    private void ChartHost_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging)
            return;

        _isDragging = false;
        _dragIndex = -1;
        ChartHost.ReleaseMouseCapture();
    }

    private void ChartHost_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Curve is null || Curve.CurvePoints.Count <= 2)
            return;

        var plot = GetPlotRect();
        var hitIndex = HitTestPoint(e.GetPosition(ChartHost), plot);
        if (hitIndex < 0)
            return;

        var sorted = Curve.CurvePoints.OrderBy(p => p.TemperatureCelsius).ToList();
        var point = sorted[hitIndex];
        Curve.CurvePoints.Remove(point);
        RaiseCurveChanged();
        Redraw();
        e.Handled = true;
    }

    private void AddPointAt(WpfPoint pos, PlotRect plot)
    {
        if (Curve is null)
            return;

        var (temp, duty) = ScreenToCurve(pos, plot);
        Curve.CurvePoints.Add(new CurvePoint(temp, duty));
        RaiseCurveChanged();
        Redraw();
    }

    private void UpdatePoint(int sortedIndex, float temp, byte duty)
    {
        if (Curve is null)
            return;

        var sorted = Curve.CurvePoints.OrderBy(p => p.TemperatureCelsius).ToList();
        if (sortedIndex < 0 || sortedIndex >= sorted.Count)
            return;

        var original = sorted[sortedIndex];
        var index = Curve.CurvePoints.IndexOf(original);
        if (index < 0)
            return;

        Curve.CurvePoints[index] = new CurvePoint(temp, duty);
    }

    private int HitTestPoint(WpfPoint pos, PlotRect plot)
    {
        if (Curve is null)
            return -1;

        const float minTemp = 20f;
        const float maxTemp = 100f;
        const byte minDuty = 0;
        const byte maxDuty = 100;

        var sorted = Curve.CurvePoints.OrderBy(p => p.TemperatureCelsius).ToList();
        for (var i = 0; i < sorted.Count; i++)
        {
            var x = plot.Left + MapTemp(sorted[i].TemperatureCelsius, plot.Width, minTemp, maxTemp);
            var y = plot.Top + MapDuty(sorted[i].DutyPercent, plot.Height, minDuty, maxDuty);
            if (Math.Abs(pos.X - x) <= 8 && Math.Abs(pos.Y - y) <= 8)
                return i;
        }

        return -1;
    }

    private PlotRect GetPlotRect()
    {
        const double padLeft = 30;
        const double padRight = 10;
        const double padTop = 8;
        const double padBottom = 18;
        return new PlotRect(
            padLeft,
            padTop,
            Math.Max(1, ChartHost.ActualWidth - padLeft - padRight),
            Math.Max(1, ChartHost.ActualHeight - padTop - padBottom));
    }

    private static (float Temp, byte Duty) ScreenToCurve(WpfPoint pos, PlotRect plot)
    {
        const float minTemp = 20f;
        const float maxTemp = 100f;
        const byte minDuty = 0;
        const byte maxDuty = 100;

        var tempRatio = Math.Clamp((pos.X - plot.Left) / plot.Width, 0, 1);
        var dutyRatio = Math.Clamp((pos.Y - plot.Top) / plot.Height, 0, 1);
        var temp = minTemp + (float)(tempRatio * (maxTemp - minTemp));
        var duty = (byte)Math.Round(maxDuty - dutyRatio * (maxDuty - minDuty));
        return (temp, duty);
    }

    private static double MapTemp(float temp, double width, float minTemp, float maxTemp)
    {
        var ratio = (Math.Clamp(temp, minTemp, maxTemp) - minTemp) / (maxTemp - minTemp);
        return width * ratio;
    }

    private static double MapDuty(byte duty, double height, byte minDuty, byte maxDuty)
    {
        var ratio = (Math.Clamp(duty, minDuty, maxDuty) - minDuty) / (double)(maxDuty - minDuty);
        return height * (1 - ratio);
    }

    private void RaiseCurveChanged() => RaiseEvent(new RoutedEventArgs(CurveChangedEvent, this));

    // --- 多温度源混合交互 ---

    private void DisableMixButton_Click(object sender, RoutedEventArgs e)
        => RaiseEvent(new RoutedEventArgs(ClearMixRequestedEvent, this));

    private void RemoveSourceButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is SourceMixItem item)
            RaiseEvent(new MixSourceRoutedEventArgs(RemoveMixSourceRequestedEvent, this) { Item = item });
    }

    private void AddSourceButton_Click(object sender, RoutedEventArgs e)
        => AddSourceComboBox.IsDropDownOpen = true;

    private void AddSourceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AddSourceComboBox.SelectedItem is not TemperatureSourceOption option)
            return;

        RaiseEvent(new MixSourceRoutedEventArgs(AddMixSourceRequestedEvent, this) { Mode = option.Mode });

        // 复位选择，便于再次添加同一/其他源
        AddSourceComboBox.SelectedItem = null;
    }

    private readonly record struct PlotRect(double Left, double Top, double Width, double Height);
}
