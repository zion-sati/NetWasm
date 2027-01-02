// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// Boxing makes an object, but a Nullable<T> without a value gives null. A reference stays what it is.
internal sealed class BoxStep(
    ITypeOperandResolver typeOperands,
    INullableTypeResolver nullables,
    IChangeableStructClassifier changeable) : IValueFlowStep
{
    private readonly ITypeOperandResolver _typeOperands = typeOperands ?? throw new ArgumentNullException(nameof(typeOperands));
    private readonly INullableTypeResolver _nullables = nullables ?? throw new ArgumentNullException(nameof(nullables));
    private readonly IChangeableStructClassifier _changeable = changeable ?? throw new ArgumentNullException(nameof(changeable));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.Box];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        var type = _typeOperands.Resolve(instruction, walk.Body.Method);
        if (!type.IsValueType) return type.StackKind == CliValueKind.ManagedReference;
        if (_nullables.Resolve(type) is not null) return false;
        walk.Take();
        walk.Push(_changeable.Classify(type) ? ValueSource.StructBox : ValueSource.Object);
        return true;
    }
}
