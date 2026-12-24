// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// A vector's local or argument: an indirect access or initobj of any vector type of its width, as Unsafe.As views it,
// loads or stores its value; a Vector2 written into a Vector4's low half keeps the upper half, so only a view as wide
// as the variable. A read of its field (named by the field's token, or by a System.Numerics vector's lane) reads its
// lane. initobj stores the vector's default.
internal sealed class VectorVariableAccessMatcher(IVectorLaneFields lanes) : IAddressedVariableAccessMatcher
{
    private readonly IVectorLaneFields _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));

    public ImmutableArray<CliValueKind> Kinds { get; } = [CliValueKind.V128];

    public WholeVariableAccess? Match(CilInstruction access, CliTypeIdentity variable)
    {
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(variable);
        if (!(access.Operand switch
        {
            CilOperand.TypeIdentity { Value: var vector } =>
                vector.StackKind == CliValueKind.V128 && SimdVectorStorage.Width(vector) == SimdVectorStorage.Width(variable),
            CilOperand.FieldInstance { Value: var field } =>
                access.Operation == CilOperation.LoadField && field.DeclaringType.Equals(variable),
            _ => access.Operation == CilOperation.LoadField && _lanes.Lane(access.Operand, variable) is not null,
        }))
        {
            return null;
        }
        return access.Operation == CilOperation.InitializeObject
            ? new WholeVariableAccess((CilOperation.DefaultValue, new CilOperand.TypeIdentity(variable)))
            : WholeVariableAccess.Value;
    }
}
