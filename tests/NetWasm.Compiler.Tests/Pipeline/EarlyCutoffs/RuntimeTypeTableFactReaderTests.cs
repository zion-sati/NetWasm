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
    [Theory]
    [InlineData("RequiresTypeFacts", true, false, false, false)]
    [InlineData("RequiresDeclaringTypes", false, true, false, false)]
    [InlineData("RequiresTypeAttributes", false, false, true, false)]
    [InlineData("RequiresInterfaces", false, false, false, true)]
    [InlineData("RequiresMemberNames", false, false, false, false)]
    public void AFactIsWhatSomeMethodAsksFor(string item, bool types, bool declaring, bool attributes, bool interfaces) =>
        Assert.Equal(new RuntimeTypeTableFacts(types, declaring, attributes, interfaces), Read(ProgramItemKinds.Facts, item));

    [Fact]
    public void ANameOfAnotherKindIsNoFact() =>
        Assert.Equal(new RuntimeTypeTableFacts(false, false, false, false), Read(ProgramItemKinds.CalledMethods, "RequiresTypeFacts"));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("hasher", () => new RuntimeTypeTableFactReader(null!));
        Assert.Throws<ArgumentNullException>("items", () => new RuntimeTypeTableFactReader(new ProgramItemHasher()).Read(null!));
    }

    private static RuntimeTypeTableFacts Read(int kind, string item) =>
        new RuntimeTypeTableFactReader(new ProgramItemHasher()).Read(new[] { new ProgramItemHasher().Hash(kind, item) }.ToFrozenSet());
}
