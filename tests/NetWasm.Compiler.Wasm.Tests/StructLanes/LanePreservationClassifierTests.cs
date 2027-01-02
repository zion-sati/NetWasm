// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class LanePreservationClassifierTests
{
    // Whatever can call, allocate, throw or run a class constructor is missing here.
    [Fact]
    public void OnlyLocalsArgumentsConstantsInstanceFieldsAndArithmeticKeepLanes()
    {
        var classifier = new LanePreservationClassifier();

        Assert.Equal(
        [
            .. new[]
            {
                CilOperation.Nop, CilOperation.LoadArgument, CilOperation.LoadArgumentAddress, CilOperation.StoreArgument,
                CilOperation.LoadLocal, CilOperation.LoadLocalAddress, CilOperation.StoreLocal, CilOperation.LoadInt32,
                CilOperation.LoadInt64, CilOperation.LoadFloat32, CilOperation.LoadFloat64, CilOperation.LoadVector128,
                CilOperation.LoadNull, CilOperation.Duplicate, CilOperation.Pop, CilOperation.LoadField,
                CilOperation.LoadFieldAddress, CilOperation.StoreField, CilOperation.InitializeObject, CilOperation.DefaultValue,
                CilOperation.Add, CilOperation.Subtract, CilOperation.Multiply, CilOperation.BitwiseAnd,
                CilOperation.BitwiseOr, CilOperation.BitwiseXor, CilOperation.ShiftLeft, CilOperation.ShiftRightSigned,
                CilOperation.ShiftRightUnsigned, CilOperation.Negate, CilOperation.OnesComplement, CilOperation.ConvertInt32,
                CilOperation.ConvertInt32Unsigned, CilOperation.ConvertInt64, CilOperation.ConvertInt64Unsigned, CilOperation.ConvertNativeInt,
                CilOperation.ConvertNativeUInt, CilOperation.ConvertFloat32, CilOperation.ConvertFloat64, CilOperation.ConvertFloatUnsigned,
                CilOperation.ConvertNumeric, CilOperation.CompareEqual, CilOperation.CompareGreaterThanSigned, CilOperation.CompareGreaterThanUnsigned,
                CilOperation.CompareLessThanSigned, CilOperation.CompareLessThanUnsigned, CilOperation.LoadArrayLength, CilOperation.Select,
                CilOperation.ShuffleConstant,
                CilOperation.ShufflePairConstant,
            }.Order(),
        ], Enum.GetValues<CilOperation>().Where(classifier.Preserves).Distinct().Order());
    }

    // UnwrittenStackValueFinder follows a value in lanes through these by their stack effects, and stops at one that has
    // none.
    [Fact]
    public void EveryOperationThatKeepsLanesHasAKnownStackEffect()
    {
        var classifier = new LanePreservationClassifier();

        Assert.All(Enum.GetValues<CilOperation>().Where(classifier.Preserves),
            operation => Assert.NotNull(CilStackEffects.Of(new CilInstruction(0, 1, operation, new CilOperand.None()))));
    }
}
