using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WindowsMetrics.ViewModels;

namespace WindowsMetrics.Views.Sections;

public partial class NetworkTotalSection : UserControl
{
    public NetworkTotalSection()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateSparkline();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is NetworkViewModel previous) previous.PropertyChanged -= OnViewModelChanged;
        if (e.NewValue is NetworkViewModel current) current.PropertyChanged += OnViewModelChanged;
        UpdateSparkline();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NetworkViewModel.SparklineRevision))
            UpdateSparkline();
    }

    private void UpdateSparkline()
    {
        if (DataContext is not NetworkViewModel vm) return;
        double w = NetCanvas.ActualWidth > 0 ? NetCanvas.ActualWidth : 280;
        const double h = 30;
        NetZeroLine.X2 = w;
        var (rx, tx) = vm.Sparkline.ToPoints(w, h);
        NetRxLine.Points = [.. rx];
        NetTxLine.Points = [.. tx];
    }
}
