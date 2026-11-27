namespace QueryLab.Core;

/// <summary>Replaces the text between two marker comments of a Markdown file, so a generator can own that part and nothing else.</summary>
public static class MarkerSection
{
    /// <summary>The marker that opens the section <paramref name="name"/>.</summary>
    public static string StartMarker(string name) => $"<!-- {name}:start -->";

    /// <summary>The marker that closes the section <paramref name="name"/>.</summary>
    public static string EndMarker(string name) => $"<!-- {name}:end -->";

    /// <summary>
    /// Returns <paramref name="text"/> with what sits between <c>&lt;!-- name:start --&gt;</c> and <c>&lt;!-- name:end --&gt;</c>
    /// replaced by <paramref name="content"/> on its own lines. The markers stay; running it twice gives the same text.
    /// </summary>
    /// <exception cref="InvalidOperationException">A marker is missing, appears more than once, or the end comes before the start.</exception>
    public static string Replace(string text, string name, string content)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(content);

        var start = StartMarker(name);
        var end = EndMarker(name);
        var startIndex = FindOnly(text, start);
        var endIndex = FindOnly(text, end);
        if (endIndex < startIndex)
        {
            throw new InvalidOperationException($"The marker {end} comes before {start}.");
        }

        var body = content.Trim('\n', '\r');
        var middle = body.Length == 0 ? "\n" : $"\n{body}\n";
        return string.Concat(text.AsSpan(0, startIndex + start.Length), middle, text.AsSpan(endIndex));
    }

    private static int FindOnly(string text, string marker)
    {
        var first = text.IndexOf(marker, StringComparison.Ordinal);
        if (first < 0)
        {
            throw new InvalidOperationException($"The marker {marker} is missing.");
        }

        if (text.IndexOf(marker, first + marker.Length, StringComparison.Ordinal) >= 0)
        {
            throw new InvalidOperationException($"The marker {marker} appears more than once.");
        }

        return first;
    }
}
