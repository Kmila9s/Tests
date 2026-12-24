#pragma warning disable KMILA_IR_PRELIMINARY // v3.3.3 N3: this test exists to use the core's preliminary API to build IR
using Interpreter.Engine;
using Interpreter.Engine.Models;
using Interpreter.Ir;
using Interpreter.Ir.Expressions;
using Interpreter.Ir.Statements;

namespace Kmila.Shared.Tests.Ir;

/// <summary>
/// v3.3.3 N2/N3: a design of «tl» (<see cref="Tl"/>), a language that is not VHDL, built by hand with the core's public API
/// only (this project has no access to the core's internals) and run by the engine. The expected VCDs and messages are
/// written by hand from tl's rules, line by line: what a second front-end gets from the core is exactly what it asked for.
/// </summary>
public sealed class NeutralIrTests
{
    private sealed record Run(string Vcd, IReadOnlyList<string> Messages);

    // Runs design for durationFs (the declared values at the start) and returns its VCD without the $date block (the
    // wall clock) and the messages as GHDL writes them, in the file "tl.tl".
    private static async Task<Run> Simulate(IrDesign design, ulong durationFs)
    {
        var messages = new List<string>();
        using var runner = new SimulationRunner();
        runner.OnReport += messages.Add;
        await runner.RunAsync(new SimulationConfig { Design = design, DurationFs = durationFs, SourceName = "tl.tl" });
        Assert.True(runner.Failure is null && runner.Error is null,
            $"the tl design \"{design.Name}\" did not run: {runner.Error ?? runner.Failure?.ToString()}");
        string vcd = runner.Engine!.History.ExportToVcd(design.Name).Replace("\r\n", "\n", StringComparison.Ordinal);
        int afterDate = vcd.IndexOf("$version", StringComparison.Ordinal);
        Assert.True(vcd.StartsWith("$date\n", StringComparison.Ordinal) && afterDate > 0, $"the VCD does not start with its $date block:\n{vcd}");
        return new Run(vcd[afterDate..], messages);
    }

    private static void SameText(string expected, string actual, string what)
    {
        if (expected == actual) return;
        var e = expected.Split('\n');
        var a = actual.Split('\n');
        int line = 0;
        while (line < e.Length && line < a.Length && e[line] == a[line]) line++;
        Assert.Fail($"{what}: first difference at line {line + 1}: expected \"{(line < e.Length ? e[line] : "<end>")}\", " +
                    $"got \"{(line < a.Length ? a[line] : "<end>")}\"\n--- expected ---\n{expected}\n--- got ---\n{actual}");
    }

    /// <summary>
    /// N2.a: a clock by delays (<c>clk &lt;= 0; wait for 5 ns; clk &lt;= 1; wait for 5 ns;</c>, the process starting again
    /// at the top) and a process that reports once and waits for ever. clk starts at tl's unknown state (X: tl has no U),
    /// written x; the time scale is 1 ps.
    /// </summary>
    [Fact]
    public async Task A_clock_by_delays_and_a_report()
    {
        var runtime = Tl.NewRuntime();
        var clk = Tl.Signal("clk", 0);
        var design = new IrDesign
        {
            Name = "tl_clock", Language = "tl", Logic = Tl.Logic.Instance, Runtime = runtime, Ports = [], Signals = [clk],
            Processes =
            [
                Tl.Process("clock", 3,
                    IrAssign.Simple(new IrSignalTarget(clk), Tl.Expr("0", 4, Tl.Const("0")), variable: false, 4),
                    IrWait.ForTime(5_000_000, 5),
                    IrAssign.Simple(new IrSignalTarget(clk), Tl.Expr("1", 6, Tl.Const("1")), variable: false, 6),
                    IrWait.ForTime(5_000_000, 7)),
                Tl.Process("hello", 9,
                    Tl.Report("tl runs on the core", 10),
                    IrWait.Indefinite(11)),
            ],
        };

        var run = await Simulate(design, durationFs: 20_000_000);

        SameText("""
            $version
               Kmila
            $end
            $timescale
               1ps
            $end
            $scope module tl_clock $end
            $var reg 1 ! clk $end
            $upscope $end
            $enddefinitions $end
            $dumpvars
            0!
            $end
            #5000
            1!
            #10000
            0!
            #15000
            1!
            #20000
            0!

            """, run.Vcd, "the VCD of the tl clock");
        Assert.True(run.Messages is ["tl.tl:10:@0ms:(note): tl runs on the core"],
            $"the report of the tl design: expected [\"tl.tl:10:@0ms:(note): tl runs on the core\"], got [{string.Join(", ", run.Messages.Select(m => $"\"{m}\""))}]");
    }

    /// <summary>
    /// N2.b: <c>y</c> has two drivers, resolved by tl's wired-AND (not std_logic's): at 0 one drives 1 and the other 0 (0,
    /// where std_logic gives X), at 5 ns both 1 (1), at 10 ns X and 1 (X), at 20 ns Z and 1 (1). A third process samples
    /// every 5 ns <c>w &lt;= y and 1</c> and <c>e &lt;= y = 0</c>, reading y as it was before the instant's assignments.
    /// </summary>
    [Fact]
    public async Task Two_drivers_resolve_by_the_language_s_wired_AND()
    {
        var runtime = Tl.NewRuntime();
        IrSignal y = Tl.Signal("y", 0), w = Tl.Signal("w", 1), e = Tl.Signal("e", 2);
        IrAssign Drive(IrSignal s, string bits, int line) => IrAssign.Simple(new IrSignalTarget(s), Tl.Expr(bits, line, Tl.Const(bits)), false, line);
        var design = new IrDesign
        {
            Name = "tl_wired", Language = "tl", Logic = Tl.Logic.Instance, Runtime = runtime, Ports = [], Signals = [y, w, e],
            Processes =
            [
                Tl.Process("one", 3, Drive(y, "1", 4), IrWait.ForTime(10_000_000, 5), Drive(y, "X", 6), IrWait.ForTime(10_000_000, 7),
                    Drive(y, "Z", 8), IrWait.Indefinite(9)),
                Tl.Process("other", 11, Drive(y, "0", 12), IrWait.ForTime(5_000_000, 13), Drive(y, "1", 14), IrWait.Indefinite(15)),
                Tl.Process("sample", 17,
                    IrAssign.Simple(new IrSignalTarget(w), Tl.Binary("y and 1", 18, Tl.And.Instance, Tl.Read(y), Tl.Const("1")), false, 18),
                    IrAssign.Simple(new IrSignalTarget(e), Tl.Binary("y = 0", 19, Tl.Eq.Instance, Tl.Read(y), Tl.Const("0")), false, 19),
                    IrWait.ForTime(5_000_000, 20)),
            ],
        };

        var run = await Simulate(design, durationFs: 20_000_000);

        SameText("""
            $version
               Kmila
            $end
            $timescale
               1ps
            $end
            $scope module tl_wired $end
            $var reg 1 ! y $end
            $var reg 1 " w $end
            $var reg 1 # e $end
            $upscope $end
            $enddefinitions $end
            $dumpvars
            0!
            x"
            x#
            $end
            #5000
            1!
            0"
            1#
            #10000
            x!
            1"
            0#
            #15000
            x"
            x#
            #20000
            1!

            """, run.Vcd, "the VCD of y resolved by wired-AND");
    }

    /// <summary>
    /// N2.c: a 4-bit counter on tl's rising edge (<c>wait until rising(clk); cnt &lt;= cnt + 0001;</c>) and a process that
    /// waits on cnt (<c>wait on cnt; three &lt;= cnt = 0011;</c>). The clock starts at X and its first assignment is 1: X→1
    /// is a rising edge in tl (not in IEEE 1164), so the counter counts at 0 already. Edges at 0, 10, 20 and 30 ns.
    /// </summary>
    [Fact]
    public async Task A_counter_on_the_language_s_own_edge()
    {
        var runtime = Tl.NewRuntime();
        IrSignal clk = Tl.Signal("clk", 0), cnt = Tl.Signal("cnt", 1, width: 4, initial: "0000"), three = Tl.Signal("three", 2);
        var design = new IrDesign
        {
            Name = "tl_counter", Language = "tl", Logic = Tl.Logic.Instance, Runtime = runtime, Ports = [], Signals = [clk, cnt, three],
            Processes =
            [
                Tl.Process("clock", 3,
                    IrAssign.Simple(new IrSignalTarget(clk), Tl.Expr("1", 4, Tl.Const("1")), false, 4),
                    IrWait.ForTime(5_000_000, 5),
                    IrAssign.Simple(new IrSignalTarget(clk), Tl.Expr("0", 6, Tl.Const("0")), false, 6),
                    IrWait.ForTime(5_000_000, 7)),
                Tl.Process("count", 9,
                    IrWait.UntilTrue(Tl.Rising(clk, 10), 10),
                    IrAssign.Simple(new IrSignalTarget(cnt), Tl.Binary("cnt + 0001", 11, Tl.Add.Instance, Tl.Read(cnt), Tl.Const("0001")), false, 11)),
                Tl.Process("watch", 13,
                    IrWait.OnAny([cnt], 14),
                    IrAssign.Simple(new IrSignalTarget(three), Tl.Binary("cnt = 0011", 15, Tl.Eq.Instance, Tl.Read(cnt), Tl.Const("0011")), false, 15)),
            ],
        };

        var run = await Simulate(design, durationFs: 30_000_000);

        SameText("""
            $version
               Kmila
            $end
            $timescale
               1ps
            $end
            $scope module tl_counter $end
            $var reg 1 ! clk $end
            $var reg 4 " cnt[3:0] $end
            $var reg 1 # three $end
            $upscope $end
            $enddefinitions $end
            $dumpvars
            1!
            b0001 "
            0#
            $end
            #5000
            0!
            #10000
            1!
            b0010 "
            #15000
            0!
            #20000
            1!
            b0011 "
            1#
            #25000
            0!
            #30000
            1!
            b0100 "
            0#

            """, run.Vcd, "the VCD of the counter on tl's edge");
    }

    /// <summary>
    /// N2.d: on every change of a 4-bit counter, a for loop computes its parity in a variable
    /// (<c>p := 0; for i in 0 to 3 loop p := p xor cnt[i]; end loop; par &lt;= p;</c>) and a case tells powers of two
    /// (<c>case cnt is when 0001 | 0010 | 0100 | 1000 =&gt; pow &lt;= 1; when others =&gt; pow &lt;= 0;</c>). The counter takes
    /// 0001, 0010, 0011 and 0100 at 0, 10, 20 and 30 ns (as in the previous test).
    /// </summary>
    [Fact]
    public async Task A_for_loop_and_a_case_over_a_counter()
    {
        var runtime = Tl.NewRuntime();
        IrSignal clk = Tl.Signal("clk", 0), cnt = Tl.Signal("cnt", 1, width: 4, initial: "0000"), par = Tl.Signal("par", 2), pow = Tl.Signal("pow", 3);
        IrSignal p = Tl.Variable("p"), i = Tl.LoopParameter("i");
        IrAssign Bit(IrSignal s, string bit, int line) => IrAssign.Simple(new IrSignalTarget(s), Tl.Expr(bit, line, Tl.Const(bit)), false, line);
        var design = new IrDesign
        {
            Name = "tl_loop_case", Language = "tl", Logic = Tl.Logic.Instance, Runtime = runtime, Ports = [], Signals = [clk, cnt, par, pow],
            Processes =
            [
                Tl.Process("clock", 3, Bit(clk, "1", 4), IrWait.ForTime(5_000_000, 5), Bit(clk, "0", 6), IrWait.ForTime(5_000_000, 7)),
                Tl.Process("count", 9,
                    IrWait.UntilTrue(Tl.Rising(clk, 10), 10),
                    IrAssign.Simple(new IrSignalTarget(cnt), Tl.Binary("cnt + 0001", 11, Tl.Add.Instance, Tl.Read(cnt), Tl.Const("0001")), false, 11)),
                Tl.Process("derive", 13, [p],
                    IrWait.OnAny([cnt], 14),
                    IrAssign.Simple(new IrSignalTarget(p), Tl.Expr("0", 15, Tl.Const("0")), variable: true, 15),
                    IrLoop.For(i, Tl.Expr("0", 16, Tl.Integer(0)), Tl.Expr("3", 16, Tl.Integer(3)), ascending: true,
                    [
                        IrAssign.Simple(new IrSignalTarget(p),
                            IrExpr.Compile("p xor cnt[i]", 17, self => new IrEvalBinary(Tl.Xor.Instance, Tl.Read(p),
                                new IrEvalBinary(Tl.Index.Instance, Tl.Read(cnt), Tl.ReadInteger(i), self), self)),
                            variable: true, 17),
                    ], 16),
                    IrAssign.Simple(new IrSignalTarget(par), Tl.Expr("p", 19, Tl.Read(p)), false, 19),
                    IrCase.Of(Tl.Expr("cnt", 20, Tl.Read(cnt)),
                    [
                        new IrCaseArm([.. new[] { "0001", "0010", "0100", "1000" }.Select(b => IrValue.Vector(LogicVector.Parse(b)))], false, 21,
                            [Bit(pow, "1", 21)]),
                        new IrCaseArm([], IsOthers: true, 22, [Bit(pow, "0", 22)]),
                    ], 20)),
            ],
        };

        var run = await Simulate(design, durationFs: 30_000_000);

        SameText("""
            $version
               Kmila
            $end
            $timescale
               1ps
            $end
            $scope module tl_loop_case $end
            $var reg 1 ! clk $end
            $var reg 4 " cnt[3:0] $end
            $var reg 1 # par $end
            $var reg 1 $ pow $end
            $upscope $end
            $enddefinitions $end
            $dumpvars
            1!
            b0001 "
            1#
            1$
            $end
            #5000
            0!
            #10000
            1!
            b0010 "
            #15000
            0!
            #20000
            1!
            b0011 "
            0#
            0$
            #25000
            0!
            #30000
            1!
            b0100 "
            1#
            1$

            """, run.Vcd, "the VCD of the parity loop and the power-of-two case");
    }

    /// <summary>
    /// N2.e: functions with locals, a loop and return, one recursive. On every change of the counter,
    /// <c>par &lt;= parity(cnt)</c> (local p := 0; for i in 0 to 3 loop p := p xor v[i]; end loop; return p) and
    /// <c>rpar &lt;= rparity(cnt, 3)</c> (if k = 0 then return v[0]; else return rparity(v, k - 1) xor v[k]; end if — k is
    /// read after the recursive call returns: if the calls shared their cells it would read 0 there and give v[0] xor v[0]...). Both give the parity of
    /// cnt: 1, 1, 0, 1 for 0001, 0010, 0011, 0100.
    /// </summary>
    [Fact]
    public async Task Functions_with_a_local_a_loop_and_recursion()
    {
        var runtime = Tl.NewRuntime();
        IrSignal clk = Tl.Signal("clk", 0), cnt = Tl.Signal("cnt", 1, width: 4, initial: "0000"), par = Tl.Signal("par", 2), rpar = Tl.Signal("rpar", 3);

        IrSignal v = Tl.Formal("v", 4), p = Tl.Variable("p"), i = Tl.LoopParameter("i");
        var parity = new IrRoutine("parity", isFunction: true, [new IrFormal(v, IrPortMode.In)], [new IrLocal(p, Tl.Expr("0", 31, Tl.Const("0")))], 30);
        parity.Body =
        [
            IrLoop.For(i, Tl.Expr("0", 32, Tl.Integer(0)), Tl.Expr("3", 32, Tl.Integer(3)), ascending: true,
            [
                IrAssign.Simple(new IrSignalTarget(p),
                    IrExpr.Compile("p xor v[i]", 33, self => new IrEvalBinary(Tl.Xor.Instance, Tl.Read(p),
                        new IrEvalBinary(Tl.Index.Instance, Tl.Read(v), Tl.ReadInteger(i), self), self)), variable: true, 33),
            ], 32),
            IrReturn.Of(Tl.Expr("p", 35, Tl.Read(p)), 35),
        ];

        IrSignal rv = Tl.Formal("v", 4), k = Tl.IntegerFormal("k");
        var rparity = new IrRoutine("rparity", isFunction: true, [new IrFormal(rv, IrPortMode.In), new IrFormal(k, IrPortMode.In)], [], 40);
        rparity.Body =
        [
            new IrIf
            {
                SourceLine = 41,
                Branches =
                [
                    new IrBranch(Tl.Binary("k = 0", 41, Tl.Eq.Instance, Tl.ReadInteger(k), Tl.Integer(0)), false, 41,
                        [IrReturn.Of(IrExpr.Compile("v[0]", 42, self => new IrEvalBinary(Tl.Index.Instance, Tl.Read(rv), Tl.Integer(0), self)), 42)]),
                    new IrBranch(null, true, 43,
                    [
                        IrReturn.Of(IrExpr.Compile("rparity(v, k - 1) xor v[k]", 44, self => new IrEvalBinary(Tl.Xor.Instance,
                            new IrEvalOperand(new IrRoutineCall(rparity, [Tl.Read(rv), new IrEvalBinary(Tl.Sub.Instance, Tl.ReadInteger(k), Tl.Integer(1), self)], Tl.Bit, 44)),
                            new IrEvalBinary(Tl.Index.Instance, Tl.Read(rv), Tl.ReadInteger(k), self),
                            self)), 44),
                    ]),
                ],
            },
        ];

        IrAssign Bit(IrSignal s, string bit, int line) => IrAssign.Simple(new IrSignalTarget(s), Tl.Expr(bit, line, Tl.Const(bit)), false, line);
        var design = new IrDesign
        {
            Name = "tl_functions", Language = "tl", Logic = Tl.Logic.Instance, Runtime = runtime, Ports = [], Signals = [clk, cnt, par, rpar],
            Processes =
            [
                Tl.Process("clock", 3, Bit(clk, "1", 4), IrWait.ForTime(5_000_000, 5), Bit(clk, "0", 6), IrWait.ForTime(5_000_000, 7)),
                Tl.Process("count", 9,
                    IrWait.UntilTrue(Tl.Rising(clk, 10), 10),
                    IrAssign.Simple(new IrSignalTarget(cnt), Tl.Binary("cnt + 0001", 11, Tl.Add.Instance, Tl.Read(cnt), Tl.Const("0001")), false, 11)),
                Tl.Process("derive", 13,
                    IrWait.OnAny([cnt], 14),
                    IrAssign.Simple(new IrSignalTarget(par), Tl.Expr("parity(cnt)", 15, new IrEvalOperand(new IrRoutineCall(parity, [Tl.Read(cnt)], Tl.Bit, 15))), false, 15),
                    IrAssign.Simple(new IrSignalTarget(rpar), Tl.Expr("rparity(cnt, 3)", 16,
                        new IrEvalOperand(new IrRoutineCall(rparity, [Tl.Read(cnt), Tl.Integer(3)], Tl.Bit, 16))), false, 16)),
            ],
        };

        var run = await Simulate(design, durationFs: 30_000_000);

        SameText("""
            $version
               Kmila
            $end
            $timescale
               1ps
            $end
            $scope module tl_functions $end
            $var reg 1 ! clk $end
            $var reg 4 " cnt[3:0] $end
            $var reg 1 # par $end
            $var reg 1 $ rpar $end
            $upscope $end
            $enddefinitions $end
            $dumpvars
            1!
            b0001 "
            1#
            1$
            $end
            #5000
            0!
            #10000
            1!
            b0010 "
            #15000
            0!
            #20000
            1!
            b0011 "
            0#
            0$
            #25000
            0!
            #30000
            1!
            b0100 "
            1#
            1$

            """, run.Vcd, "the VCD of the parity functions");
    }

    /// <summary>
    /// N2.f: procedures with out, inout and a signal assignment. On every change of the counter:
    /// <c>halves(cnt, h, l)</c> (out: h := v[3] xor v[2]; l := v[1] xor v[0]), <c>t := h; toggle(t)</c> (inout: b := b xor 1),
    /// <c>hi &lt;= h; lo &lt;= l; nh &lt;= t;</c> and <c>mark(l)</c>, whose body assigns the signal flag (driven by the calling
    /// process). For 0001, 0010, 0011, 0100: hi 0 0 0 1, lo 1 1 0 0, nh 1 1 1 0, flag = lo.
    /// </summary>
    [Fact]
    public async Task Procedures_copy_out_and_drive_signals()
    {
        var runtime = Tl.NewRuntime();
        IrSignal clk = Tl.Signal("clk", 0), cnt = Tl.Signal("cnt", 1, width: 4, initial: "0000"),
            hi = Tl.Signal("hi", 2), lo = Tl.Signal("lo", 3), nh = Tl.Signal("nh", 4), flag = Tl.Signal("flag", 5);
        IrSignal h = Tl.Variable("h"), l = Tl.Variable("l"), t = Tl.Variable("t");
        IrEval Bit(IrSignal v, int i, IrExpr self) => new IrEvalBinary(Tl.Index.Instance, Tl.Read(v), Tl.Integer(i), self);

        IrSignal v = Tl.Formal("v", 4), oh = Tl.Formal("hi"), ol = Tl.Formal("lo");
        var halves = new IrRoutine("halves", isFunction: false,
            [new IrFormal(v, IrPortMode.In), new IrFormal(oh, IrPortMode.Out), new IrFormal(ol, IrPortMode.Out)], [], 30)
        {
            Body =
            [
                IrAssign.Simple(new IrSignalTarget(oh), IrExpr.Compile("v[3] xor v[2]", 31, self => new IrEvalBinary(Tl.Xor.Instance, Bit(v, 3, self), Bit(v, 2, self), self)), true, 31),
                IrAssign.Simple(new IrSignalTarget(ol), IrExpr.Compile("v[1] xor v[0]", 32, self => new IrEvalBinary(Tl.Xor.Instance, Bit(v, 1, self), Bit(v, 0, self), self)), true, 32),
            ],
        };
        IrSignal b = Tl.Formal("b");
        var toggle = new IrRoutine("toggle", isFunction: false, [new IrFormal(b, IrPortMode.InOut)], [], 35)
        {
            Body = [IrAssign.Simple(new IrSignalTarget(b), Tl.Binary("b xor 1", 36, Tl.Xor.Instance, Tl.Read(b), Tl.Const("1")), true, 36)],
        };
        IrSignal m = Tl.Formal("m");
        var mark = new IrRoutine("mark", isFunction: false, [new IrFormal(m, IrPortMode.In)], [], 38)
        {
            Body = [IrAssign.Simple(new IrSignalTarget(flag), Tl.Expr("m", 39, Tl.Read(m)), false, 39)],
        };

        IrAssign Drive(IrSignal s, string bit, int line) => IrAssign.Simple(new IrSignalTarget(s), Tl.Expr(bit, line, Tl.Const(bit)), false, line);
        var design = new IrDesign
        {
            Name = "tl_procedures", Language = "tl", Logic = Tl.Logic.Instance, Runtime = runtime, Ports = [], Signals = [clk, cnt, hi, lo, nh, flag],
            Processes =
            [
                Tl.Process("clock", 3, Drive(clk, "1", 4), IrWait.ForTime(5_000_000, 5), Drive(clk, "0", 6), IrWait.ForTime(5_000_000, 7)),
                Tl.Process("count", 9,
                    IrWait.UntilTrue(Tl.Rising(clk, 10), 10),
                    IrAssign.Simple(new IrSignalTarget(cnt), Tl.Binary("cnt + 0001", 11, Tl.Add.Instance, Tl.Read(cnt), Tl.Const("0001")), false, 11)),
                Tl.Process("derive", 13, [h, l, t],
                    IrWait.OnAny([cnt], 14),
                    IrCall.Of(halves, [new IrIn(Tl.Expr("cnt", 15, Tl.Read(cnt))), new IrOut(h), new IrOut(l)], 15),
                    IrAssign.Simple(new IrSignalTarget(t), Tl.Expr("h", 16, Tl.Read(h)), true, 16),
                    IrCall.Of(toggle, [new IrInOut(t)], 17),
                    IrAssign.Simple(new IrSignalTarget(hi), Tl.Expr("h", 18, Tl.Read(h)), false, 18),
                    IrAssign.Simple(new IrSignalTarget(lo), Tl.Expr("l", 19, Tl.Read(l)), false, 19),
                    IrAssign.Simple(new IrSignalTarget(nh), Tl.Expr("t", 20, Tl.Read(t)), false, 20),
                    IrCall.Of(mark, [new IrIn(Tl.Expr("l", 21, Tl.Read(l)))], 21)),
            ],
        };

        var run = await Simulate(design, durationFs: 30_000_000);

        SameText("""
            $version
               Kmila
            $end
            $timescale
               1ps
            $end
            $scope module tl_procedures $end
            $var reg 1 ! clk $end
            $var reg 4 " cnt[3:0] $end
            $var reg 1 # hi $end
            $var reg 1 $ lo $end
            $var reg 1 % nh $end
            $var reg 1 & flag $end
            $upscope $end
            $enddefinitions $end
            $dumpvars
            1!
            b0001 "
            0#
            1$
            1%
            1&
            $end
            #5000
            0!
            #10000
            1!
            b0010 "
            #15000
            0!
            #20000
            1!
            b0011 "
            0$
            0&
            #25000
            0!
            #30000
            1!
            b0100 "
            1#
            0%

            """, run.Vcd, "the VCD of the procedures");
    }

    /// <summary>Built wrong, the core's API says what and where: an out formal given a signal (the core copies out to variables only, for now).</summary>
    [Fact]
    public void An_out_argument_that_is_a_signal_is_refused_with_its_place()
    {
        IrSignal y = Tl.Signal("y", 0), o = Tl.Formal("o");
        var set = new IrRoutine("set", isFunction: false, [new IrFormal(o, IrPortMode.Out)], [], 7);
        var e = Assert.Throws<ArgumentException>(() => IrCall.Of(set, [new IrOut(y)], 12));
        Assert.True(e.Message.Contains("argument 1 of the call to \"set\" at line 12 gives the signal \"y\" to the Out formal \"o\"", StringComparison.Ordinal)
                    && e.Message.Contains("v3.3.4", StringComparison.Ordinal),
            $"the refusal of a signal given to an out formal should name the call, its line, the signal, the formal and when it comes; got: {e.Message}");
    }

    /// <summary>A call with the wrong count of arguments names the routine, the call's line and both counts.</summary>
    [Fact]
    public void A_call_with_the_wrong_count_of_arguments_is_refused()
    {
        var f = new IrRoutine("f", isFunction: true, [new IrFormal(Tl.Formal("a"), IrPortMode.In)], [], 3);
        var e = Assert.Throws<ArgumentException>(() => new IrRoutineCall(f, [], Tl.Bit, 9));
        Assert.True(e.Message.StartsWith("the call to \"f\" at line 9 has 0 argument(s); \"f\" (line 3) has 1 formal(s)", StringComparison.Ordinal),
            $"the refusal of a call with the wrong count should name the routine, the lines and both counts; got: {e.Message}");
    }

    /// <summary>
    /// Describing an expression built with IrExpr.Compile (as synthesis and the flow diagrams do) is not there yet: it fails
    /// saying which expression, where, and when it comes, not with a null or a crash.
    /// </summary>
    [Fact]
    public void Describing_a_built_expression_says_it_comes_with_the_second_language()
    {
        var runtime = Tl.NewRuntime();
        IrSignal i = Tl.LoopParameter("i");
        var loop = IrLoop.For(i, Tl.Expr("0", 5, Tl.Integer(0)), Tl.Expr("3", 5, Tl.Integer(3)), ascending: true, [], 5);
        var design = runtime.Seal(new IrDesign
        {
            Name = "tl_describe", Language = "tl", Logic = Tl.Logic.Instance, Runtime = runtime, Ports = [], Signals = [],
            Processes = [Tl.Process("p", 4, loop, IrWait.Indefinite(6))],
        });
        var e = Assert.Throws<NotSupportedException>(() => loop.First);
        Assert.True(e.Message == "the expression \"0\" (line 5) was built with IrExpr.Compile: describing it (synthesis, resources, flow diagrams) comes with the second language in v3.3.4",
            $"describing a built expression of the design \"{design.Name}\" should name it, its line and when it comes; got: {e.Message}");
    }
}
