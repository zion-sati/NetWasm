// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ObjectStoreReaderTests
{
    private readonly ObjectStoreReader _reader = new();

    [Fact]
    public void AllocationsAndCopiesAreGivenByBlock()
    {
        // 0 New(0), 2 Copy(0, 1), 4 Copy(5, 6), 6-7 the branch, 8 New(1), 10 New(5).
        var method = Facts(Body(new CilBuilder().New(0).Copy(0, 1).Copy(5, 6).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "end")
            .New(1).New(5).Label("end").Return()));

        var stores = _reader.Read(method, [Allocation(0, 0), Allocation(8, 1)], new HashSet<int> { 0, 1 });

        Assert.Equal([0, 1], stores.Keys.Order());
        Assert.Equal([1, 3], stores[0].Indices.ToArray());
        Assert.Equal([new(0, 0, 0), new(1, null, 0)], stores[0].Stores.ToArray());
        Assert.Equal([9], stores[1].Indices.ToArray());
        Assert.Equal([new(1, 1, 0)], stores[1].Stores.ToArray());
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, [], new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(Facts(Body(new CilBuilder().Return())), [], null!));
    }
}
