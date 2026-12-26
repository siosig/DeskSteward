using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DeskSteward.Models.Clock;
using DeskSteward.Models.Localization;

namespace DeskSteward.Views.Sections;

public partial class CalendarSection : UserControl
{
    private DateTime _displayMonth;

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private DateTime _today = DateTime.Today;

    public CalendarSection()
    {
        InitializeComponent();
        _displayMonth = new DateTime(_today.Year, _today.Month, 1);
        BuildDowHeader();
        RebuildCalendar();
        _timer.Tick += (_, _) => Tick();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                Tick();
                _timer.Start();
            }
            else
            {
                _timer.Stop();
            }
        };
    }

    private void Tick()
    {
        DateTime now = DateTime.Now;
        Clock.SetTime(TimeOnly.FromDateTime(now));
        if (now.Date == _today)
            return;

        _displayMonth = CalendarRollover.DisplayMonth(_displayMonth, _today, now.Date);
        _today = now.Date;
        RebuildCalendar();
    }

    private void BuildDowHeader()
    {
        var grid = DowHeader;
        string[] labels = UiStrings.Calendar_DayLabels.Split(',');
        for (int i = 0; i < 7; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (int i = 0; i < 7; i++)
        {
            var tb = new TextBlock
            {
                Text = labels[i],
                FontFamily = new FontFamily("Cascadia Mono"),
                FontSize = 9,
                TextAlignment = TextAlignment.Center,
                Foreground = i == 0 ? new SolidColorBrush(Color.FromRgb(0xFF, 0x43, 0x43))
                           : i == 6 ? new SolidColorBrush(Color.FromRgb(0x60, 0xCD, 0xFF))
                           : new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)),
            };
            Grid.SetColumn(tb, i);
            grid.Children.Add(tb);
        }
    }

    private void RebuildCalendar()
    {
        MonthLabel.Text = _displayMonth.ToString("yyyy / MM", CultureInfo.CurrentCulture);

        var grid = DaysGrid;
        grid.Children.Clear();
        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();

        for (int i = 0; i < 7; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var firstDay = _displayMonth;
        int startCol = (int)firstDay.DayOfWeek; // 0=Sun
        int daysInMonth = DateTime.DaysInMonth(firstDay.Year, firstDay.Month);
        int rows = (int)Math.Ceiling((startCol + daysInMonth) / 7.0);

        for (int r = 0; r < rows; r++)
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });

        for (int day = 1; day <= daysInMonth; day++)
        {
            var date = new DateTime(firstDay.Year, firstDay.Month, day);
            int col = ((int)date.DayOfWeek);
            int row = (startCol + day - 1) / 7;

            bool isToday = date == _today;
            var cell = BuildDayCell(day, col, isToday);
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, col);
            grid.Children.Add(cell);
        }
    }

    private static Border BuildDayCell(int day, int col, bool isToday)
    {
        Brush fg = col == 0 ? new SolidColorBrush(Color.FromRgb(0xFF, 0x43, 0x43))
                 : col == 6 ? new SolidColorBrush(Color.FromRgb(0x60, 0xCD, 0xFF))
                 : Brushes.White;

        var tb = new TextBlock
        {
            Text = day.ToString(CultureInfo.CurrentCulture),
            FontFamily = new FontFamily("Cascadia Mono"),
            FontSize = 10,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = isToday ? Brushes.Black : fg,
        };

        return new Border
        {
            Child = tb,
            CornerRadius = new CornerRadius(3),
            Margin = new Thickness(1),
            Background = isToday
                ? new SolidColorBrush(Color.FromRgb(0x60, 0xCD, 0xFF))
                : Brushes.Transparent,
        };
    }

    private void PrevBtn_Click(object sender, RoutedEventArgs e)
    {
        _displayMonth = _displayMonth.AddMonths(-1);
        RebuildCalendar();
    }

    private void NextBtn_Click(object sender, RoutedEventArgs e)
    {
        _displayMonth = _displayMonth.AddMonths(1);
        RebuildCalendar();
    }
}
