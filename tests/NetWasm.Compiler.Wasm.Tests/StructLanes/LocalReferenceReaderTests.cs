// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class LocalReferenceReaderTests
{
    [Fact]
    public void ALocalsReferencesAreCountedWithTheirOnlyBlock()
    {
        var references = new LocalReferenceReader().Read(Method([Pair, Pair, Pair],
            Block(0, Return(3), Address(0), Store(1), Value(2)),
            Block(1, Return(13), Load(10, 1), Load(11), Load(12, 1))));

        Assert.Equal(2, references.Count);
        Assert.Equal(new LocalReferences(3, null), references[0]);
        Assert.Equal(new LocalReferences(2, new StructuredBlockId(1)), references[1]);
    }

    // Once two blocks name the local, a third reference finds no block to match.
    [Fact]
    public void ALocalOfSeveralBlocksKeepsNone()
    {
        var references = new LocalReferenceReader().Read(Method([Pair],
            Block(0, Return(1), Load(0)), Block(1, Return(11), Load(10)), Block(2, Return(21), Load(20))));

        Assert.Equal(new LocalReferences(3, null), references[0]);
    }

    [Fact]
    public void NeedsAMethod() => Assert.Throws<ArgumentNullException>(() => new LocalReferenceReader().Read(null!));
}
