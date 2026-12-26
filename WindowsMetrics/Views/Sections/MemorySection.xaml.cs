using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using WindowsMetrics.ViewModels;

namespace WindowsMetrics.Views.Sections;

public partial class MemorySection : UserControl
{
    public MemorySection()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateBars();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is MemoryViewModel previous) previous.PropertyChanged -= OnViewModelChanged;
        if (e.NewValue is MemoryViewModel current) current.PropertyChanged += OnViewModelChanged;
        UpdateBars();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MemoryViewModel.UsagePercent) or nameof(MemoryViewModel.PagefilePercent))
            UpdateBars();
    }

    private void UpdateBars()
    {
        if (DataContext is not MemoryViewModel vm) return;
        double w = ActualWidth - 20;
        if (w <= 0) return;
        MemBar.Width = w * vm.UsagePercent / 100;
        PageBar.Width = w * vm.PagefilePercent / 100;
    }
}
