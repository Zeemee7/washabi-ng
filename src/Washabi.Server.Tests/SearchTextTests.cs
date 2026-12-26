using Washabi.Shared;
using Xunit;

namespace Washabi.Server.Tests;

public sealed class SearchTextTests
{
    [Theory]
    [InlineData("command and CONQUER", "Command & Conquer", true)]
    [InlineData("command and conquer", "Command and Conquer", false)]
    [InlineData("the witcher", "The Witcher", true)]
    [InlineData("witcher", "The Witcher", true)]
    [InlineData("witch", "The Witcher", true)]
    [InlineData("witch", "Caravan SandWitch", true)]
    [InlineData("half life 2", "Half-Life 2", true)]
    [InlineData("quer", "Command & Conquer", true)]
    [InlineData("doo", "Doom Eternal", true)]
    [InlineData("DUNE", "Dune 2", true)]
    [InlineData("dune", "Doom", false)]
    [InlineData("or", "Command & Conquer", true)]
    [InlineData("", "Anything", true)]
    public void UnquotedSearch_MatchesConcatenatedSubstring_IgnoringStopWordsInQuery(string term, string title, bool expected)
    {
        Assert.Equal(expected, SearchText.Matches(title, term));
    }

    [Theory]
    [InlineData("\"the witcher\"", "The Witcher", true)]
    [InlineData("\"the\"", "The Witcher", true)]
    [InlineData("\"the\"", "Brothers", true)]
    [InlineData("\"the\"", "Command & Conquer", false)]
    [InlineData("\"command & conquer\"", "Command & Conquer", true)]
    [InlineData("\"command and conquer\"", "Command & Conquer", false)]
    [InlineData("\"HALF-LIFE 2\"", "Half-Life 2", true)]
    public void QuotedSearch_MatchesConcatenatedSubstring_KeepingStopWords(string term, string title, bool expected)
    {
        Assert.Equal(expected, SearchText.Matches(title, term));
    }

    [Fact]
    public void ParseQuery_DetectsQuotesAndOnlyKeepsLettersAndDigits()
    {
        var unquoted = SearchText.ParseQuery("  The Command & CONQUER!  ", out var unquotedFlag);
        Assert.False(unquotedFlag);
        Assert.Equal(["command", "conquer"], unquoted);

        var quoted = SearchText.ParseQuery(" \"The Witcher 3!\" ", out var quotedFlag);
        Assert.True(quotedFlag);
        Assert.Equal(["the", "witcher", "3"], quoted);
    }
}
