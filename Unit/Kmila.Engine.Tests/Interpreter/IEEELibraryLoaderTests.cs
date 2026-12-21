using Interpreter.Vhdl.Analysis;


namespace Interpreter.Tests;

/// <summary>
/// Regression coverage for <see cref="IEEELibraryLoader"/>. Verifies that
/// the loader populates <see cref="FunctionRegistry"/> with the canonical
/// IEEE function names — both via the .vhd stub files when available and
/// via the in-process fallback list when not — and that each load's
/// registry is its own, seeded with the IEEE names.
/// </summary>
public static class IEEELibraryLoaderTests
{
    /// <summary>Runs the suite. Returns 0 on full pass, otherwise the failed-test count.</summary>
    public static int RunAllTests()
    {
        int failed = 0;
        Console.WriteLine("=== IEEE Library Loader Tests ===");

        var tests = new (string Name, Func<bool> Run)[]
        {
            ("Loader is idempotent",                                Test_Idempotent),
            ("std_logic_1164 names are registered",                 Test_StdLogic1164Names),
            ("numeric_std names are registered",                    Test_NumericStdNames),
            ("PackageName is recorded on every IEEE entry",         Test_PackageNameTagged),
            ("A load's functions are its own; the IEEE seeds are in every load", Test_LoadsAreIsolated),
        };

        foreach (var (name, run) in tests)
        {
            try
            {
                bool ok = run();
                Console.WriteLine($"  [{(ok ? "PASS" : "FAIL")}] {name}");
                if (!ok) failed++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  [FAIL] {name} — exception: {ex.GetType().Name}: {ex.Message}");
                failed++;
            }
        }

        Console.WriteLine($"Results: {tests.Length - failed} passed, {failed} failed");
        return failed;
    }

    private static bool Test_Idempotent()
    {
        var design = new DesignContext();   // the load the library is seeded in (v3.2.7 C3)
        IEEELibraryLoader.Instance.EnsureLoaded(design);
        bool wasLoaded = IEEELibraryLoader.Instance.IsLoaded;
        IEEELibraryLoader.Instance.EnsureLoaded(design); // second call must be a no-op
        return wasLoaded && IEEELibraryLoader.Instance.IsLoaded;
    }

    private static bool Test_StdLogic1164Names()
    {
        var design = new DesignContext();   // the load the library is seeded in (v3.2.7 C3)
        IEEELibraryLoader.Instance.EnsureLoaded(design);
        string[] expected = { "rising_edge", "falling_edge", "to_x01", "is_x" };
        foreach (var n in expected)
            if (!design.Functions.IsKnown(n))
                return false;
        return true;
    }

    private static bool Test_NumericStdNames()
    {
        var design = new DesignContext();   // the load the library is seeded in (v3.2.7 C3)
        IEEELibraryLoader.Instance.EnsureLoaded(design);
        string[] expected =
        {
            "to_integer", "to_unsigned", "to_signed", "resize",
            "shift_left", "shift_right", "rotate_left", "rotate_right"
        };
        foreach (var n in expected)
            if (!design.Functions.IsKnown(n))
                return false;
        return true;
    }

    private static bool Test_PackageNameTagged()
    {
        var design = new DesignContext();   // the load the library is seeded in (v3.2.7 C3)
        IEEELibraryLoader.Instance.EnsureLoaded(design);
        var def = design.Functions.Get("rising_edge");
        if (def == null) return false;
        return !string.IsNullOrEmpty(def.PackageName);
    }

    private static bool Test_LoadsAreIsolated()
    {
        // Each load has its own registry seeded from the shared library (v3.2.7 C7b: no Clear between loads).
        var first = new DesignContext();
        var second = new DesignContext();
        IEEELibraryLoader.Instance.EnsureLoaded(first);
        IEEELibraryLoader.Instance.EnsureLoaded(second);
        first.Functions.Register(new Interpreter.Vhdl.Models.FunctionDefinition { Name = "user_func_xyz", PackageName = null });
        return first.Functions.IsKnown("user_func_xyz")
            && !second.Functions.IsKnown("user_func_xyz")
            && second.Functions.IsKnown("to_integer");
    }
}
