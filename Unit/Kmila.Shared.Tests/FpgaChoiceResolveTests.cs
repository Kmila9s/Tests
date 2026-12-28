using Kmila.Shared.Services.Ui;

namespace Kmila.Shared.Tests;

/// <summary>
/// P14 (rule 36): the FPGA saved in the settings is an absolute path. When the app or the data folder moves
/// (another install, another version, <c>KMILA_DATA_DIR</c>) the same board is found by its file name, and the
/// saved setting is not rewritten.
/// </summary>
public class FpgaChoiceResolveTests
{
    private static readonly FpgaOption[] Boards =
    [
        new("/Apps/Kmila 3.3/wwwroot/Devices/EP4CE15.json", "EP4CE15", "Intel", "Cyclone IV E"),
        new("/Apps/Kmila 3.3/wwwroot/Devices/iCE40HX8K.json", "iCE40HX8K", "Lattice", "iCE40"),
        new("/data/KmilaData/UserAssets/Devices/MyBoard.json", "MyBoard", null, null),
    ];

    private static string Describe((FpgaOption? Option, string? Reason) r) => $"option {r.Option?.Path ?? "null"}, reason «{r.Reason ?? "null"}»";

    [Theory]
    [InlineData("/Apps/Kmila 3.3/wwwroot/Devices/EP4CE15.json", "/Apps/Kmila 3.3/wwwroot/Devices/EP4CE15.json")]
    [InlineData("/apps/kmila 3.3/WWWROOT/Devices/ep4ce15.json", "/Apps/Kmila 3.3/wwwroot/Devices/EP4CE15.json")]
    [InlineData("/Users/me/Kmila/App/Kmila/Kmila.Web/../Kmila.Shared/wwwroot/Devices/EP4CE15.json", "/Apps/Kmila 3.3/wwwroot/Devices/EP4CE15.json")]
    [InlineData(@"C:\Program Files\Kmila\wwwroot\Devices\iCE40HX8K.json", "/Apps/Kmila 3.3/wwwroot/Devices/iCE40HX8K.json")]
    [InlineData("/Users/me/Library/Application Support/KmilaData/UserAssets/Devices/MyBoard.json", "/data/KmilaData/UserAssets/Devices/MyBoard.json")]
    public void The_saved_board_is_found_where_it_is_now(string saved, string expected)
    {
        var r = FpgaChoice.Resolve(Boards, saved);
        Assert.True(r.Option?.Path == expected && r.Reason is null, $"saved «{saved}» should resolve to «{expected}»; got {Describe(r)}");
    }

    [Fact]
    public void A_board_that_is_gone_says_which_file_it_looked_for()
    {
        var r = FpgaChoice.Resolve(Boards, "/old/Devices/XC7A35T.json");
        Assert.True(r.Option is null && r.Reason?.Contains("XC7A35T.json", StringComparison.Ordinal) == true && r.Reason.Contains('3'),
            $"no board should be picked and the reason should name the file and the boards looked at; got {Describe(r)}");
    }

    [Fact]
    public void Two_boards_with_the_same_file_are_not_guessed()
    {
        FpgaOption[] boards = [.. Boards, new("/data/KmilaData/UserAssets/Devices/EP4CE15.json", "EP4CE15", "Intel", "Cyclone IV E")];
        var r = FpgaChoice.Resolve(boards, "/moved/Devices/EP4CE15.json");
        Assert.True(r.Option is null && r.Reason?.Contains("/Apps/Kmila 3.3/wwwroot/Devices/EP4CE15.json", StringComparison.Ordinal) == true
                && r.Reason.Contains("/data/KmilaData/UserAssets/Devices/EP4CE15.json", StringComparison.Ordinal),
            $"two boards with the same file should leave none picked and list both; got {Describe(r)}");
    }
}
