// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ObjectLocalFinderTests
{
    private readonly ObjectLocalFinder _finder = new(new ObjectCopyReader());

    // Copies of copies too, in any order and around a cycle.
    [Fact]
    public void AllocationLocalsAndTheirCopiesHoldTheObjects()
    {
        var method = Facts(Body(new CilBuilder().Copy(1, 2).Copy(0, 1).Copy(2, 0).Copy(5, 6)
            .Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 7).Return()));

        Assert.Equal([0, 1, 2], _finder.Find(method, [Allocation(20, 0)]).Order());
        Assert.Equal([3, 5, 6], _finder.Find(method, [Allocation(20, 5), Allocation(22, 3)]).Order());
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, []));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(Facts(Body(new CilBuilder().Return())), null!));
    }
}
