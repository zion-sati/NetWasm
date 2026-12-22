// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores.ExactArrayFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// The analysis composed of its actors finds the store into a new array of strings.
public sealed class ExactArrayStoreAnalysisFactoryTests
{
    [Fact]
    public void TheComposedAnalysisFindsAStoreIntoANewArray()
    {
        // 0 ldc 1; 1 newarr string; 2 ldc 0; 3 ldnull; 4 stelem.ref; 5 ret
        var instructions = ImmutableArray.Create(
            At(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            At(1, CilOperation.NewArray, new CilOperand.TypeIdentity(StringType)),
            At(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            At(3, CilOperation.LoadNull),
            At(4, CilOperation.StoreArrayElementReference),
            At(5, CilOperation.Return));

        var stores = new ExactArrayStoreAnalysisFactory().Create(new FixtureTypes(), new FixtureFields())
            .ExactStores(instructions, Stacks((0, 0), (1, 1), (2, 1), (3, 2), (4, 3), (5, 0)), [], static _ => ObjectType);

        Assert.Equal([4], stores);
    }

    [Fact]
    public void RejectsMissingResolvers()
    {
        var factory = new ExactArrayStoreAnalysisFactory();

        Assert.Throws<ArgumentNullException>(() => factory.Create(null!, new FixtureFields()));
        Assert.Throws<ArgumentNullException>(() => factory.Create(new FixtureTypes(), null!));
    }
}
