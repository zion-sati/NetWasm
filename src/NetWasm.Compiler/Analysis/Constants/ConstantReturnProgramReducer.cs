// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A call to a method every return of which returns the same constant (IConstantReturnFinder) keeps the call, for
// what it does (its argument checks, its stores through out parameters, its exceptions), and its caller reads the
// constant in place of the result, so the branches the result decides fold: System.Text.Json's
// CreateFromAttributeDeclarations returns null once no type declares a polymorphic base, and IsEmpty true once no
// derived type is listed. Only a call that runs this body does: call, or callvirt of a method that is not virtual
// (callvirt then only checks for null). A call whose result is dropped already (as this rewrite leaves it) is skipped,
// so the rewrite settles in one round.
internal sealed class ConstantReturnProgramReducer(IConstantReturnFinder returns, IMethodSpecializer rewrites)
    : IReachableProgramReducer
{
    private readonly IConstantReturnFinder _returns = returns ?? throw new ArgumentNullException(nameof(returns));
    private readonly IMethodSpecializer _rewrites = rewrites ?? throw new ArgumentNullException(nameof(rewrites));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName)
            .ToArray();
        var constants = new Dictionary<string, KnownConstant>(StringComparer.Ordinal);
        foreach (var body in bodies)
        {
            if (_returns.Find(body.Body) is { } returned) constants.Add(body.Method.CanonicalName, returned);
        }

        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        if (constants.Count == 0) return result.ToImmutable();
        foreach (var body in bodies)
        {
            var instructions = body.Body.Instructions;
            List<CilInstruction>[]? replacements = null;
            for (var index = 0; index < instructions.Length; index++)
            {
                if (Constant(instructions, index, constants) is not { } constant) continue;
                replacements ??= [.. instructions.Select(original => new List<CilInstruction> { original })];
                replacements[index] =
                [
                    instructions[index],
                    StaticFieldConstantLoads.Instruction(CilOperation.Pop, new CilOperand.None()),
                    constant.IsNull
                        ? StaticFieldConstantLoads.Instruction(CilOperation.LoadNull, new CilOperand.None())
                        : StaticFieldConstantLoads.Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(constant.Value)),
                ];
            }
            if (replacements is not null)
            {
                result.Add(body.Method.CanonicalName, _rewrites.Rewrite(RenumberedInstructions.Splice(body.Body, replacements)));
            }
        }
        return result.ToImmutable();
    }

    private static KnownConstant? Constant(
        ImmutableArray<CilInstruction> instructions, int index, Dictionary<string, KnownConstant> constants) =>
        instructions[index] is
        {
            Operation: CilOperation.Call or CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value: var callee },
        } &&
        (instructions[index].Operation == CilOperation.Call || !callee.Definition.IsVirtual) &&
        !(index + 1 < instructions.Length && instructions[index + 1].Operation == CilOperation.Pop) &&
        constants.TryGetValue(callee.CanonicalName, out var constant)
            ? constant
            : null;
}
