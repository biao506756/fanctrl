using System.Windows;
using System.Windows.Controls;

namespace FanTuner.Presentation.Controls;

/// <summary>Simple label: value row for info displays (CPU-Z style).</summary>
public sealed class InfoRow : System.Windows.Controls.Control
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(InfoRow),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(string), typeof(InfoRow),
            new PropertyMetadata(string.Empty));

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    static InfoRow()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(InfoRow),
            new FrameworkPropertyMetadata(typeof(InfoRow)));
    }
}
