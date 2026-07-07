using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using WpfPoint = System.Windows.Point;

namespace FanTuner.Presentation.Controls;

public partial class TemperatureChartControl : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty ValuesProperty =
        DependencyProperty.Register(
            nameof(Values),
            typeof(IEnumerable<float>),
            typeof(TemperatureChartControl),
            new PropertyMetadata(null, OnValuesChanged));

    public static readonly DependencyProperty MinTemperatureProperty =
        DependencyProperty.Register(nameof(MinTemperature), typeof(float), typeof(TemperatureChartControl),
            new PropertyMetadata(20f, OnValuesChanged));

    public static readonly DependencyProperty MaxTemperatureProperty =
        DependencyProperty.Register(nameof(MaxTemperature), typeof(float), typeof(TemperatureChartControl),
            new PropertyMetadata(100f, OnValuesChanged));

    private INotifyCollectionChanged? _subscribed;

    public TemperatureChartControl()
    {
        InitializeComponent();
        Loaded += (_, _) => Redraw();
        SizeChanged += (_, _) => Redraw();
    }

    public IEnumerable<float>? Values
    {
        get => (IEnumerable<float>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public float MinTemperature
    {
        get => (float)GetValue(MinTemperatureProperty);
        set => SetValue(MinTemperatureProperty, value);
    }

    public float MaxTemperature
    {
        get => (float)GetValue(MaxTemperatureProperty);
        set => SetValue(MaxTemperatureProperty, value);
    }

    private static void OnValuesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TemperatureChartControl chart)
            return;

        if (chart._subscribed is not null)
            chart._subscribed.CollectionChanged -= chart.OnCollectionChanged;

        chart._subscribed = e.NewValue as INotifyCollectionChanged;
        if (chart._subscribed is not null)
            chart._subscribed.CollectionChanged += chart.OnCollectionChanged;

        chart.Redraw();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Redraw();

    private void Redraw()
    {
        if (ChartCanvas is null || TempLine is null || TempFill is null)
            return;

        ChartCanvas.Children.Clear();

        var width = ChartHost.ActualWidth;
        var height = ChartHost.ActualHeight;
        if (width < 10 || height < 10)
            return;

        const double padLeft = 28;
        const double padRight = 6;
        const double padTop = 6;
        const double padBottom = 16;
        var plotW = width - padLeft - padRight;
        var plotH = height - padTop - padBottom;

        DrawGrid(padLeft, padTop, plotW, plotH);

        var data = Values?.ToList() ?? [];
        if (data.Count == 0)
            return;

        var points = new PointCollection();
        for (var i = 0; i < data.Count; i++)
        {
            var x = padLeft + plotW * i / Math.Max(1, data.Count - 1);
            var y = padTop + MapTemperature(data[i], plotH);
            points.Add(new WpfPoint(x, y));
        }

        TempLine.Points = points;

        var fill = new PointCollection(points);
        fill.Add(new WpfPoint(points[^1].X, padTop + plotH));
        fill.Add(new WpfPoint(points[0].X, padTop + plotH));
        TempFill.Points = fill;
    }

    private void DrawGrid(double left, double top, double w, double h)
    {
        var labels = new[] { MaxTemperature, (MaxTemperature + MinTemperature) / 2, MinTemperature };
        for (var i = 0; i < labels.Length; i++)
        {
            var y = top + h * i / (labels.Length - 1);
            var line = new Line
            {
                X1 = left, Y1 = y, X2 = left + w, Y2 = y,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(64, 0xCD, 0xD6, 0xF4)),
                StrokeThickness = 1
            };
            ChartCanvas.Children.Add(line);

            var label = new TextBlock
            {
                Text = $"{labels[i]:F0}°",
                FontSize = 10,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x93, 0x99, 0xB2))
            };
            Canvas.SetLeft(label, 2);
            Canvas.SetTop(label, y - 7);
            ChartCanvas.Children.Add(label);
        }
    }

    private double MapTemperature(float temp, double plotHeight)
    {
        var min = MinTemperature;
        var max = MaxTemperature;
        var clamped = Math.Clamp(temp, min, max);
        var ratio = (clamped - min) / (max - min);
        return plotHeight * (1 - ratio);
    }
}
