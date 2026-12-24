// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// The type an instruction names.
public sealed class TypeOperandsTests
{
    private static readonly CliTypeIdentity Matrix = CliTypeIdentity.Array(Long, 2);

    [Fact]
    public void ReadsTheTypeAndRequiresOne()
    {
        Assert.Same(Long, TypeOperands.Type(I(0, CilOperation.Box, LongType)));
        Assert.Throws<InvalidOperationException>(() => TypeOperands.Type(I(0, CilOperation.Box)));
    }

    [Fact]
    public void ARectangularArraysTypeIsOne()
    {
        Assert.Same(Matrix, TypeOperands.RectangularArray(I(0, CilOperation.NewRectangularArray, new CilOperand.TypeIdentity(Matrix))));
        Assert.Throws<InvalidOperationException>(() => TypeOperands.RectangularArray(I(0, CilOperation.NewRectangularArray, LongType)));
    }
}
