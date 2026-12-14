// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// RuntimeType.CreateInstanceForAnotherGenericParameter(typeof(G<>), typeof(T)) (and with a second argument, typeof(U))
// constructs G<T> (G<T, U>) through its public parameterless constructor, as Mono's does: upstream chooses a sort
// helper and a default comparer this way. Where every type is a constant, the arguments are closed and meet G's
// constraints, and G is a class with that constructor, the call becomes the construction itself; any other call is
// left to the method, which has no type to make at run time. An argument a branch already ruled out (the guard
// ClosedTypeAssignabilityRewriter folds) never meets the constraints it would have broken, so that call stays.
internal sealed class GenericInstanceCreationRewriter(
    IControlFlowGraphBuilder graphs,
    ICalledMethodResolver calledMethods,
    ISymbolFormatter symbols,
    ITypeDefinitionResolver definitions,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    IClosedGenericConstraintClassifier constraints) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ITypeDefinitionResolver _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly IClosedGenericConstraintClassifier _constraints = constraints ?? throw new ArgumentNullException(nameof(constraints));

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
                if (!IsCreation(operations[index]) ||
                    Arguments(operations, index) is not var (start, types) ||
                    Construction(types) is not { } constructor)
                {
                    continue;
                }

                for (var input = start; input < index; input++)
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

    private bool IsCreation(CilInstruction call) =>
        call.Operation == CilOperation.Call &&
        _calledMethods.Resolve(call) is { Definition: { IsStatic: true, Name: "CreateInstanceForAnotherGenericParameter" } } method &&
        method.Signature.ParameterSignatureTypes.Length == 3 &&
        _symbols.Format(method.Definition.DeclaringType) == "System.RuntimeType";

    // The three arguments, each a constant type (optionally cast to RuntimeType) and the last one possibly null, ending
    // right before the call: where they start, and the generic type with its one or two arguments.
    private static (int Start, ImmutableArray<CliTypeIdentity> Types)? Arguments(CilInstruction[] operations, int call)
    {
        var position = call;
        var types = new List<CliTypeIdentity>(3);
        for (var argument = 2; argument >= 0; argument--)
        {
            if (argument == 2 && position > 0 && operations[position - 1].Operation == CilOperation.LoadNull)
            {
                position--;
                continue;
            }
            if (position > 0 && operations[position - 1] is { Operation: CilOperation.CastClass, Operand: CilOperand.TypeIdentity cast } &&
                cast.Value.Shape == CliTypeShape.Named && cast.Value.FullName == "System.RuntimeType")
            {
                position--;
            }
            if (position < 2 ||
                operations[position - 1].Operation != CilOperation.MaterializeType ||
                operations[position - 2] is not { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity type })
            {
                return null;
            }
            position -= 2;
            types.Insert(0, type.Value);
        }
        return (position, [.. types]);
    }

    // The constructor of the closed type, where the definition is a class with a public parameterless constructor and
    // the arguments meet its constraints.
    private MethodInstanceModel? Construction(ImmutableArray<CliTypeIdentity> types)
    {
        var generic = types[0];
        var arguments = types[1..];
        if (generic.Shape != CliTypeShape.Named || arguments.Any(static argument => argument.ContainsGenericParameters))
        {
            return null;
        }
        var definition = _definitions.ResolveTypeIdentity(generic);
        if (definition.GenericArity != arguments.Length || definition.IsValueType || definition.IsInterface || definition.IsAbstract)
        {
            return null;
        }
        var closed = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(definition), arguments);
        var constructor = definition.Methods
            .Select(_methods.GetMethod)
            .SingleOrDefault(static method => method is { Name: ".ctor", IsStatic: false, IsPublic: true } &&
                method.Signature.ParameterTypes.IsEmpty);
        if (constructor is null || !_constraints.Satisfies(closed))
        {
            return null;
        }
        return _methodInstances.ResolveMethodInstance(
            constructor.Key.Assembly,
            constructor.Key.MetadataToken,
            _symbols.Format(constructor),
            0,
            new CliGenericContext(arguments, [])) with
        {
            DeclaringType = closed,
        };
    }
}
