// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.StructParameters;

// A field load of a parameter every caller passes as default becomes the zero or null the field holds, and what pushed
// the address for it a nop.
internal sealed class DefaultStructReadFinder(
    IUnchangedParameterReadFinder reads,
    IParameterFieldLoadReader loads,
    IFieldRepository fields,
    IFreshFieldDefaultReader defaults,
    IBranchTargetFinder branchTargets) : IDefaultStructReadFinder
{
    private readonly IUnchangedParameterReadFinder _reads = reads ?? throw new ArgumentNullException(nameof(reads));
    private readonly IParameterFieldLoadReader _loads = loads ?? throw new ArgumentNullException(nameof(loads));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IFreshFieldDefaultReader _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));

    public IReadOnlyDictionary<int, CilInstruction> Find(ManagedMethodBody method, int receiver, ScalarConstant?[] known)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(known);
        var replacements = new Dictionary<int, CilInstruction>();
        var instructions = method.Body.Instructions;
        IReadOnlySet<int>? targets = null;
        for (var parameter = 0; parameter < known.Length; parameter++)
        {
            if (known[parameter] is not ScalarConstant.DefaultStruct) continue;
            foreach (var address in _reads.Find(method, parameter + receiver))
            {
                var read = _loads.Read(instructions, address);
                if (read.Loads.IsEmpty || Zeros(instructions, read.Loads) is not { } zeros ||
                    IsEntered(instructions, targets ??= _branchTargets.Find(instructions), address, read.Loads[^1]))
                {
                    continue;
                }
                foreach (var push in read.Addresses)
                {
                    replacements.Add(push, instructions[push] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() });
                }
                for (var load = 0; load < zeros.Length; load++)
                {
                    replacements.Add(read.Loads[load], instructions[read.Loads[load]] with { Operation = zeros[load].Operation, Operand = zeros[load].Operand });
                }
            }
        }
        return replacements;
    }

    // What each load finds, or null when one of them loads a struct, which no constant is.
    private FreshValue.Constant[]? Zeros(ImmutableArray<CilInstruction> instructions, ImmutableArray<int> loads)
    {
        var zeros = new FreshValue.Constant[loads.Length];
        for (var load = 0; load < loads.Length; load++)
        {
            if (_defaults.Read(FieldType(instructions[loads[load]].Operand)) is not FreshValue.Constant zero) return null;
            zeros[load] = zero;
        }
        return zeros;
    }

    // A field of a generic type is named with its type's arguments, any other by its definition.
    private CliTypeIdentity FieldType(CilOperand operand) => operand is CilOperand.FieldInstance { Value: var field }
        ? field.FieldType
        : _fields.GetField(((CilOperand.Entity)operand).Key).SignatureType;

    // Whether a branch enters after the ldarga, up to the last load: a load then takes another address on that path.
    private static bool IsEntered(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> targets, int address, int load)
    {
        for (var between = address + 1; between <= load; between++)
        {
            if (targets.Contains(instructions[between].Offset)) return true;
        }
        return false;
    }
}
