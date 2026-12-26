namespace WindowsMetrics.Services.Abstractions;

/// <summary>ドライブ文字から物理ディスクのモデル名を引く表を返す。</summary>
public interface IDriveModelProvider
{
    // キーはコロンの無いドライブ文字（大文字小文字を区別しない）。失敗時は得られた分だけを返す。
    IReadOnlyDictionary<string, string> GetDriveModels();
}
