using System.Text.Json;
using Kmila.Shared.Models;

namespace Kmila.Shared.Tests;

/// <summary>
/// Rule 36 (2026-12-12): a run saved now is read by the versions that know only <c>TimeNs</c> (before UI2-B4),
/// and this version reads every run saved before. <c>TimeFs</c> wins over <c>TimeNs</c> in any order.
/// </summary>
public class WaveformJsonCompatTests
{
    private const long FsPerNs = Interpreter.Vhdl.Models.PhysicalTime.FsPerNs;
    private const long FsPerPs = Interpreter.Vhdl.Models.PhysicalTime.FsPerPs;

    /// <summary>The transition as a version before UI2-B4 declared it (TimeNs only).</summary>
    private sealed record OldTransition(long TimeNs, double? Value, string? Label, int SourceLine, string? Bits);
    private sealed record OldSignal(string Name, List<OldTransition> Transitions);
    private sealed record OldForm(ulong TotalFs, List<OldSignal> Signals);

    private static WaveformData Sample() => new()
    {
        TotalFs = 6 * (ulong)FsPerNs,
        Signals =
        [
            new WaveformSignal
            {
                Name = "q", DataType = "std_logic_vector", BitWidth = 4, PortType = "OUT",
                Transitions =
                [
                    WaveformTransition.AtFs(0, 0, "0", 3, "0000"),
                    WaveformTransition.AtFs(FsPerNs + 3 * FsPerPs, 5, "5", 7, "0101"),
                    WaveformTransition.AtFs(5 * FsPerNs, null, null, 0, "UUUU"),
                ],
            },
        ],
    };

    [Fact]
    public void A_version_that_reads_only_TimeNs_reads_a_run_saved_now_at_the_ns_that_holds_each_instant()
    {
        string json = Sample().ToJson();
        var old = JsonSerializer.Deserialize<OldForm>(json)
            ?? throw new Xunit.Sdk.XunitException($"the old reader read nothing from {json}");
        var times = old.Signals.Single().Transitions.Select(t => t.TimeNs).ToArray();
        Assert.True(times.SequenceEqual([0L, 1L, 5L]),
            $"an old reader should see the instants 0, 1.003 and 5 ns as 0, 1 and 5 ns; got [{string.Join(", ", times)}] from {json}");
        var labels = old.Signals.Single().Transitions.Select(t => t.Label ?? "null");
        Assert.True(labels.SequenceEqual(["0", "5", "null"]), $"the labels should come through; got [{string.Join(", ", labels)}] from {json}");
    }

    [Theory]
    [InlineData("""{"TimeFs":1003000,"TimeNs":1,"Value":1,"Label":"1","SourceLine":4,"Bits":"1"}""")]
    [InlineData("""{"TimeNs":1,"Value":1,"Label":"1","SourceLine":4,"Bits":"1","TimeFs":1003000}""")]
    [InlineData("""{"Bits":"1","TimeNs":1,"Unknown":{"x":[1,2]},"TimeFs":1003000,"SourceLine":4,"Label":"1","Value":1}""")]
    public void TimeFs_wins_over_TimeNs_in_any_order(string transition)
    {
        string json = $$"""{"TotalFs":2000000,"Signals":[{"Name":"q","DataType":"std_logic","BitWidth":1,"PortType":"OUT","Transitions":[{{transition}}]}]}""";
        var t = (WaveformData.FromJson(json) ?? throw new Xunit.Sdk.XunitException($"should read: {json}")).Signals.Single().Transitions.Single();
        Assert.True(t == WaveformTransition.AtFs(FsPerNs + 3 * FsPerPs, 1, "1", 4, "1"),
            $"TimeFs (1.003 ns) should win over TimeNs (1 ns) and the other fields should read; got {t} from {transition}");
    }

    [Fact]
    public void A_run_saved_now_comes_back_the_same()
    {
        var data = Sample();
        var back = WaveformData.FromJson(data.ToJson())?.Signals.Single().Transitions
            ?? throw new Xunit.Sdk.XunitException("the run should read back");
        Assert.True(back.SequenceEqual(data.Signals[0].Transitions),
            $"wrote [{string.Join("; ", data.Signals[0].Transitions)}], read [{string.Join("; ", back)}]");
    }

    [Fact]
    public void A_transition_that_is_not_an_object_says_what_it_found()
    {
        const string json = """{"TotalFs":1,"Signals":[{"Name":"q","Transitions":[42]}]}""";
        var ex = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<List<WaveformTransition>>("[42]"));
        Assert.True(ex.Message.Contains("JSON object", StringComparison.Ordinal) && ex.Message.Contains("Number", StringComparison.Ordinal),
            $"the error should say a transition is an object and what came instead; got «{ex.Message}»");
        Assert.True(WaveformData.FromJson(json) is null, $"a stored run with a broken transition reads as no waveform (its reason is logged): {json}");
    }
}
