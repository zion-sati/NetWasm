// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A cast that ends gives what it was given, which is no box of a struct where the type can't hold one: given nothing else, it
// never ends.
internal sealed class CastStep(
    IFollowedTypeReader types,
    ITypeOperandResolver typeOperands,
    IBoxHoldingTypeClassifier boxes) : IValueFlowStep
{
    private readonly IFollowedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ITypeOperandResolver _typeOperands = typeOperands ?? throw new ArgumentNullException(nameof(typeOperands));
    private readonly IBoxHoldingTypeClassifier _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.CastClass, CilOperation.UnboxAny];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        var type = _typeOperands.Resolve(instruction, walk.Body.Method);
        if (instruction.Operation == CilOperation.UnboxAny && _types.Read(type) != FollowedType.Reference) return false;
        if (_boxes.Classify(type)) return true;
        var given = walk.Pop();
        walk.Parts.EndPart(new(instruction.Offset, new(given.Source, ValueSet.StructBox.Complement), LeavesValue: true));
        walk.Push(given with { Source = given.Source.Within(ValueSet.StructBox.Complement) });
        return true;
    }
}
