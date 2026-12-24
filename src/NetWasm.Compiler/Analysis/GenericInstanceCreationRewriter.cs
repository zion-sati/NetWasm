// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// RuntimeType.CreateInstanceForAnotherGenericParameter(typeof(G<>), typeof(T)) (and with a second argument, typeof(U))
// constructs G<T> (G<T, U>) through its public parameterless constructor, as Mono's does: upstream chooses a sort
// helper and a default comparer this way. Where every type is a constant, the arguments are closed and meet G's
// constraints, and G is a class with that constructor, the call becomes the construction itself; any other call is
// left to the method, which has no type to make at run time. An argument a branch already ruled out (the guard
// ClosedTypeAssignabilityRewriter folds) never meets the constraints it would have broken, so that call stays.
internal sealed class GenericInstanceCreationRewriter(
    IControlFlowGraphBuilder graphs,
    IGenericCreationCallClassifier calls,
    IGenericCreationArgumentReader arguments,
    IGenericInstanceConstructorResolver constructors) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IGenericCreationCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IGenericCreationArgumentReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IGenericInstanceConstructorResolver _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(static instruction => instruction.Operation == CilOperation.MaterializeType))
        {
            return body;
        }

        var graph = _graphs.Build(body);
        var rewritten = body.Instructions.ToDictionary(instruction => instruction.Offset);
        var changed = false;
        foreach (var block in graph.Blocks)
        {
            var operations = block.Instructions.Where(instruction => instruction.Operation != CilOperation.Nop).ToArray();
            for (var index = 0; index < operations.Length; index++)
            {
                if (!_calls.IsCreation(operations[index]) ||
                    _arguments.Read(operations, index) is not { } creation ||
                    _constructors.Resolve(creation.Types) is not { } constructor)
                {
                    continue;
                }

                for (var input = creation.Start; input < index; input++)
                {
                    var instruction = operations[input];
                    rewritten[instruction.Offset] = instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
                }
                rewritten[operations[index].Offset] = operations[index] with
                {
                    Operation = CilOperation.NewObject,
                    Operand = new CilOperand.MethodInstance(constructor),
                };
                changed = true;
            }
        }

        return changed ? body with { Instructions = [.. body.Instructions.Select(instruction => rewritten[instruction.Offset])] } : body;
    }
}
