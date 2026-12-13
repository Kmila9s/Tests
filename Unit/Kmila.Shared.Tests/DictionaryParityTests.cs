using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kmila.Shared.Services;
using Kmila.Shared.Tests.Content;

namespace Kmila.Shared.Tests;

/// <summary>
/// The UI dictionaries (<c>wwwroot/Dictionaries/&lt;code&gt;.json</c>, one per language of
/// <see cref="Traductor.AvailableLanguages"/>) stay in step with <c>es.json</c>, the reference:
/// the same keys, and in every key the same format placeholders (<c>{0}</c>, <c>{1:N0}</c>,
/// <c>{name}</c>), so a screen never shows a raw key and <c>string.Format</c> never drops or
/// misses an argument in another language.
/// </summary>
public class DictionaryParityTests
{
    private const string Reference = "es";
    private const string Folder = "App/Kmila/Kmila.Shared/wwwroot/Dictionaries";
    private const int MaxListed = 40;

    // A composite-format item ({index[,alignment][:format]} or {name...}); escaped braces are removed first.
    private static readonly Regex Placeholder = new(@"\{\s*(?<id>\d+|[A-Za-z_][A-Za-z0-9_]*)\s*(?:,\s*-?\d+\s*)?(?::[^{}]*)?\}", RegexOptions.CultureInvariant);

    [Fact]
    public void Every_language_has_exactly_the_keys_of_es()
    {
        var reference = Load(Reference);
        var expected = reference.Entries.Keys.ToHashSet(StringComparer.Ordinal);
        var report = new StringBuilder();
        var failing = 0;

        foreach (var dict in Others().Prepend(reference))
        {
            var keys = dict.Entries.Keys.ToHashSet(StringComparer.Ordinal);
            var missing = expected.Except(keys).Order(StringComparer.Ordinal).ToList();
            var extra = keys.Except(expected).Order(StringComparer.Ordinal).ToList();
            if (missing.Count == 0 && extra.Count == 0 && dict.Duplicates.Count == 0) continue;

            failing++;
            report.AppendLine($"  {dict.Display} ({dict.Entries.Count} claves): faltan {missing.Count}, sobran {extra.Count}, repetidas {dict.Duplicates.Count}");
            AppendList(report, "faltan (están en es.json)", missing);
            AppendList(report, "sobran (no están en es.json)", extra);
            AppendList(report, "repetidas en el archivo (gana la última)", dict.Duplicates);
        }

        if (failing > 0)
            Assert.Fail($"{failing} diccionario(s) no tienen exactamente las claves de {reference.Display} ({expected.Count} claves):\n{report}"
                + "Qué hacer: agrega a cada idioma las claves que le faltan, con su traducción; quita las que sobran (o agrégalas también a es.json si son nuevas) y deja una sola aparición de cada clave.");
    }

    [Fact]
    public void Every_key_has_the_placeholders_of_es()
    {
        var reference = Load(Reference);
        var mismatches = new List<string>();

        foreach (var dict in Others())
        {
            foreach (var (key, esText) in reference.Entries.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                if (!dict.Entries.TryGetValue(key, out var text)) continue; // missing keys: Every_language_has_exactly_the_keys_of_es
                var want = Markers(esText);
                var got = Markers(text);
                if (want.SequenceEqual(got, StringComparer.Ordinal)) continue;
                mismatches.Add($"  {dict.Code} · {key} ({dict.Display}): esperados {Show(want)}, obtenidos {Show(got)}\n"
                    + $"      es: \"{esText}\"\n      {dict.Code}: \"{text}\"");
            }
        }

        if (mismatches.Count > 0)
            Assert.Fail($"{mismatches.Count} clave(s) no tienen los mismos marcadores de formato que {reference.Display}"
                + (mismatches.Count > MaxListed ? $" (se listan {MaxListed})" : "") + ":\n"
                + string.Join("\n", mismatches.Take(MaxListed)) + "\n"
                + "Qué hacer: cada traducción debe usar los mismos marcadores ({0}, {1}, {nombre}…) y la misma cantidad de veces que es.json; el orden dentro del texto puede cambiar.");
    }

    /// <summary>A loaded dictionary: entries (the last of a repeated key wins, like the app's loader) and the repeated keys.</summary>
    private sealed record LanguageDictionary(string Code, string Display, IReadOnlyDictionary<string, string> Entries, List<string> Duplicates);

    private static IEnumerable<LanguageDictionary> Others() =>
        Traductor.AvailableLanguages.Values
            .Where(code => code != Reference)
            .Order(StringComparer.Ordinal)
            .Select(Load);

    private static LanguageDictionary Load(string code)
    {
        var display = $"{Folder}/{code}.json";
        var file = System.IO.Path.Combine(ContentRoot.Path, "Dictionaries", code + ".json");
        if (!File.Exists(file))
            throw new FileNotFoundException($"Falta {display} (buscado en {file}) para el idioma '{code}' de Traductor.AvailableLanguages: agrega el archivo o quita el idioma de la lista.", file);

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(File.ReadAllText(file)); // ReadAllText drops the BOM
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{display} no es JSON válido (línea {ex.LineNumber + 1}, byte {ex.BytePositionInLine + 1}): {ex.Message}", ex);
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"{display}: la raíz es {doc.RootElement.ValueKind}; se esperaba un objeto {{ \"CLAVE\": \"texto\" }}.");

            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicates = new List<string>();
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.String)
                    throw new InvalidDataException($"{display}: la clave {p.Name} vale {p.Value.ValueKind} ({p.Value.GetRawText()}); se esperaba un texto entre comillas.");
                if (entries.ContainsKey(p.Name)) duplicates.Add(p.Name);
                entries[p.Name] = p.Value.GetString()!;
            }
            return new(code, display, entries, duplicates.Order(StringComparer.Ordinal).ToList());
        }
    }

    /// <summary>The placeholder ids of <paramref name="text"/>, sorted (a multiset: repeats stay).</summary>
    private static List<string> Markers(string text) =>
        Placeholder.Matches(text.Replace("{{", "").Replace("}}", ""))
            .Select(m => m.Groups["id"].Value)
            .Order(StringComparer.Ordinal)
            .ToList();

    private static string Show(List<string> markers) =>
        markers.Count == 0 ? "(ninguno)" : string.Join(" ", markers.Select(id => "{" + id + "}"));

    private static void AppendList(StringBuilder report, string title, List<string> keys)
    {
        if (keys.Count == 0) return;
        report.AppendLine($"    {title}: {keys.Count}{(keys.Count > MaxListed ? $" (se listan {MaxListed})" : "")}");
        foreach (var key in keys.Take(MaxListed)) report.AppendLine($"      {key}");
    }
}
