using System.Text;
using Kmila.Shared.Services;

namespace Kmila.Shared.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// UI1-D3: Settings › import an FPGA, a language or a VHDL library. There is no
// size cap (user decision, 2026-12-05); a file that cannot be imported says
// why, and for broken JSON where it breaks (rule 25), instead of the old
// «Import failed — is the JSON valid?» for every case (also for libraries).
// ─────────────────────────────────────────────────────────────────────────────
public class UserAssetImportTests
{
    private static AssetImportResult? Check(UserAssetKind kind, string content, bool bom = false)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        if (bom) bytes = [0xEF, 0xBB, 0xBF, .. bytes];
        return UserAssetStore.Check(kind, bytes);
    }

    [Fact]
    public void Broken_JSON_says_the_line_and_position_where_it_breaks()
    {
        var problem = Check(UserAssetKind.Fpga, "{\n  \"model\": \"iCE40\",\n  oops\n}");
        Assert.True(problem?.Failure == AssetImportFailure.NotJson,
            $"expected NotJson; got {(problem is null ? "accepted" : $"{problem.Failure} «{problem.Detail}»")}");
        Assert.True(problem!.Line == 3, $"the JSON breaks at «oops», line 3 counting from 1; got line {problem.Line} («{problem.Detail}»)");
        Assert.True(problem.Position >= 1, $"the position counts from 1; got {problem.Position}");
        Assert.False(string.IsNullOrWhiteSpace(problem.Detail), "the parser's reason must be kept for the message");
        Assert.DoesNotContain("LineNumber", problem.Detail!);
    }

    [Theory]
    [InlineData("{ \"name\": \"x\" }", "an object without \"model\"")]
    [InlineData("[ { \"model\": \"x\" } ]", "an array, even if it holds a model")]
    public void An_FPGA_file_needs_an_object_with_a_model(string json, string what)
    {
        var problem = Check(UserAssetKind.Fpga, json);
        Assert.True(problem?.Failure == AssetImportFailure.NoModel,
            $"{what}: expected NoModel; got {(problem is null ? "accepted" : problem.Failure.ToString())}");
    }

    [Fact]
    public void A_good_FPGA_file_is_accepted_also_with_a_byte_order_mark()
    {
        var plain = Check(UserAssetKind.Fpga, "{ \"model\": \"iCE40HX1K\" }");
        var withBom = Check(UserAssetKind.Fpga, "{ \"model\": \"iCE40HX1K\" }", bom: true);
        Assert.True(plain is null, $"a JSON object with a model must be accepted; got {plain?.Failure} «{plain?.Detail}»");
        Assert.True(withBom is null, $"editors on Windows write a UTF-8 byte-order mark; got {withBom?.Failure} «{withBom?.Detail}»");
    }

    [Fact]
    public void A_language_file_needs_an_object_of_keys()
    {
        var array = Check(UserAssetKind.Language, "[ \"hola\" ]");
        Assert.True(array?.Failure == AssetImportFailure.NotAnObject,
            $"an array is not a language; expected NotAnObject, got {(array is null ? "accepted" : array.Failure.ToString())}");
        var good = Check(UserAssetKind.Language, "{ \"COMMON_SAVE\": \"Guardar\" }");
        Assert.True(good is null, $"an object of key/text pairs must be accepted; got {good?.Failure} «{good?.Detail}»");
    }

    [Fact]
    public void A_library_must_declare_a_VHDL_unit()
    {
        var notes = Check(UserAssetKind.Library, "just some notes, no VHDL here");
        Assert.True(notes?.Failure == AssetImportFailure.NoVhdlDeclaration,
            $"text without a declaration is not a library; expected NoVhdlDeclaration, got {(notes is null ? "accepted" : notes.Failure.ToString())}");
        var package = Check(UserAssetKind.Library, "library ieee;\npackage util_pkg is\nend package;");
        Assert.True(package is null, $"a file that declares a package must be accepted; got {package?.Failure}");
    }
}
