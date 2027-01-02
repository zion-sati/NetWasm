// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

public sealed class ByRefInstructionsTests
{
    [Fact]
    public void ReadsTheVariableALoadNames()
    {
        Assert.Equal((false, 1), ByRefInstructions.Key(I(CilOperation.LoadLocal, 1)));
        Assert.Equal((true, 2), ByRefInstructions.Key(I(CilOperation.LoadArgument, 2)));
        Assert.Null(ByRefInstructions.Key(I(CilOperation.StoreLocal, 1)));
    }

    [Fact]
    public void ReadsTheIntrinsicACallInvokes()
    {
        Assert.Equal(RuntimeIntrinsic.UnsafeAdd, ByRefInstructions.Intrinsic(new Intrinsics(), Call(Add)));
        Assert.Equal(RuntimeIntrinsic.NonZeroAddress, ByRefInstructions.Intrinsic(new Intrinsics(), Call(NonZero)));
        Assert.Null(ByRefInstructions.Intrinsic(new Intrinsics(), Call(Other)));
        Assert.Null(ByRefInstructions.Intrinsic(new Intrinsics(), I(CilOperation.Nop)));
    }

    [Fact]
    public void CopiesAnInstructionWithoutItsPlace()
    {
        var copy = ByRefInstructions.Copy(I(CilOperation.LoadLocal, 1) with { Offset = 9, NextOffset = 12 });

        Assert.Equal((0, CilOperation.LoadLocal, new CilOperand.Index(1)), (copy.Offset, copy.Operation, copy.Operand));
        Assert.Same(Add, ByRefInstructions.Method(Call(Add)));
    }
}
