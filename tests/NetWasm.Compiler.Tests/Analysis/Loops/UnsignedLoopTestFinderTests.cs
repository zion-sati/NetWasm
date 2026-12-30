// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class UnsignedLoopTestFinderTests
{
    [Fact]
    public void FindsTheBranchesBackOfAnUnsignedTest()
    {
        // A test at the loop's own first instruction can't be, as it reads two values, but a branch to itself is one back.
        var code = new IntegerCode()
            .Label("first").Load(0).Arg(0).Go(CilOperation.BranchIfLessThanUnsigned, "first")
            .Label("second").Load(0).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "second")
            .Load(0).Arg(0).Go(CilOperation.BranchIfLessThanUnsigned, "end")
            .Label("third").Load(0).Arg(0).Go(CilOperation.BranchIfGreaterThanUnsigned, "third")
            .Label("fourth").Load(0).Arg(0).Go(CilOperation.BranchIfLessThanUnsigned, "fourth")
            .Label("self").Go(CilOperation.BranchIfLessThanUnsigned, "self")
            .Label("end").Ld(0).Op(CilOperation.Return);

        Assert.Equal([2, 14, 15], new UnsignedLoopTestFinder().Find(code.Body([CliValueKind.I4])).Order());
    }

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>("body", () => new UnsignedLoopTestFinder().Find(null!));
}
