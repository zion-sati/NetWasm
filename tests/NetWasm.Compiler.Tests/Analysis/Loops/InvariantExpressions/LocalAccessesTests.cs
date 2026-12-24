// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantExpressions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions.ExpressionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions;

public sealed class LocalAccessesTests
{
    [Theory]
    [InlineData("kept inside", true)]
    [InlineData("read after", false)]
    [InlineData("written before", false)]
    [InlineData("lent after", false)]
    public void TellsWhetherARunsStoresAreItsOwn(string shape, bool holds)
    {
        var outside = shape switch
        {
            "read after" => I(CilOperation.LoadLocal, 0),
            "written before" => I(CilOperation.StoreLocal, 0),
            "lent after" => I(CilOperation.LoadLocalAddress, 0),
            // A local past the method's is no access of one of them.
            _ => I(CilOperation.LoadLocal, 9),
        };
        var code = shape == "written before"
            ? Numbered(outside, I(CilOperation.StoreLocal, 0), I(CilOperation.LoadLocal, 0))
            : Numbered(I(CilOperation.Nop), I(CilOperation.StoreLocal, 0), I(CilOperation.LoadLocal, 0), outside);

        Assert.Equal(holds, LocalAccesses.Of(code, 6).Holds(code, 1, 3));
    }
}
