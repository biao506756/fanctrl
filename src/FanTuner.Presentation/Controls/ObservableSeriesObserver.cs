using System.Collections.Specialized;

namespace FanTuner.Presentation.Controls;

internal sealed class ObservableSeriesObserver : IDisposable
{
    private readonly Action _redraw;
    private INotifyCollectionChanged? _source;

    public ObservableSeriesObserver(Action redraw)
    {
        _redraw = redraw;
    }

    public void Observe(IEnumerable<float>? values)
    {
        if (_source is not null)
            _source.CollectionChanged -= OnCollectionChanged;

        _source = values as INotifyCollectionChanged;
        if (_source is not null)
            _source.CollectionChanged += OnCollectionChanged;

        _redraw();
    }

    public void RefreshVisual() => _redraw();

    public void Dispose()
    {
        if (_source is not null)
            _source.CollectionChanged -= OnCollectionChanged;

        _source = null;
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => _redraw();
}
