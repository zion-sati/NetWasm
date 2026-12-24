// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.StackTraces;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesSiteFormatterTests
{
    private readonly List<object?[]> _read = [];
    private ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> _locations =
        ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty;

    // Methods by name, then each one's constructs as they are written.
    [Fact]
    public void SitesAreOrderedByMethodAndPosition()
    {
        var (first, second) = (Method(0x06000011, "B"), Method(0x06000012, "A"));

        Assert.Equal(["A (IL_0001): catch", "B (IL_0002): throw", "B (IL_001f): throw"],
            Format(Site(first, 0x1f, "throw"), Site(first, 2, "throw"), Site(second, 1, "catch")));
    }

    // The line of the last sequence point at or before the site; a hidden one has no document.
    [Theory]
    [InlineData(0, "IL_0000")]
    [InlineData(4, "Program.cs:10")]
    [InlineData(7, "Program.cs:10")]
    [InlineData(8, "Program.cs:12")]
    [InlineData(11, "Program.cs:12")]
    public void ASiteIsNamedByItsLineWhereTheAssemblyHasSymbols(int offset, string position)
    {
        var method = Method(0x06000011, "Run");
        _locations = _locations.Add(method.Key,
            [new(4, "Program.cs", 10), new(8, "Program.cs", 12), new(10, null, 0xfeefee)]);

        Assert.Equal([$"Run ({position}): throw"], Format(Site(method, offset, "throw")));
    }

    // Lines are read for the message even when the program carries no stack traces.
    [Fact]
    public void LinesAreReadWhateverTheStackTraceOption()
    {
        Assert.Empty(Format());

        var arguments = Assert.Single(_read);
        Assert.Same(EmissionFixtures.Snapshot, arguments[0]);
        Assert.Equal(EmissionFixtures.Options with { EmitStackTrace = true }, arguments[1]);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var (metadata, symbols, options) = (EmissionFixtures.Snapshot, ValidationTestData.Symbols(), EmissionFixtures.Options);
        Assert.Throws<ArgumentNullException>(() => new BarebonesSiteFormatter(null!));
        Assert.Throws<ArgumentNullException>(() => Formatter().Format([], null!, symbols, options));
        Assert.Throws<ArgumentNullException>(() => Formatter().Format([], metadata, null!, options));
        Assert.Throws<ArgumentNullException>(() => Formatter().Format([], metadata, symbols, null!));
    }

    private ImmutableArray<string> Format(params BarebonesSite[] sites) => Formatter().Format([.. sites],
        EmissionFixtures.Snapshot, EmissionFixtures.Fake<ISymbolFormatter>((_, arguments) => ((MethodDefinitionModel)arguments[0]!).Name),
        EmissionFixtures.Options);

    private BarebonesSiteFormatter Formatter() => new(EmissionFixtures.Fake<IStackTraceSourceLocationReader>((_, arguments) =>
    {
        _read.Add(arguments);
        return _locations;
    }));

    private static BarebonesSite Site(MethodDefinitionModel method, int offset, string description) =>
        new(ValidationTestData.Instance() with { Definition = method }, new(offset, description));

    private static MethodDefinitionModel Method(int token, string name) =>
        ValidationTestData.Method() with { Key = new(EmissionFixtures.App, token), Name = name };
}
