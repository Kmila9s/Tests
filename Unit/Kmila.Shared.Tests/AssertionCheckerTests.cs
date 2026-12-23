using Kmila.CLI.Simulation;
using Kmila.CLI.Tui;

namespace Kmila.Shared.Tests;

/// <summary>
/// v3.3.3 M17: <c>kmila sim --assert cout@100ns=0x8</c> names a signal as the user writes it. Since v3.3.2 C the VCD names a
/// vector with its declared range (<c>cout[7:0]</c>) and a signal of an instance with its path, and the check said
/// <c>(no such signal)</c>. The dump below has the shape Kmila writes for <c>repros_ui/M17_assert_rango/counter.vhd</c>.
/// </summary>
public class AssertionCheckerTests
{
    private const string Dump = """
        $timescale 1 fs $end
        $scope module counter $end
        $var reg 1 ! clk $end
        $var reg 8 # cout[7:0] $end
        $var reg 8 $ cnt[7:0] $end
        $scope module u0 $end
        $var reg 1 % q $end
        $upscope $end
        $upscope $end
        $enddefinitions $end
        #0
        0!
        b00000000 #
        b00000000 $
        0%
        #100000000
        b00001000 #
        b00001000 $
        1%
        """;

    [Theory]
    [InlineData("cout@100ns=0x8")]        // the port by its name, as the user writes it
    [InlineData("cout[7:0]@100ns=0x8")]   // as the dump shows it
    [InlineData("cnt@100ns=8")]           // an internal signal of the module
    [InlineData("u0.q@100ns=1")]          // a signal of an instance, by its path
    [InlineData("q@100ns=1")]             // the same, by its leaf name (the only one so named)
    public void A_signal_is_found_by_its_name_path_or_shown_name(string token)
    {
        var result = AssertionChecker.Evaluate(WaveModel.FromVcd(Dump), [token]).Single();
        Assert.True(result.Passed, $"--assert {token} against the dump: expected PASS, got actual={result.Actual}");
    }

    [Fact]
    public void A_signal_the_dump_does_not_have_is_reported_as_missing()
    {
        var result = AssertionChecker.Evaluate(WaveModel.FromVcd(Dump), ["nope@1ns=0"]).Single();
        Assert.True(!result.Passed && result.Actual == "(no such signal)",
            $"--assert nope@1ns=0: expected FAIL with \"(no such signal)\", got passed={result.Passed}, actual={result.Actual}");
    }
}
