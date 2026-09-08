using FanTuner.Presentation.Controls;
using System.Collections.ObjectModel;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Shapes;

namespace FanTuner.Presentation.Tests;

public sealed class ChartBehaviorTests
{
    [Fact]
    public void Visual_refresh_keeps_observable_series_subscription()
    {
        var redrawCount = 0;
        var values = new ObservableCollection<float>();
        var observer = new ObservableSeriesObserver(() => redrawCount++);

        observer.Observe(values);
        observer.RefreshVisual();
        var beforeCollectionChange = redrawCount;

        values.Add(55f);

        Assert.True(redrawCount > beforeCollectionChange);
    }

    [Fact]
    public void Fan_curve_axes_label_temperature_horizontally_and_duty_vertically()
    {
        var labels = FanCurveAxisLabels.Create(20f, 100f);

        Assert.Equal(["20°", "60°", "100°"], labels.Horizontal);
        Assert.Equal(["100%", "50%", "0%"], labels.Vertical);
    }

    [Fact]
    public void Metric_chart_keeps_redrawing_after_visual_property_changes()
    {
        RunInSta(() =>
        {
            var values = new ObservableCollection<float> { 40f };
            var chart = new MetricChartControl { Values = values, Width = 320, Height = 160 };
            Arrange(chart);

            chart.MinValue = 20f;
            values.Add(55f);

            var line = Assert.IsType<Polyline>(chart.FindName("MetricLine"));
            Assert.Equal(2, line.Points.Count);
        });
    }

    [Fact]
    public void Temperature_chart_keeps_redrawing_after_range_changes()
    {
        RunInSta(() =>
        {
            var values = new ObservableCollection<float> { 42f };
            var chart = new TemperatureChartControl { Values = values, Width = 320, Height = 160 };
            Arrange(chart);

            chart.MaxTemperature = 95f;
            values.Add(58f);

            var line = Assert.IsType<Polyline>(chart.FindName("TempLine"));
            Assert.Equal(2, line.Points.Count);
        });
    }

    private static void Arrange(FrameworkElement control)
    {
        control.Measure(new Size(control.Width, control.Height));
        control.Arrange(new Rect(0, 0, control.Width, control.Height));
        control.UpdateLayout();
    }

    private static void RunInSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
            ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
