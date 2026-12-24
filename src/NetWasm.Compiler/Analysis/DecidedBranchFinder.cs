// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A static, parameterless Boolean call whose value the feature switches select, followed past nops by a forward branch
// on that value, goes on at the branch's target when the branch is taken and after the branch when it falls through.
internal sealed class DecidedBranchFinder(
    ICalledMethodResolver calledMethods,
    IFeatureSwitchValueSelector values) : IDecidedBranchFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IFeatureSwitchValueSelector _values = values ?? throw new ArgumentNullException(nameof(values));

    public int? Find(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, int index)
    {
        if (instructions[index].Operation != CilOperation.Call ||
            _calledMethods.Resolve(instructions[index]) is not { } method ||
            !method.Definition.IsStatic ||
            !method.Definition.Signature.ParameterSignatureTypes.IsEmpty ||
            method.Definition.Signature.ReturnSignatureType.CanonicalName != "primitive:bool" ||
            _values.Select(method.Definition) is not { } value)
        {
            return null;
        }
        var branch = index + 1;
        while (branch < instructions.Length && instructions[branch].Operation == CilOperation.Nop)
        {
            branch++;
        }
        if (branch == instructions.Length ||
            instructions[branch] is not { Operation: CilOperation.BranchIfTrue or CilOperation.BranchIfFalse, Operand: CilOperand.BranchTarget { Offset: var target } } ||
            !indices.TryGetValue(target, out var targetIndex) ||
            targetIndex <= branch)
        {
            return null;
        }
        return value == (instructions[branch].Operation == CilOperation.BranchIfTrue) ? targetIndex : branch + 1;
    }
}
