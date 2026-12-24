// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class FilterBodyReaderTests
{
    [Fact]
    public void EachBlockOfTheBodyIsReadOnceInReadingOrder()
    {
        var method = Method([Pair], Block(0, Return(1), Value(0)), Block(1, Return(12), Value(10), Value(11)), Block(2, Return(21), Value(20)));
        StructuredCode Code(int block) => new(new(new(block), StructuredBlockRole.Owner));

        Assert.Equal([10, 11, 0], new FilterBodyReader().Read(method, new([Code(1), Code(0), Code(1)]))
            .Select(static instruction => instruction.Offset));
    }

    [Fact]
    public void AClauseWithoutAFilterBodyHasNoInstructions() =>
        Assert.Empty(new FilterBodyReader().Read(Method([Pair], Block(0, Return(0))), null));

    [Fact]
    public void NeedsAMethod() => Assert.Throws<ArgumentNullException>(() => new FilterBodyReader().Read(null!, null));
}
