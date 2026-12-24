// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// ThrowHelper's messages take the object that was wrong as `object` and print its GetType(): where every throw a program
// can reach passes an object of one class, the class is known here, as SoleAllocatedTypeProgramReducer knows it where the
// program makes one class only.
internal sealed class ParameterTypeReadFinder(IBranchTargetFinder branchTargets, ITypeComparisonFolder comparisons) : IParameterTypeReadFinder
{
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));
    private readonly ITypeComparisonFolder _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public ParameterTypeReads Find(ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known)
    {
        ArgumentNullException.ThrowIfNull(known);
        var parameters = new HashSet<int>();
        ImmutableArray<CilInstruction>.Builder? named = null;
        if (known.Any(static constant => constant is ScalarConstant.ExactObject))
        {
            IReadOnlySet<int>? targets = null;
            for (var position = 1; position < instructions.Length; position++)
            {
                if (instructions[position] is not { Operation: CilOperation.GetObjectType, Operand: CilOperand.None } getType ||
                    instructions[position - 1] is not { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } ||
                    (uint)(argument - receiver) >= (uint)known.Length ||
                    known[argument - receiver] is not ScalarConstant.ExactObject { Type: var type })
                {
                    continue;
                }
                targets ??= _branchTargets.Find(instructions);
                if (targets.Contains(getType.Offset)) continue;
                named ??= instructions.ToBuilder();
                named[position] = getType with { Operand = new CilOperand.ExactType(type) };
                _comparisons.Fold(instructions, named, position, type, targets);
                parameters.Add(argument - receiver);
            }
        }
        var replacements = new Dictionary<int, CilInstruction>();
        for (var position = 0; named is not null && position < instructions.Length; position++)
        {
            if (!ReferenceEquals(named[position], instructions[position])) replacements.Add(position, named[position]);
        }
        return new(replacements, parameters);
    }
}
