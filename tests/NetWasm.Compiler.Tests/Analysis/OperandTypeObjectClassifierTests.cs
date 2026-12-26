// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class OperandTypeObjectClassifierTests
{
    // The instructions that make neither a Type object nor an object of the type they name. Any other counts as making it.
    private static readonly ImmutableHashSet<CilOperation> s_naming =
    [
        CilOperation.IsInstance, CilOperation.CastClass, CilOperation.Unbox, CilOperation.UnboxAny,
        CilOperation.LoadObject, CilOperation.StoreObject, CilOperation.CopyObject, CilOperation.InitializeObject,
        CilOperation.DefaultValue, CilOperation.SizeOf, CilOperation.LoadArrayElement, CilOperation.StoreArrayElement,
        CilOperation.LoadArrayElementAddress, CilOperation.LoadArrayElementReference, CilOperation.StoreArrayElementReference,
        CilOperation.LoadRectangularArrayElement, CilOperation.StoreRectangularArrayElement,
        CilOperation.LoadRectangularArrayElementAddress, CilOperation.Constrained, CilOperation.GetObjectType,
    ];

    public static TheoryData<CilOperation> Operations => [.. Enum.GetValues<CilOperation>()];

    [Theory]
    [MemberData(nameof(Operations))]
    public void OnlyAnInstructionThatNamesItsTypeMakesNoTypeObject(CilOperation operation) => Assert.Equal(
        !s_naming.Contains(operation),
        new OperandTypeObjectClassifier().Classify(new CilInstruction(0, 1, operation, new CilOperand.None())));

    [Fact]
    public void RejectsAMissingInstruction() =>
        Assert.Throws<ArgumentNullException>(() => new OperandTypeObjectClassifier().Classify(null!));
}
