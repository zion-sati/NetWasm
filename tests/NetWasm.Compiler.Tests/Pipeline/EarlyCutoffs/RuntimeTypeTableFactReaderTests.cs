// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class RuntimeTypeTableFactReaderTests
{
    public static TheoryData<string, object> Facts { get; } = new()
    {
        { "RequiresTypeFacts", new RuntimeTypeTableFacts(true, false, default) },
        { "RequiresTypeAttributes", new RuntimeTypeTableFacts(false, true, default) },
        { "RequiresGenericArguments", new RuntimeTypeTableFacts(false, false, new(GenericArguments: true)) },
        { "RequiresDeclaringTypes", new RuntimeTypeTableFacts(false, false, new(DeclaringTypes: true)) },
        { "RequiresGenericDefinitions", new RuntimeTypeTableFacts(false, false, new(GenericDefinitions: true)) },
        { "RequiresElementTypes", new RuntimeTypeTableFacts(false, false, new(ElementTypes: true)) },
        { "RequiresInterfaces", new RuntimeTypeTableFacts(false, false, new(Interfaces: true)) },
        { "RequiresNullableUnderlyingTypes", new RuntimeTypeTableFacts(false, false, new(NullableUnderlyingTypes: true)) },
        { "RequiresMemberNames", new RuntimeTypeTableFacts(false, false, default) },
    };

    [Theory]
    [MemberData(nameof(Facts))]
    public void AFactIsWhatSomeMethodAsksFor(string item, object facts) => Assert.Equal(facts, Read(ProgramItemKinds.Facts, item));

    [Fact]
    public void ANameOfAnotherKindIsNoFact() =>
        Assert.Equal(new RuntimeTypeTableFacts(false, false, default), Read(ProgramItemKinds.CalledMethods, "RequiresTypeFacts"));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("hasher", () => new RuntimeTypeTableFactReader(null!));
        Assert.Throws<ArgumentNullException>("items", () => new RuntimeTypeTableFactReader(new ProgramItemHasher()).Read(null!));
    }

    private static RuntimeTypeTableFacts Read(int kind, string item) =>
        new RuntimeTypeTableFactReader(new ProgramItemHasher()).Read(new[] { new ProgramItemHasher().Hash(kind, item) }.ToFrozenSet());
}
