namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// v3.2.5 C8: the golden tables of the packed evaluator — every operator and standard function
/// over operands of every form, with the result (value, CLR shape, type, width and type mark, or
/// the exception) the evaluator over objects gave when the table was written (the equivalence
/// tests A9/C5 proved both identical, then the old path was deleted). A row is
/// <c>call TAB result</c> (the tables are gzip-compressed); set <c>KMILA_WRITE_GOLDEN=1</c> to write a table again (only with an
/// intended, GHDL-checked change of results).
/// </summary>
internal static class EvaluatorGolden
{
    private static string PathOf(string table) => EngineFixture.FixturePath("EvaluatorGolden", table);

    // The source copy, so a write lands in the repository (the test runs from bin/).
    private static string SourcePathOf(string table) =>
        System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Fixtures", "EvaluatorGolden", table);

    /// <summary>
    /// Checks <paramref name="rows"/> (call, result) against <paramref name="table"/>; every call
    /// must be in it with the same result, or with the result <paramref name="explained"/> gives it (an intended change,
    /// listed with its reason beside the table; a listed call whose result is the table's again is stale and fails too).
    /// Each failure names the call, the expected and the actual result.
    /// </summary>
    public static void Verify(string table, IReadOnlyList<(string Call, string Result)> rows, IReadOnlyDictionary<string, string>? explained = null)
    {
        if (Environment.GetEnvironmentVariable("KMILA_WRITE_GOLDEN") == "1")
        {
            var lines = rows.DistinctBy(r => r.Call).Select(r => $"{Escape(r.Call)}\t{Escape(r.Result)}");
            using var file = File.Create(SourcePathOf(table));
            using var zip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionLevel.SmallestSize);
            using var writer = new StreamWriter(zip);
            foreach (var line in lines) writer.WriteLine(line);
            return;
        }
        var expected = Read(table);
        var problems = new List<string>();
        foreach (var (call, result) in rows)
        {
            string? accepted = explained?.GetValueOrDefault(call);
            if (!expected.TryGetValue(call, out var want))
            {
                // A row new to the table (its key carries a value that changed on purpose) passes only as listed.
                if (accepted != result) problems.Add($"{call}: not in {table}{(accepted is null ? "" : $" (listed as {accepted})")} (got {result})");
            }
            else if (accepted is not null && want == result) problems.Add($"{call}: listed as an explained change to {accepted}, but gives the table's {want} again (stale: remove it from the list)");
            else if (want != result && accepted != result)
                problems.Add($"{call}: expected {want}{(accepted is null ? "" : $" (or the explained {accepted})")}, got {result}");
        }
        Assert.True(problems.Count == 0, $"{problems.Count} of {rows.Count} rows differ from {table} (first 25):\n" + string.Join('\n', problems.Take(25)));
    }

    /// <summary>The rows of <paramref name="table"/> (call → result).</summary>
    public static Dictionary<string, string> Read(string table)
    {
        Assert.True(File.Exists(PathOf(table)), $"the golden table {table} is missing at {PathOf(table)}");
        var rows = new Dictionary<string, string>(StringComparer.Ordinal);
        using var reader = new StreamReader(new System.IO.Compression.GZipStream(File.OpenRead(PathOf(table)), System.IO.Compression.CompressionMode.Decompress));
        for (string? line; (line = reader.ReadLine()) is not null;)
        {
            int tab = line.IndexOf('\t');
            Assert.True(tab > 0, $"{table}: malformed row (no tab): {line}");
            rows[Unescape(line[..tab])] = Unescape(line[(tab + 1)..]);
        }
        return rows;
    }

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r");

    private static string Unescape(string s)
    {
        var b = new System.Text.StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != '\\' || i + 1 == s.Length) { b.Append(s[i]); continue; }
            char n = s[++i];
            b.Append(n switch { 't' => '\t', 'n' => '\n', 'r' => '\r', _ => n });
        }
        return b.ToString();
    }
}
