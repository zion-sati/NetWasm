// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ObjectCopyReaderTests
{
    private readonly ObjectCopyReader _reader = new();

    [Fact]
    public void AStoreRightAfterALoadCopiesTheLoadedLocal() =>
        Assert.Equal(2, _reader.Read(Facts(Body(new CilBuilder().Copy(2, 0).Return())), 1));

    [Fact]
    public void AnyOtherInstructionCopiesNothing()
    {
        var other = Facts(Body(new CilBuilder().Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadNull)
            .Local(CilOperation.StoreLocal, 0).Load(0).Op(CilOperation.Pop).Return()));

        Assert.All([0, 2, 4], index => Assert.Null(_reader.Read(other, index)));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, 0));
    }

    [Fact]
    public void AStoreReachedByABranchIsNoCopy()
    {
        var reached = Facts(Body(new CilBuilder().Load(1).Label("store").Local(CilOperation.StoreLocal, 0)
            .Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "store")));

        Assert.Null(_reader.Read(reached, 1));
    }
}
