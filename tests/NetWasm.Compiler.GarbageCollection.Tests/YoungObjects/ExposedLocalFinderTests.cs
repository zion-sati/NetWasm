// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.YoungObjects;
using static NetWasm.Compiler.GarbageCollection.Tests.YoungObjects.YoungObjectFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.YoungObjects;

// The locals whose address a body takes.
public sealed class ExposedLocalFinderTests
{
    private readonly ExposedLocalFinder _finder = new();

    [Fact]
    public void FindsTheLocalsWhoseAddressIsTaken()
    {
        var body = Body([(CilOperation.LoadLocalAddress, Idx(2)), (CilOperation.Pop, None), (CilOperation.LoadLocalAddress, Idx(5)),
            (CilOperation.Pop, None), (CilOperation.LoadLocalAddress, Idx(2)), (CilOperation.Return, None)]).Body;

        Assert.Equal([2, 5], _finder.Find(body).Order());
    }

    [Fact]
    public void ALoadOrAnArgumentsAddressIsNotAnExposedLocal()
    {
        var body = Body([(CilOperation.LoadLocal, Idx(3)), (CilOperation.Pop, None), (CilOperation.LoadArgumentAddress, Idx(1)),
            (CilOperation.Return, None)]).Body;

        Assert.Empty(_finder.Find(body));
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));
}
