namespace WindowsMetrics.Models.Ime;

public enum LanguageType
{
    English = 0,

    Japanese = 1,
}

public readonly record struct LanguageInfo(LanguageType Language, bool IsImeOn);
