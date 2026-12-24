// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Tests.ScalarPromotion;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using static NetWasm.Compiler.Wasm.Tests.ScalarPromotion.PromotionFixture;

namespace NetWasm.Compiler.Wasm.Tests.Origins;

public sealed class ProducedValueCounterTests
{
    public static TheoryData<CilOperation> NoValues() => new()
    {
        CilOperation.Nop, CilOperation.Pop, CilOperation.Branch, CilOperation.BranchIfTrue, CilOperation.BranchIfFalse,
        CilOperation.BranchIfEqual, CilOperation.BranchIfNotEqual, CilOperation.BranchIfGreaterThanSigned,
        CilOperation.BranchIfGreaterThanUnsigned, CilOperation.BranchIfGreaterThanOrEqualSigned,
        CilOperation.BranchIfGreaterThanOrEqualUnsigned, CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanUnsigned,
        CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualUnsigned, CilOperation.StoreArgument,
        CilOperation.StoreLocal, CilOperation.StoreField, CilOperation.StoreStaticField, CilOperation.StoreObject,
        CilOperation.CopyObject, CilOperation.InitializeObject, CilOperation.CopyBlock, CilOperation.InitializeBlock,
        CilOperation.InitializeArrayData, CilOperation.StoreArrayElementReference, CilOperation.StoreArrayElement,
        CilOperation.StoreRectangularArrayElement, CilOperation.Constrained, CilOperation.Volatile, CilOperation.Readonly,
        CilOperation.Unaligned, CilOperation.Break, CilOperation.Throw, CilOperation.Rethrow, CilOperation.Leave,
        CilOperation.EndFinally, CilOperation.EndFilter, CilOperation.Return,
    };

    [Theory]
    [MemberData(nameof(NoValues))]
    public void AnInstructionThatOnlyConsumesPushesNothing(CilOperation operation) =>
        Assert.Equal(0, new ProducedValueCounter().Count(Instruction(0, operation)));

    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadInt32)]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.Duplicate)]
    public void AnyOtherInstructionPushesOneValue(CilOperation operation) =>
        Assert.Equal(1, new ProducedValueCounter().Count(Instruction(0, operation)));

    [Theory]
    [InlineData(CliValueKind.Void, 0)]
    [InlineData(CliValueKind.I4, 1)]
    [InlineData(CliValueKind.F8, 1)]
    public void AnIndirectCallPushesItsResultUnlessItReturnsNothing(CliValueKind result, int expected)
    {
        var signature = MethodSignatureModel.Create(result);

        Assert.Equal(expected, new ProducedValueCounter().Count(
            Instruction(0, CilOperation.CallIndirect, new CilOperand.CallSite(signature))));
    }
}
