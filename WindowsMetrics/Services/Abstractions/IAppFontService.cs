namespace WindowsMetrics.Services.Abstractions;

/// <summary>利用できるフォントの一覧と、画面の文字の資源を扱う。</summary>
public interface IAppFontService
{
    IReadOnlyList<string> GetInstalledFamilies();
    void Apply(string familyName, double size);
}
