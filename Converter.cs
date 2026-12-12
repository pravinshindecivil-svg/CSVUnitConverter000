using System.Globalization;

namespace CSVUnitConverter;

public enum ConversionMode { FpsToMetric, MetricToFps, ReplaceText }

/// <param name="Precision">
/// Decimal places for the output number. When <see cref="ApplyPrecision"/> is set
/// and converting to inches, values are also rounded to the nearest (1/2)^Precision inch.
/// </param>
public sealed record ConversionOptions(
    ConversionMode Mode,
    int Precision,
    bool ApplyPrecision,
    string SearchText,
    string OldText,
    string NewText);

/// <summary>Pure conversion logic (no UI), same rules as the original 2016 tool.</summary>
public static class Converter
{
    public const double MmPerInch = 25.4;

    // Written on the first two lines of every converted file (as in the original tool).
    public const string UnitHeader = "UNIT,INCH";
    public const string ProfileHeader = "PROFILE,DEFAULT_PROFILE";

    /// <summary>
    /// Converts one CSV line. <paramref name="lineIndex"/> is zero-based.
    /// Layout of a data line: 4 text fields, then a number, then (text, number) pairs.
    /// </summary>
    public static string ConvertLine(string line, int lineIndex, ConversionOptions o)
    {
        if (o.Mode == ConversionMode.ReplaceText)
            return ReplaceInLine(line, o);

        if (lineIndex == 0) return UnitHeader;
        if (lineIndex == 1) return ProfileHeader;
        if (lineIndex == 2) return line;

        var f = line.Split(',');
        if (f.Length < 5) return line;               // not a data line, leave untouched

        var sb = new System.Text.StringBuilder();
        sb.Append(f[0]).Append(',').Append(f[1]).Append(',').Append(f[2]).Append(',').Append(f[3]);
        sb.Append(',').Append(ConvertNumber(f[4], o));

        int j = 5;
        for (; j + 1 < f.Length; j += 2)
            sb.Append(',').Append(f[j]).Append(',').Append(ConvertNumber(f[j + 1], o));
        if (j < f.Length)                            // odd trailing field: keep as is
            sb.Append(',').Append(f[j]);

        return sb.ToString();
    }

    public static string ConvertNumber(string text, ConversionOptions o)
    {
        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
            return text;                              // not a number: keep original text

        if (o.Mode == ConversionMode.FpsToMetric)
        {
            v *= MmPerInch;
        }
        else
        {
            v /= MmPerInch;
            if (o.ApplyPrecision)
            {
                double step = Math.Pow(0.5, o.Precision);
                v = Math.Round(v / step, 0) * step;
            }
        }
        return v.ToString("F" + o.Precision, CultureInfo.InvariantCulture);
    }

    public static string ReplaceInLine(string line, ConversionOptions o)
    {
        if (string.IsNullOrEmpty(o.OldText)) return line;
        if (o.SearchText.Length > 0 && !line.Contains(o.SearchText, StringComparison.Ordinal))
            return line;
        return line.Replace(o.OldText, o.NewText, StringComparison.Ordinal);
    }

    /// <summary>Converts every *.csv in <paramref name="source"/> into <paramref name="dest"/>.</summary>
    public static async Task<int> ConvertFolderAsync(
        string source, string dest, ConversionOptions o,
        IProgress<(int done, int total, string file)> progress, CancellationToken ct)
    {
        var files = Directory.GetFiles(source)
            .Where(p => p.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int done = 0;
        foreach (var path in files)
        {
            ct.ThrowIfCancellationRequested();
            progress.Report((done, files.Count, Path.GetFileName(path)));

            // Read everything first so source == destination is safe.
            var lines = await File.ReadAllLinesAsync(path, ct);
            var output = new List<string>(lines.Length);
            for (int i = 0; i < lines.Length; i++)
                output.Add(ConvertLine(lines[i], i, o));

            var target = Path.Combine(dest, Path.GetFileName(path));
            await File.WriteAllLinesAsync(target, output, new System.Text.UTF8Encoding(false), ct);
            done++;
        }
        progress.Report((done, files.Count, ""));
        return done;
    }
}
