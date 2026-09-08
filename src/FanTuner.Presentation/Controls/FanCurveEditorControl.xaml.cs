using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using FanTuner.Domain.ValueObjects;
using WpfPoint = System.Windows.Point;

namespace FanTuner.Presentation.Controls;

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

    public static readonly RoutedEvent CurveChangedEvent =
        EventManager.RegisterRoutedEvent(
            nameof(CurveChanged),
            RoutingStrategy.Bubble,
            typeof(RoutedEventHandler),
            typeof(FanCurveEditorControl));

    private int _dragIndex = -1;
    private int _selectedIndex = -1;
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

        const double padLeft = 38;
        const double padRight = 10;
        const double padTop = 8;
        const double padBottom = 24;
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
                Width = i == _selectedIndex ? 16 : 12,
                Height = i == _selectedIndex ? 16 : 12,
                Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x60, 0xA5, 0xFA)),
                Stroke = System.Windows.Media.Brushes.White,
                StrokeThickness = i == _selectedIndex ? 2 : 1,
                Tag = i
            };
            Canvas.SetLeft(ellipse, x - ellipse.Width / 2);
            Canvas.SetTop(ellipse, y - ellipse.Height / 2);
            ChartCanvas.Children.Add(ellipse);
        }
    }

    private void DrawGrid(double left, double top, double w, double h, float minTemp, float maxTemp)
    {
        var labels = FanCurveAxisLabels.Create(minTemp, maxTemp);
        for (var i = 0; i < labels.Vertical.Count; i++)
        {
            var y = top + h * i / (labels.Vertical.Count - 1);
            ChartCanvas.Children.Add(new Line
            {
                X1 = left, Y1 = y, X2 = left + w, Y2 = y,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(64, 0xCD, 0xD6, 0xF4)),
                StrokeThickness = 1
            });

            var label = new TextBlock
            {
                Text = labels.Vertical[i],
                FontSize = 11,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x93, 0x99, 0xB2))
            };
            Canvas.SetLeft(label, 2);
            Canvas.SetTop(label, y - 7);
            ChartCanvas.Children.Add(label);
        }

        for (var i = 0; i < labels.Horizontal.Count; i++)
        {
            var x = left + w * i / (labels.Horizontal.Count - 1);
            var label = new TextBlock
            {
                Text = labels.Horizontal[i],
                FontSize = 11,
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

        ChartHost.Focus();
        var plot = GetPlotRect();
        var pos = e.GetPosition(ChartHost);
        var hitIndex = HitTestPoint(pos, plot);
        if (hitIndex >= 0)
        {
            _dragIndex = hitIndex;
            _selectedIndex = hitIndex;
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
        _selectedIndex = Math.Min(hitIndex, Curve.CurvePoints.Count - 1);
        RaiseCurveChanged();
        Redraw();
        e.Handled = true;
    }

    private void AddPointAt(WpfPoint pos, PlotRect plot)
    {
        if (Curve is null)
            return;

        var (temp, duty) = ScreenToCurve(pos, plot);
        var addedPoint = new CurvePoint(temp, duty);
        Curve.CurvePoints.Add(addedPoint);
        _selectedIndex = Curve.CurvePoints
            .OrderBy(p => p.TemperatureCelsius)
            .ToList()
            .FindIndex(p => p == addedPoint);
        RaiseCurveChanged();
        Redraw();
    }

    private void ChartHost_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (Curve is null || Curve.CurvePoints.Count == 0)
            return;

        var points = Curve.CurvePoints.OrderBy(p => p.TemperatureCelsius).ToList();
        _selectedIndex = Math.Clamp(_selectedIndex < 0 ? 0 : _selectedIndex, 0, points.Count - 1);
        var handled = true;
        var step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 5 : 1;

        switch (e.Key)
        {
            case Key.Left when Keyboard.Modifiers.HasFlag(ModifierKeys.Control):
                UpdatePoint(_selectedIndex, points[_selectedIndex].TemperatureCelsius - step, points[_selectedIndex].DutyPercent);
                break;
            case Key.Right when Keyboard.Modifiers.HasFlag(ModifierKeys.Control):
                UpdatePoint(_selectedIndex, points[_selectedIndex].TemperatureCelsius + step, points[_selectedIndex].DutyPercent);
                break;
            case Key.Left:
                _selectedIndex = Math.Max(0, _selectedIndex - 1);
                break;
            case Key.Right:
                _selectedIndex = Math.Min(points.Count - 1, _selectedIndex + 1);
                break;
            case Key.Up:
                UpdatePoint(_selectedIndex, points[_selectedIndex].TemperatureCelsius,
                    (byte)Math.Clamp(points[_selectedIndex].DutyPercent + step, 0, 100));
                break;
            case Key.Down:
                UpdatePoint(_selectedIndex, points[_selectedIndex].TemperatureCelsius,
                    (byte)Math.Clamp(points[_selectedIndex].DutyPercent - step, 0, 100));
                break;
            case Key.Delete when points.Count > 2:
                Curve.CurvePoints.Remove(points[_selectedIndex]);
                _selectedIndex = Math.Min(_selectedIndex, Curve.CurvePoints.Count - 1);
                break;
            default:
                handled = false;
                break;
        }

        if (!handled)
            return;

        RaiseCurveChanged();
        Redraw();
        e.Handled = true;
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
        const double padLeft = 38;
        const double padRight = 10;
        const double padTop = 8;
        const double padBottom = 24;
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

    private readonly record struct PlotRect(double Left, double Top, double Width, double Height);
}
