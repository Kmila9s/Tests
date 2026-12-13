using Parser.Models;
using Parser.Services;
using Xunit;

namespace Parser.Tests;

/// <summary>
/// Tests for <see cref="UserTypeRegistry"/> and its integration with
/// <see cref="Constants.FindTypoSuggestion"/>. The host (Kmila) seeds the
/// registry from compiled-library <c>Type</c> symbols before the parser
/// runs; here we exercise the suggestion path directly.
/// </summary>
public class UserTypeRegistryTests
{
    // Each test has its own analysis' registry (v3.2.7 C3c1: one per ParserContext, passed explicitly).
    private readonly UserTypeRegistry _types = new ParserContext().Types;

    /// <summary>A misspelled user-defined type name yields the registered type as a suggestion.</summary>
    [Fact]
    public void FindTypoSuggestion_FallsBack_To_UserDefinedType()
    {
        _types.Register("coefficient_array_t");

        var suggestion = Constants.FindTypoSuggestion("coeficient_array_t", _types);

        Assert.Equal("coefficient_array_t", suggestion);
    }

    /// <summary>A canonical built-in wins over a user type when it is the closer match.</summary>
    [Fact]
    public void FindTypoSuggestion_PrefersCloserMatch_Across_BuiltinsAndUserTypes()
    {
        // "std_logoc" is distance 1 from "std_logic" (canonical) and farther
        // from any user-defined type — canonical wins.
        _types.Register("status_register_t");

        var suggestion = Constants.FindTypoSuggestion("std_logoc", _types);

        Assert.Equal("std_logic", suggestion);
    }

    /// <summary>An exact (case-insensitive) user-type match is not a typo and returns no suggestion.</summary>
    [Fact]
    public void FindTypoSuggestion_Returns_Null_For_Exact_UserType_Match()
    {
        _types.Register("coefficient_array_t");

        // Caller typed the exact name — that's not a typo, no suggestion.
        Assert.Null(Constants.FindTypoSuggestion("coefficient_array_t", _types));
        // Case-insensitive, same outcome.
        Assert.Null(Constants.FindTypoSuggestion("COEFFICIENT_ARRAY_T", _types));
    }

    /// <summary>A token unlike any built-in or user type returns no suggestion.</summary>
    [Fact]
    public void FindTypoSuggestion_Returns_Null_When_Too_Far_From_Both_Sets()
    {
        _types.Register("coefficient_array_t");

        // A token totally unlike any candidate type → not a typo, no suggestion.
        Assert.Null(Constants.FindTypoSuggestion("widget", _types));
    }

    /// <summary>
    /// Each analysis has its own registry: a type another analysis registered is not known here
    /// (v3.2.7 C7b — what <c>Clear</c> between builds used to give).
    /// </summary>
    [Fact]
    public void Another_Analysis_Does_Not_See_These_Types()
    {
        _types.Register("alpha_t");
        _types.Register("beta_t");
        Assert.True(_types.IsKnown("alpha_t"), "expected (_types.IsKnown(\"alpha_t\")) to hold in UserTypeRegistryTests");

        var other = new ParserContext().Types;

        Assert.False(other.IsKnown("alpha_t"), "a new analysis must not know \"alpha_t\", registered by another one");
        Assert.False(other.IsKnown("beta_t"), "a new analysis must not know \"beta_t\", registered by another one");
        Assert.Empty(other.All);
    }

    /// <summary>Registration is case-insensitive and ignores empty or whitespace names.</summary>
    [Fact]
    public void Register_Is_CaseInsensitive_And_NoOp_For_Empty()
    {
        _types.Register("MyType_T");
        _types.Register("");
        _types.Register("   ");

        Assert.True(_types.IsKnown("mytype_t"), "expected (_types.IsKnown(\"mytype_t\")) to hold in UserTypeRegistryTests");
        Assert.Single(_types.All);
    }
}
