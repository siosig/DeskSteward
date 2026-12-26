namespace WindowsMetrics.Services.Abstractions;

/// <summary>画面から変更できる利用者の設定。</summary>
public interface IUserSettings
{
    string FontFamilyName { get; set; }
    double FontSize { get; set; }
    bool IsCalendarExpanded { get; set; }
    void Save();
}
