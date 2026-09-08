using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using WpfPoint = System.Windows.Point;

namespace FanTuner.Presentation.Controls;

public partial class MetricChartControl : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty ValuesProperty =
        DependencyProperty.Register(
            nameof(Values),
            typeof(IEnumerable<float>),
            typeof(MetricChartControl),
            new PropertyMetadata(null, OnValuesChanged));

    public static readonly DependencyProperty MinValueProperty =
        DependencyProperty.Register(nameof(MinValue), typeof(float), typeof(MetricChartControl),
            new PropertyMetadata(0f, OnVisualPropertyChanged));

    public static readonly DependencyProperty MaxValueProperty =
        DependencyProperty.Register(nameof(MaxValue), typeof(float), typeof(MetricChartControl),
            new PropertyMetadata(100f, OnVisualPropertyChanged));

    public static readonly DependencyProperty ValueSuffixProperty =
        DependencyProperty.Register(nameof(ValueSuffix), typeof(string), typeof(MetricChartControl),
            new PropertyMetadata(string.Empty, OnVisualPropertyChanged));

    public static readonly DependencyProperty StrokeBrushProperty =
        DependencyProperty.Register(nameof(StrokeBrush), typeof(System.Windows.Media.Brush), typeof(MetricChartControl),
            new PropertyMetadata(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x94, 0xE2, 0xD5)), OnVisualPropertyChanged));

    private readonly ObservableSeriesObserver _seriesObserver;

    public MetricChartControl()
    {
        _seriesObserver = new ObservableSeriesObserver(Redraw);
        InitializeComponent();
        Loaded += (_, _) => _seriesObserver.Observe(Values);
        Unloaded += (_, _) => _seriesObserver.Observe(null);
        SizeChanged += (_, _) => Redraw();
    }

    public IEnumerable<float>? Values
    {
        get => (IEnumerable<float>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public float MinValue
    {
        get => (float)GetValue(MinValueProperty);
        set => SetValue(MinValueProperty, value);
    }

    public float MaxValue
    {
        get => (float)GetValue(MaxValueProperty);
        set => SetValue(MaxValueProperty, value);
    }

    public string ValueSuffix
    {
        get => (string)GetValue(ValueSuffixProperty);
        set => SetValue(ValueSuffixProperty, value);
    }

    public System.Windows.Media.Brush StrokeBrush
    {
        get => (System.Windows.Media.Brush)GetValue(StrokeBrushProperty);
        set => SetValue(StrokeBrushProperty, value);
    }

    private static void OnValuesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not MetricChartControl chart)
            return;

        chart._seriesObserver.Observe(e.NewValue as IEnumerable<float>);
    }

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MetricChartControl chart)
            chart._seriesObserver.RefreshVisual();
    }

    private void Redraw()
    {
        if (ChartCanvas is null || MetricLine is null || MetricFill is null)
            return;

        ChartCanvas.Children.Clear();
        MetricLine.Stroke = StrokeBrush;

        var width = ChartHost.ActualWidth;
        var height = ChartHost.ActualHeight;
        if (width < 10 || height < 10)
            return;

        const double padLeft = 34;
        const double padRight = 6;
        const double padTop = 6;
        const double padBottom = 16;
        var plotW = width - padLeft - padRight;
        var plotH = height - padTop - padBottom;

        DrawGrid(padLeft, padTop, plotW, plotH);

        var data = Values?.ToList() ?? [];
        if (data.Count == 0)
        {
            DrawEmptyState(width, height);
            return;
        }

        var points = new PointCollection();
        for (var i = 0; i < data.Count; i++)
        {
            var x = padLeft + plotW * i / Math.Max(1, data.Count - 1);
            var y = padTop + MapValue(data[i], plotH);
            points.Add(new WpfPoint(x, y));
        }

        MetricLine.Points = points;

        var fill = new PointCollection(points);
        fill.Add(new WpfPoint(points[^1].X, padTop + plotH));
        fill.Add(new WpfPoint(points[0].X, padTop + plotH));
        MetricFill.Points = fill;
    }

    private void DrawGrid(double left, double top, double w, double h)
    {
        var labels = new[] { MaxValue, (MaxValue + MinValue) / 2, MinValue };
        for (var i = 0; i < labels.Length; i++)
        {
            var y = top + h * i / (labels.Length - 1);
            ChartCanvas.Children.Add(new Line
            {
                X1 = left, Y1 = y, X2 = left + w, Y2 = y,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(64, 0xCD, 0xD6, 0xF4)),
                StrokeThickness = 1
            });

            var label = new TextBlock
            {
                Text = $"{labels[i]:F0}{ValueSuffix}",
                FontSize = 11,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x93, 0x99, 0xB2))
            };
            Canvas.SetLeft(label, 2);
            Canvas.SetTop(label, y - 7);
            ChartCanvas.Children.Add(label);
        }
    }

    private double MapValue(float value, double plotHeight)
    {
        var min = MinValue;
        var max = MaxValue;
        if (max <= min)
            max = min + 1;

        var clamped = Math.Clamp(value, min, max);
        var ratio = (clamped - min) / (max - min);
        return plotHeight * (1 - ratio);
    }

    private void DrawEmptyState(double width, double height)
    {
        var label = new TextBlock
        {
            Text = "等待采样数据",
            FontSize = 12,
            Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x93, 0x99, 0xB2))
        };
        Canvas.SetLeft(label, Math.Max(36, width / 2 - 42));
        Canvas.SetTop(label, Math.Max(8, height / 2 - 10));
        ChartCanvas.Children.Add(label);
    }
}
