namespace WindowsMetrics.Tests.Support;

// フックやレジストリなど、OS 全体で共有する状態を使うテストは並列に走らせない。
[CollectionDefinition("OsState", DisableParallelization = true)]
public sealed class OsStateTests;
