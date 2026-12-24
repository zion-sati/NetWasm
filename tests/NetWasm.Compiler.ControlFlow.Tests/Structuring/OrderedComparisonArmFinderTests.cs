// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// The arm a block's floating-point ordering comparison holds on.
public sealed class OrderedComparisonArmFinderTests
{
    // bgt, bge, blt and ble hold where their branch goes, their .un forms where it does not; equality and integer
    // comparisons have exact negations.
    [Theory]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, CliValueKind.F8, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, CliValueKind.F4, true)]
    [InlineData(CilOperation.BranchIfLessThanSigned, CliValueKind.F8, true)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, CliValueKind.F4, true)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, CliValueKind.F8, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, CliValueKind.F4, false)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, CliValueKind.F8, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, CliValueKind.F4, false)]
    [InlineData(CilOperation.BranchIfEqual, CliValueKind.F8, null)]
    [InlineData(CilOperation.BranchIfNotEqual, CliValueKind.F4, null)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, CliValueKind.I4, null)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, CliValueKind.I4, null)]
    public void AnOrderingComparisonOnFloatsHoldsOnOneArm(CilOperation operation, CliValueKind kind, bool? holdsOnTrue)
    {
        var il = new Il();
        Compare(il, kind, 0.5);
        il.Emit(operation, "taken");
        il.Emit(CilOperation.LoadInt32, 1);
        il.Emit(CilOperation.Return);
        il.Label("taken");
        il.Emit(CilOperation.LoadInt32, 2);
        il.Emit(CilOperation.Return);
        var validated = Validate(il.Body());

        Assert.Equal(holdsOnTrue, new OrderedComparisonArmFinder().HoldsOnTrueArm(validated, validated.Graph.Blocks[0]));
    }

    [Fact]
    public void ABranchNoValidationReachedHoldsOnNeither()
    {
        var validated = Validate(Body(CliValueKind.Void, 2, [], I(0, CilOperation.Return)));
        var branch = new BasicBlock(0, 7, [I(7, CilOperation.BranchIfGreaterThanSigned)]);

        Assert.Null(new OrderedComparisonArmFinder().HoldsOnTrueArm(validated, branch));
    }

    private static void Compare(Il il, CliValueKind kind, double constant)
    {
        il.Emit(CilOperation.LoadArgument, new CilOperand.Index(0));
        switch (kind)
        {
            case CliValueKind.F8:
                il.Emit(CilOperation.ConvertFloat64);
                il.Emit(CilOperation.LoadFloat64, new CilOperand.ConstantF8(constant));
                break;
            case CliValueKind.F4:
                il.Emit(CilOperation.ConvertFloat32);
                il.Emit(CilOperation.LoadFloat32, new CilOperand.ConstantF4((float)constant));
                break;
            default:
                il.Emit(CilOperation.LoadInt32, (int)constant);
                break;
        }
    }
}
