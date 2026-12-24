using System.Runtime.CompilerServices;
using Xunit;

namespace Kmila.Engine.Tests.Ir;

/// <summary>
/// v3.3.3 N3: NeutralIrTests (Kmila.Shared.Tests) proves that a language can build IR with the core's public API only.
/// That proof holds only while Kmila.Shared.Tests cannot see the core's internals: this guard fails if anyone "fixes" a
/// NeutralIrTests failure by opening them to it.
/// </summary>
public class NeutralIrGuardTests
{
    [Fact]
    public void Shared_tests_do_not_see_the_core_s_internals()
    {
        var core = typeof(Interpreter.Ir.IrDesign).Assembly;
        var friends = core.GetCustomAttributes(typeof(InternalsVisibleToAttribute), false)
            .Cast<InternalsVisibleToAttribute>().Select(a => a.AssemblyName).ToList();
        Assert.True(friends.Count > 0, $"{core.GetName().Name} declares no InternalsVisibleTo: the guard reads the wrong assembly");
        Assert.False(friends.Any(f => f.Split(',')[0].Trim() == "Kmila.Shared.Tests"),
            $"{core.GetName().Name} opens its internals to Kmila.Shared.Tests ([{string.Join(", ", friends)}]): NeutralIrTests must build IR " +
            "with the public API only (v3.3.3 N3); make what it needs public and preliminary instead");
    }
}
