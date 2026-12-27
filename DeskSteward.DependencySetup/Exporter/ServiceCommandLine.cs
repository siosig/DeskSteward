using System.Collections.Immutable;
using System.Text;

namespace DeskSteward.DependencySetup;

/// <summary>Service command line split into the executable and its arguments.</summary>
internal sealed record ServiceCommandLine(string Executable, ImmutableArray<string> Arguments)
{
    public static ServiceCommandLine Parse(string imagePath)
    {
        var position = 0;
        var executable = ReadExecutable(imagePath, ref position);
        var arguments = ImmutableArray.CreateBuilder<string>();
        SkipBlanks(imagePath, ref position);
        while (position < imagePath.Length)
        {
            arguments.Add(ReadArgument(imagePath, ref position));
            SkipBlanks(imagePath, ref position);
        }

        return new(executable, arguments.ToImmutable());
    }

    public string? GetFlag(string name) => GetFlags(name) is [.., var last] ? last : null;

    public ImmutableArray<string> GetFlags(string name)
    {
        var values = ImmutableArray.CreateBuilder<string>();
        for (var index = 0; index < Arguments.Length; index++)
        {
            if (Match(index, name, out var value) > 0 && value is not null)
            {
                values.Add(value);
            }
        }

        return values.ToImmutable();
    }

    public ServiceCommandLine WithFlag(string name, string value)
    {
        var kept = ImmutableArray.CreateBuilder<string>();
        for (var index = 0; index < Arguments.Length;)
        {
            var consumed = Match(index, name, out _);
            if (consumed == 0)
            {
                kept.Add(Arguments[index++]);
            }

            index += consumed;
        }

        kept.Add($"--{name}={value}");
        return this with { Arguments = kept.ToImmutable() };
    }

    public string ToImagePath()
    {
        // The executable is read without escape processing, so plain quotes are enough.
        var line = new StringBuilder(NeedsQuotes(Executable) ? $"\"{Executable}\"" : Executable);
        foreach (var argument in Arguments)
        {
            AppendArgument(line.Append(' '), argument);
        }

        return line.ToString();
    }

    // Returns how many arguments the flag at index occupies, or 0 when it is not the named flag.
    private int Match(int index, string name, out string? value)
    {
        value = null;
        var argument = Arguments[index];
        var dashes = argument.StartsWith("--", StringComparison.Ordinal) ? 2
            : argument.StartsWith('-') ? 1 : 0;
        var body = argument.AsSpan(dashes);
        if (dashes == 0 || !body.StartsWith(name, StringComparison.Ordinal))
        {
            return 0;
        }

        if (body.Length > name.Length)
        {
            if (body[name.Length] != '=')
            {
                return 0;
            }

            value = body[(name.Length + 1)..].ToString();
            return 1;
        }

        if (index + 1 < Arguments.Length && !Arguments[index + 1].StartsWith('-'))
        {
            value = Arguments[index + 1];
            return 2;
        }

        return 1;
    }

    private static bool IsBlank(char c) => c is ' ' or '\t';

    private static void SkipBlanks(string line, ref int position)
    {
        while (position < line.Length && IsBlank(line[position]))
        {
            position++;
        }
    }

    private static string ReadExecutable(string line, ref int position)
    {
        var quoted = line.StartsWith('"');
        var start = quoted ? 1 : 0;
        var end = start;
        while (end < line.Length && (quoted ? line[end] != '"' : !IsBlank(line[end])))
        {
            end++;
        }

        position = quoted && end < line.Length ? end + 1 : end;
        return line[start..end];
    }

    // Same quote and backslash rules as CommandLineToArgvW.
    private static string ReadArgument(string line, ref int position)
    {
        var argument = new StringBuilder();
        var quotes = 0;
        var backslashes = 0;
        while (position < line.Length && (quotes != 0 || !IsBlank(line[position])))
        {
            var c = line[position++];
            if (c != '"')
            {
                argument.Append(c);
                backslashes = c == '\\' ? backslashes + 1 : 0;
                continue;
            }

            // 2n backslashes give n and a delimiter; 2n+1 give n and a literal quote.
            argument.Length -= backslashes / 2;
            if (backslashes % 2 == 0)
            {
                quotes++;
            }
            else
            {
                argument[^1] = '"';
            }

            backslashes = 0;
            while (position < line.Length && line[position] == '"')
            {
                position++;
                if (++quotes == 3)
                {
                    argument.Append('"');
                    quotes = 0;
                }
            }

            quotes = quotes == 2 ? 0 : quotes;
        }

        return argument.ToString();
    }

    private static bool NeedsQuotes(string value) => value.Length == 0 || value.AsSpan().ContainsAny(' ', '\t');

    private static void AppendArgument(StringBuilder line, string argument)
    {
        if (!NeedsQuotes(argument) && !argument.Contains('"'))
        {
            line.Append(argument);
            return;
        }

        line.Append('"');
        var backslashes = 0;
        foreach (var c in argument)
        {
            if (c == '"')
            {
                // Double the preceding backslashes and escape the quote.
                line.Append('\\', backslashes + 1);
            }

            line.Append(c);
            backslashes = c == '\\' ? backslashes + 1 : 0;
        }

        line.Append('\\', backslashes).Append('"');
    }
}
