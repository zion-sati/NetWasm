// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Constants;

// typeof(A).IsAssignableFrom(typeof(B)) and typeof(B).IsAssignableTo(typeof(A)), for closed A and B, fold to what
// Type.IsAssignableFrom computes at run time, as the JIT folds them: the same type, object from an interface, or B's own
// relationship to A, the one its casting lists record. A method closed over T then keeps only the branch its T takes
// (upstream's "if (typeof(IComparable<T>).IsAssignableFrom(typeof(T)))" in Mono's choice of a sort helper). A pair the
// run time answers otherwise is left to it: a Nullable<T> A, a shared array B, a generic definition, and a pointer,
// by-reference or function pointer type.
internal sealed class ClosedTypeAssignabilityRewriter(
    IControlFlowGraphBuilder graphs,
    ICalledMethodResolver calledMethods,
    ISymbolFormatter symbols,
    ITypeDefinitionResolver definitions,
    ITypeRelationshipClassifier relationships,
    IClosedTypeIdentityComparer types,
    INullableTypeResolver nullableTypes) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ITypeDefinitionResolver _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly ITypeRelationshipClassifier _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly IClosedTypeIdentityComparer _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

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
            for (var index = 4; index < operations.Length; index++)
            {
                if (operations[index - 4] is not { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity first } ||
                    operations[index - 3].Operation != CilOperation.MaterializeType ||
                    operations[index - 2] is not { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity second } ||
                    operations[index - 1].Operation != CilOperation.MaterializeType ||
                    Direction(operations[index]) is not { } from)
                {
                    continue;
                }

                // IsAssignableFrom's receiver is the target; IsAssignableTo's argument is.
                var (target, candidate) = from ? (first.Value, second.Value) : (second.Value, first.Value);
                if (Answer(target, candidate) is not { } assignable)
                {
                    continue;
                }

                for (var input = index - 4; input < index; input++)
                {
                    var instruction = operations[input];
                    rewritten[instruction.Offset] = instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
                }
                rewritten[operations[index].Offset] = operations[index] with
                {
                    Operation = CilOperation.LoadInt32,
                    Operand = new CilOperand.ConstantI4(assignable ? 1 : 0),
                };
                changed = true;
            }
        }

        return changed ? body with { Instructions = [.. body.Instructions.Select(instruction => rewritten[instruction.Offset])] } : body;
    }

    // Type.IsAssignableFrom's body: the same type, object from an interface, then the candidate's casting lists.
    private bool? Answer(CliTypeIdentity target, CliTypeIdentity candidate)
    {
        if (!Answerable(target) || !Answerable(candidate) || _nullableTypes.Resolve(target) is not null)
        {
            return null;
        }
        if (_types.Compare(target, candidate) is { } same && same)
        {
            return true;
        }
        if (target.Shape is CliTypeShape.Primitive or CliTypeShape.Named &&
            _definitions.ResolveTypeIdentity(target).FullName == "System.Object" &&
            candidate.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
            _definitions.ResolveTypeIdentity(candidate).IsInterface)
        {
            return true;
        }
        var relationship = _relationships.Classify(candidate, target);
        return relationship.RequiresElementCheck ? null : relationship.IsAssignmentCompatible;
    }

    // A closed class, struct, interface, primitive, instantiation or array of them; a generic definition named by its
    // token (typeof(List<>)) is not.
    private bool Answerable(CliTypeIdentity type) =>
        !type.ContainsGenericParameters &&
        type.Shape switch
        {
            CliTypeShape.Primitive => type.CanonicalName != "primitive:typedref",
            CliTypeShape.Named => _definitions.ResolveTypeIdentity(type).GenericArity == 0,
            CliTypeShape.GenericInstantiation => true,
            CliTypeShape.SzArray or CliTypeShape.Array => Answerable(type.ElementType!),
            _ => false,
        };

    // true for Type.IsAssignableFrom(Type), false for Type.IsAssignableTo(Type), null for any other call.
    private bool? Direction(CilInstruction call)
    {
        if (call.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
            _calledMethods.Resolve(call) is not { Definition.IsStatic: false } method ||
            method.Definition.Name is not ("IsAssignableFrom" or "IsAssignableTo") ||
            method.Signature.ParameterSignatureTypes.Length != 1 ||
            _symbols.Format(method.Definition.DeclaringType) != "System.Type")
        {
            return null;
        }
        return method.Definition.Name == "IsAssignableFrom";
    }
}
