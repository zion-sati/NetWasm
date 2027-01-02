// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Environments;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.Environments;

// This process is both the build and the one for the edits. No other test has these variables.
public sealed class EnvironmentOpenerTests : ISessionOpener, IEnvironmentDescriber, IDisposable
{
    private const string First = "NETWASM_TEST_EDITS_FIRST";
    private const string Second = "NETWASM_TEST_EDITS_SECOND";
    private static readonly SessionState State = new(null!, null!, null!, null!, null, null!, null!);

    private SessionNote? _opened;

    public EnvironmentOpenerTests() => Set("one", "two");

    public void Dispose() => Set(null, null);

    SessionState ISessionOpener.Open(SessionNote note, CancellationToken cancellationToken)
    {
        Assert.Equal(TestContext.Current.CancellationToken, cancellationToken);
        _opened = note;
        return State;
    }

    IEnumerable<string> IEnvironmentDescriber.Describe(IReadOnlyDictionary<string, string> variables) => new[] { First, Second }.SelectMany(name => new[] { name, variables[name] });

    private static void Set(string? first, string? second)
    {
        Environment.SetEnvironmentVariable(First, first);
        Environment.SetEnvironmentVariable(Second, second);
    }

    private EnvironmentNote Noted() => new EnvironmentNoter(this).Note();

    private SessionState Open(EnvironmentNote variables) => new EnvironmentOpener(this).Open(
        new("one", new("", [], "App", new("nwc", ["-a"], "/app", ImmutableDictionary<string, string>.Empty), null!), "", "", [], "", "", default, "", null, variables, [], "", [], []), TestContext.Current.CancellationToken);

    [Fact]
    public void NwcGetsTheVariablesOfTheBuild()
    {
        var noted = Noted();

        Assert.Same(State, Open(noted));

        Assert.Equal(new Dictionary<string, string> { [First] = "one", [Second] = "two" }, _opened!.Build.Nwc.Environment);
        Assert.Equal(("nwc", "/app", "App", "one"), (_opened.Build.Nwc.Program, _opened.Build.Nwc.Folder, _opened.Build.AssemblyName, _opened.Identity));
        Assert.Equal([First, Second], noted.Names);
        Assert.DoesNotContain("two", noted.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("one", "2")]
    // One variable does not make up for the other.
    [InlineData("two", "one")]
    [InlineData("one", "")]
    public void AnotherValueEndsTheEdits(string first, string second)
    {
        var noted = Noted();
        Set(first, second);

        var failure = Assert.Throws<NoFastEditsException>(() => Open(noted));

        Assert.Equal($"The process for the edits has another value than the build in one of these variables: {First}, {Second}.", failure.Message);
        Assert.Null(_opened);
    }

    [Fact]
    public void AValueDoesNotReachIntoTheNextVariable()
    {
        Set($"one {Second} two", "three");
        var noted = Noted();
        Set("one", $"two {Second} three");

        Assert.Throws<NoFastEditsException>(() => Open(noted));
    }

    [Fact]
    public void AMissingVariableEndsTheEdits()
    {
        var noted = Noted();
        Set("one", null);

        Assert.Equal($"The build has a variable {Second}, and the process for the edits has none.", Assert.Throws<NoFastEditsException>(() => Open(noted)).Message);
    }

    // Two notes of the same variables do not tell that they are the same.
    [Fact]
    public void EachNoteHasASaltOfItsOwn()
    {
        var (one, other) = (Noted(), Noted());

        Assert.Equal((64, 64), (one.Salt.Length, one.Digest.Length));
        Assert.NotEqual(one.Salt, other.Salt);
        Assert.NotEqual(one.Digest, other.Digest);
    }

    [Fact]
    public void NeedTheirServices()
    {
        Assert.Throws<ArgumentNullException>("describer", static () => new EnvironmentNoter(null!));
        Assert.Throws<ArgumentNullException>("sessions", static () => new EnvironmentOpener(null!));
        Assert.Throws<ArgumentNullException>("note", () => new EnvironmentOpener(this).Open(null!, TestContext.Current.CancellationToken));
    }
}
