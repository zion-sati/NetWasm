// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Fusion;

using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads.ArgumentLoadsKit;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads;

public sealed class MovableStructLoadFinderTests
{
    [Fact]
    public void AStructOfFewFieldsThatNothingWritesMeanwhileMoves()
    {
        Assert.Equal([0, 1], Find(new CilBuilder().Load(0).Argument(0).Constant(1).Call(TakeTwo).Return()).Order());
        Assert.Empty(Find(new CilBuilder().Load(0).Address(0).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair)).Constant(1).Call(Take).Return()));
    }

    [Fact]
    public void OtherValuesStay()
    {
        Assert.Empty(Find(new CilBuilder().Load(2).Op(CilOperation.Pop).Return()));
        Assert.Empty(Find(new CilBuilder().Load(3).Op(CilOperation.Pop).Return()));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new MovableStructLoadFinder(null!, Passed()));
        Assert.Throws<ArgumentNullException>(() => new MovableStructLoadFinder(new UnwrittenLoadFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => Movable().Find(null!));
    }

    private static ImmutableHashSet<int> Find(CilBuilder code) => Movable().Find(Read(code));
}
