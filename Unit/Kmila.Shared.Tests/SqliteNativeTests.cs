using SQLite;

namespace Kmila.Shared.Tests;

/// <summary>
/// The SQLite that Kmila loads (the e_sqlite3 SQLitePCLRaw ships, lifted in Kmila.Shared.csproj) has the fix for
/// CVE-2025-6965 (GHSA-2m69-gcr7-jv3q, memory corruption in SQLite before 3.50.2). Guards against a package going back.
/// </summary>
public class SqliteNativeTests
{
    private static readonly Version Fixed = new(3, 50, 2);

    [Fact]
    public void The_SQLite_Kmila_loads_has_the_CVE_2025_6965_fix()
    {
        using var db = new SQLiteConnection(":memory:");
        string text = db.ExecuteScalar<string>("select sqlite_version()");
        Assert.True(Version.TryParse(text, out var version),
            $"sqlite_version() should read as major.minor.patch; got «{text}»");
        Assert.True(version >= Fixed,
            $"the SQLite Kmila loads is {version}; CVE-2025-6965 (GHSA-2m69-gcr7-jv3q) is fixed from {Fixed}. "
            + "Lift SQLitePCLRaw.lib.e_sqlite3 (and .android) in App/Kmila/Kmila.Shared/Kmila.Shared.csproj to a build "
            + "on SQLite ≥ 3.50.2 (2.1.12 or later).");
    }

    [Fact]
    public void The_SQLite_is_the_bundled_e_sqlite3_not_the_systems()
    {
        using var db = new SQLiteConnection(":memory:");
        string name = SQLitePCL.raw.GetNativeLibraryName();
        Assert.True(name == "e_sqlite3",
            $"outside iOS Kmila runs the e_sqlite3 it ships (its version is the one checked above); got «{name}». "
            + "If another provider loads, the version check measures a SQLite Kmila does not control.");
    }
}
