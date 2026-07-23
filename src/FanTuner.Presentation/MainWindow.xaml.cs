using FanTuner.Domain.Enums;
using FanTuner.Presentation.Controls;
using FanTuner.Presentation.Models;
using FanTuner.Presentation.Services;
using FanTuner.Presentation.ViewModels;
using System.Windows;
using Wpf.Ui.Controls;

namespace FanTuner.Presentation;

public partial class MainWindow : FluentWindow
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        AppIconProvider.ApplyToWindow(this);
        DataContext = viewModel;
    }

    public void SetShell(ShellViewModel shell)
    {
        MainMenu.DataContext = shell;
    }

    private void ChannelCurveEditor_CurveChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.NotifyChannelCurveChanged();
    }

    private void GlobalCurveEditor_CurveChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.OnGlobalCurveChanged();
    }

    // --- 多温度源混合（T4） ---

    private void ChannelCurveEditor_AddMixSourceRequested(object sender, RoutedEventArgs e)
    {
        if (e is MixSourceRoutedEventArgs args && DataContext is MainViewModel vm && vm.SelectedChannel is { } channel)
            channel.AddMixSource(args.Mode);
    }

    private void ChannelCurveEditor_RemoveMixSourceRequested(object sender, RoutedEventArgs e)
    {
        if (e is MixSourceRoutedEventArgs args && DataContext is MainViewModel vm && vm.SelectedChannel is { } channel && args.Item is { } item)
            channel.RemoveMixSource(item);
    }

    private void ChannelCurveEditor_ClearMixRequested(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm && vm.SelectedChannel is { } channel)
            channel.ClearMix();
    }

    private void MixSourceToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm && vm.SelectedChannel is { } channel)
            channel.AddDefaultMixSource();
    }

    private void MixSourceToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm && vm.SelectedChannel is { } channel)
            channel.ClearMix();
    }
}
