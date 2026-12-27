// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Metadata.MethodLookups;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.MethodLookups;

public sealed class NamedMethodLookupFinderTests : IDisposable
{
    private readonly TestAssets _assets = TestAssets.Create();
    private readonly List<ManagedAssembly> _assemblies = [];

    // One method looks "Named" up, another takes the name it looks up, and a third has a name for something else.
    private const string Looking = """
        public abstract class Looking
        {
            public static object? One() => typeof(Looking).GetMethod("Named");
            public static object? Any(string name) => typeof(Looking).GetMethod(name);
            public static string Other() => "Mentioned";
            public abstract void Bodiless();
        }
        """;

    [Theory]
    [InlineData("Named", "Looking")]
    [InlineData("Mentioned", null)]
    [InlineData("Passed", null)]
    [InlineData("Absent", null)]
    public void OnlyAMethodThatLooksUpAndHasTheNameMayAskForIt(string name, string? asking)
    {
        Load("Passing", """public static class Passing { public static string Name() => "Passed"; }""");
        Load("Looking", Looking);

        Assert.Equal(asking, Find(name));
    }

    [Fact]
    public void AProgramThatLooksNothingUpAsksForNoName()
    {
        Load("Passing", """public static class Passing { public static string Name() => "Passed"; }""");

        Assert.Null(Find("Passed"));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (references, literals) = (new MethodLookupReferenceReader(), new StringLiteralFinder());
        var bodies = new RawMethodBodyReader(RawCilReaders.Create());
        var calls = new NamedLookupCallFinder(references, bodies);
        Load("Looking", Looking);

        Assert.Throws<ArgumentNullException>("literals", () => new NamedMethodLookupFinder(null!, calls));
        Assert.Throws<ArgumentNullException>("calls", () => new NamedMethodLookupFinder(literals, null!));
        Assert.Throws<ArgumentNullException>("assemblies", () => NamedMethodLookupFinderFactory.Create().Find(null!, new HashSet<string>()));
        Assert.Throws<ArgumentNullException>("names", () => NamedMethodLookupFinderFactory.Create().Find(_assemblies, null!));
        Assert.Throws<ArgumentNullException>("references", () => new NamedLookupCallFinder(null!, bodies));
        Assert.Throws<ArgumentNullException>("bodies", () => new NamedLookupCallFinder(references, null!));
        Assert.Throws<ArgumentNullException>("assembly", () => calls.Finds(null!, new HashSet<string>()));
        Assert.Throws<ArgumentNullException>("names", () => calls.Finds(_assemblies[0], null!));
    }

    public void Dispose()
    {
        foreach (var assembly in _assemblies) assembly.Dispose();
        _assets.Dispose();
    }

    private void Load(string name, string source) => _assemblies.Add(ManagedAssemblyTestFactory.Load(_assets.CompileSource(name, source)));

    private string? Find(string name) =>
        NamedMethodLookupFinderFactory.Create().Find(_assemblies, new HashSet<string> { name })?.Name;
}
