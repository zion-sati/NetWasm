// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class ArgumentProducerFinderTests
{
    private readonly ArgumentProducerFinder _finder = new(new CallsTakeLanes());

    // ldloc 0; ldloc 1; ldc; add: the top value is the sum, the one below the first load.
    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 0)]
    [InlineData(2, null)]
    public void TheValueIsTracedBackToItsPush(int depth, int? producer) =>
        Assert.Equal(producer, Find(depth, Load(0), Load(1, 1), Value(2), At(3, CilOperation.Add)));

    [Fact]
    public void NothingIsTracedThroughACallADuplicateOrAnUnknownEffect()
    {
        Assert.Null(Find(1, Load(0), MakePair(1)));
        Assert.Null(Find(1, Load(0), At(1, CilOperation.Duplicate)));
        Assert.Null(Find(1, Load(0), At(1, CilOperation.Rethrow)));
    }

    [Fact]
    public void NeedsAClassifier() => Assert.Throws<ArgumentNullException>(() => new ArgumentProducerFinder(null!));

    private int? Find(int depth, params CilInstruction[] before) => _finder.Find([.. before, MakePair(9)], before.Length, depth);
}
