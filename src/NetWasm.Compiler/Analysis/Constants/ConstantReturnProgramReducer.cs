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
// (callvirt then only checks for null). A call whose result is dropped already (as this rewrite leaves it) is skipped.
// A caller the rewrite leaves returning a constant of its own is found here too, and its callers rewritten in turn, one
// wave of callers after another through an index of each method's callers built once, so a chain of methods each
// returning the next one's result settles in one round, not one round (a rebuild of the whole program) per method.
// Each wave rewrites a caller once, for every callee then known.
internal sealed class ConstantReturnProgramReducer(IConstantReturnFinder returns, IMethodSpecializer rewrites)
    : IReachableProgramReducer
{
    private readonly IConstantReturnFinder _returns = returns ?? throw new ArgumentNullException(nameof(returns));
    private readonly IMethodSpecializer _rewrites = rewrites ?? throw new ArgumentNullException(nameof(rewrites));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var methods = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName)
            .ToArray();
        var constants = new Dictionary<string, KnownConstant>(StringComparer.Ordinal);
        foreach (var method in methods)
        {
            if (_returns.Find(method.Body) is { } returned) constants.Add(method.Method.CanonicalName, returned);
        }

        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        if (constants.Count == 0) return result.ToImmutable();
        var bodies = methods.Select(static method => method.Body).ToArray();
        var callers = Callers(bodies);
        var wave = constants.Keys.ToList();
        while (wave.Count > 0)
        {
            var next = new List<string>();
            // The callers of this wave's methods, each once, in the program's order.
            foreach (var caller in wave.SelectMany(callee => callers.GetValueOrDefault(callee) ?? []).Distinct().Order())
            {
                if (Rewrite(bodies[caller], constants) is not { } rewritten) continue;
                bodies[caller] = rewritten;
                var name = methods[caller].Method.CanonicalName;
                result[name] = rewritten;
                if (!constants.ContainsKey(name) && _returns.Find(rewritten) is { } returned)
                {
                    constants.Add(name, returned);
                    next.Add(name);
                }
            }
            wave = next;
        }
        return result.ToImmutable();
    }

    // Each method's callers that run its body, by their index among the bodies.
    private static Dictionary<string, List<int>> Callers(CilMethodBody[] bodies)
    {
        var callers = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (var index = 0; index < bodies.Length; index++)
        {
            foreach (var instruction in bodies[index].Instructions)
            {
                if (Callee(instruction) is not { } callee) continue;
                if (!callers.TryGetValue(callee.CanonicalName, out var list)) callers.Add(callee.CanonicalName, list = []);
                if (list.Count == 0 || list[^1] != index) list.Add(index);
            }
        }
        return callers;
    }

    // The body with every call to a constant's method not yet followed by pop rewritten, or null for none.
    private CilMethodBody? Rewrite(CilMethodBody body, Dictionary<string, KnownConstant> constants)
    {
        var instructions = body.Instructions;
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
        return replacements is null ? null : _rewrites.Rewrite(RenumberedInstructions.Splice(body, replacements));
    }

    // The method a call runs the body of: call, or callvirt of a method that is not virtual.
    private static MethodInstanceModel? Callee(CilInstruction instruction) =>
        instruction is
        {
            Operation: CilOperation.Call or CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value: var callee },
        } && (instruction.Operation == CilOperation.Call || !callee.Definition.IsVirtual)
            ? callee
            : null;

    private static KnownConstant? Constant(
        ImmutableArray<CilInstruction> instructions, int index, Dictionary<string, KnownConstant> constants) =>
        Callee(instructions[index]) is { } callee &&
        !(index + 1 < instructions.Length && instructions[index + 1].Operation == CilOperation.Pop) &&
        constants.TryGetValue(callee.CanonicalName, out var constant)
            ? constant
            : null;
}
