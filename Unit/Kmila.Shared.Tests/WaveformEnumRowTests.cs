using Kmila.Shared.Models;
using static Kmila.Shared.Tests.Engine.EngineHarness;

namespace Kmila.Shared.Tests;

/// <summary>
/// UI2-B3 (queue P3, user decision 2026-12-06): every enumeration is one kind of waveform row —
/// an "enum" lane labelled with its literal — whether it is a signal or a record field and
/// whatever its width. Before, a two-literal signal was a one-bit line (drawn "X"), a wider one
/// a vector ("0bRUN"), and a record field an integer.
/// </summary>
public class WaveformEnumRowTests
{
    private const string Design = """
        library ieee;
        use ieee.std_logic_1164.all;

        entity enum_rows is
        end entity;

        architecture sim of enum_rows is
          type two_t is (off_s, on_s);
          type four_t is (idle, run, wait_s, done);
          type rec_t is record
            mode : four_t;
            flag : std_logic;
          end record;
          signal two  : two_t  := off_s;
          signal four : four_t := idle;
          signal r    : rec_t  := (mode => idle, flag => '0');
        begin
          process
          begin
            wait for 10 ns;
            two  <= on_s;
            four <= run;
            r    <= (mode => wait_s, flag => '1');
            wait for 10 ns;
            four <= done;
            r    <= (mode => done, flag => '1');
            wait;
          end process;
        end architecture;
        """;

    private static readonly Lazy<Task<WaveformData>> Run = new(() => SimulateAsync(Design, "enum_rows"));

    private static async Task<WaveformSignal> Row(string name)
    {
        var wf = await Run.Value;
        return wf.Signals.SingleOrDefault(s => s.Name == name)
            ?? throw new Xunit.Sdk.XunitException($"no waveform row «{name}»; rows: {string.Join(", ", wf.Signals.Select(s => $"{s.Name}:{s.DataType}"))}");
    }

    [Theory]
    [InlineData("two", new[] { "off_s", "on_s" })]
    [InlineData("four", new[] { "idle", "run", "wait_s", "done" })]
    [InlineData("r.mode", new[] { "idle", "run", "wait_s", "done" })]
    public async Task An_enumeration_is_an_enum_lane_with_its_literals(string name, string[] literals)
    {
        var row = await Row(name);
        Assert.True(row.DataType == "enum",
            $"{name}: expected the waveform kind «enum»; got «{row.DataType}» (width {row.BitWidth})");
        Assert.False(row.HasBits, $"{name}: an enumeration has no bits to expand nor a width badge (width {row.BitWidth})");
        Assert.True(row.Literals is not null && row.Literals.SequenceEqual(literals),
            $"{name}: expected the literals [{string.Join(", ", literals)}]; got [{string.Join(", ", row.Literals ?? [])}]");
    }

    [Theory]
    [InlineData("two", 5, "off_s")]
    [InlineData("two", 15, "on_s")]
    [InlineData("four", 5, "idle")]
    [InlineData("four", 15, "run")]
    [InlineData("four", 25, "done")]
    [InlineData("r.mode", 15, "wait_s")]
    [InlineData("r.mode", 25, "done")]
    public async Task Each_value_reads_as_its_literal_as_written(string name, long ns, string literal)
    {
        var row = await Row(name);
        var t = row.ValueAtFs(WaveformData.EndOfNs(ns));
        Assert.True(t.Label == literal,
            $"{name} at {ns} ns: expected the label «{literal}» (the literal as declared, not upper-cased); got «{t.Label ?? "null"}»");
        Assert.True(t.Value is null,
            $"{name} at {ns} ns: an enumeration has no chart number (grading and the schematic colour keep reading it as before); got {t.Value}");
    }

    [Fact]
    public async Task The_saved_form_keeps_the_enum_lane_and_its_literals()
    {
        var wf = await Run.Value;
        var back = WaveformData.FromJson(wf.ToJson())
            ?? throw new Xunit.Sdk.XunitException("the waveform did not read back from its own JSON");
        var row = back.Signals.Single(s => s.Name == "four");
        Assert.True(row.DataType == "enum" && row.Literals is { Length: 4 } && row.ValueAtFs(WaveformData.EndOfNs(15)).Label == "run",
            $"after a save and load «four» should be an enum lane with 4 literals reading «run» at 15 ns; got {row.DataType}, " +
            $"literals [{string.Join(", ", row.Literals ?? [])}], label «{row.ValueAtFs(WaveformData.EndOfNs(15)).Label}»");
    }
}
