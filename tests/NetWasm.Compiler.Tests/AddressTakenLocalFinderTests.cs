// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

using static ValueTypeFieldBodies;

// The locals whose address the method takes.
public sealed class AddressTakenLocalFinderTests
{
    private readonly AddressTakenLocalFinder _finder = new();

    [Fact]
    public void FindsEveryLocalWhoseAddressIsTaken()
    {
        var body = Body(Method(isStatic: true), [Value, Value, Value, Value],
            Load(0, CilOperation.LoadLocalAddress, 3), Load(1, CilOperation.LoadLocal, 0), Load(2, CilOperation.LoadLocalAddress, 1),
            Load(3, CilOperation.LoadLocalAddress, 3), Load(4, CilOperation.LoadArgumentAddress, 2));

        Assert.Equal([1, 3], _finder.Find(body).Order());
    }

    [Fact]
    public void FindsNothingWhereNoAddressIsTaken()
    {
        var body = Body(Method(isStatic: true), [Value], Load(0, CilOperation.LoadLocal, 0), Load(1, CilOperation.StoreLocal, 0));

        Assert.Empty(_finder.Find(body));
    }
}
