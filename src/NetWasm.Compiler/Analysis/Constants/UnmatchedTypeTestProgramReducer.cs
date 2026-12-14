// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// An isinst whose type test site matches no type the program allocates reads null for every object, as
// TypeTestInstructionEmitter emits a test with no matching types: the test becomes a pop of its value and a null, so
// the code only a passing test reaches goes, which the specializer removes. Type.FullName's shared array arm then
// goes from a program that makes no shared array type, and with it the shape reads that build the array's name.
internal sealed class UnmatchedTypeTestProgramReducer(IMethodSpecializer rewrites) : IReachableProgramReducer
{
    private readonly IMethodSpecializer _rewrites = rewrites ?? throw new ArgumentNullException(nameof(rewrites));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName, StringComparer.Ordinal))
        {
            var instructions = method.Body.Instructions;
            List<CilInstruction>[]? replacements = null;
            for (var index = 0; index < instructions.Length; index++)
            {
                if (instructions[index] is not { Operation: CilOperation.IsInstance } test ||
                    !program.TypeTestSites.TryGetValue($"{method.Method.CanonicalName}@{test.Offset:x8}", out var site) ||
                    !site.MatchingTypes.IsEmpty)
                {
                    continue;
                }
                replacements ??= [.. instructions.Select(original => new List<CilInstruction> { original })];
                replacements[index] =
                [
                    test with { Operation = CilOperation.Pop, Operand = new CilOperand.None() },
                    test with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() },
                ];
            }
            if (replacements is not null)
            {
                result.Add(method.Method.CanonicalName, _rewrites.Rewrite(RenumberedInstructions.Splice(method.Body, replacements)));
            }
        }
        return result.ToImmutable();
    }
}
