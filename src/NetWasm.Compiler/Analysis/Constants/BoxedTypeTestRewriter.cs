// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Constants;

// `value is int number` on a type parameter compiles to box, isinst and
// unbox.any, `value is IFormattable` to box, isinst and a branch, and a
// pattern that names the object, as `value switch { Array array => ... }`, to
// box, isinst, a store to the pattern's local and a branch on it. Once the
// parameter is a value type, the boxed object is never visible to anything
// else: a test of it gives the answer the runtime test gives for its type, and
// unboxing it yields the value again, so neither needs an allocation. A named
// object that fails the test is null, so its local needs no box either; one
// that passes keeps its box, which the pattern's arm reads. A nullable boxes to
// null or to its underlying type, so where that type passes a test, the test's
// answer is whether the nullable has a value.
internal sealed class BoxedTypeTestRewriter(
    IControlFlowGraphBuilder graphs,
    INullableTypeResolver nullableTypes,
    ITypeRelationshipClassifier relationships,
    IBoxPresenceReader presences,
    IBoxedNullTestFolder nullTests) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));
    private readonly ITypeRelationshipClassifier _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly IBoxPresenceReader _presences = presences ?? throw new ArgumentNullException(nameof(presences));
    private readonly IBoxedNullTestFolder _nullTests = nullTests ?? throw new ArgumentNullException(nameof(nullTests));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var graph = _graphs.Build(body);
        var rewritten = body.Instructions.ToDictionary(instruction => instruction.Offset);
        var changed = false;
        foreach (var block in graph.Blocks)
        {
            var operations = block.Instructions.Where(instruction => instruction.Operation != CilOperation.Nop).ToImmutableArray();
            for (var index = 0; index + 2 < operations.Length; index++)
            {
                if (_presences.Read(operations, index) is not { } boxed ||
                    operations[index] is not { Operand: CilOperand.TypeIdentity { Value: var type } } box ||
                    operations[index + 1] is not { Operand: CilOperand.TypeIdentity { Value: var tested } } test ||
                    tested.ContainsGenericParameters)
                {
                    continue;
                }
                var consumer = operations[index + 2];
                if (test.Operation == CilOperation.UnboxAny && tested.Equals(type))
                {
                    rewritten[box.Offset] = Nop(box);
                    rewritten[test.Offset] = Nop(test);
                }
                else if (test.Operation == CilOperation.IsInstance && tested.Equals(type) &&
                    consumer is { Operation: CilOperation.UnboxAny, Operand: CilOperand.TypeIdentity { Value: var unboxed } } && unboxed.Equals(type))
                {
                    rewritten[box.Offset] = Nop(box);
                    rewritten[test.Offset] = Nop(test);
                    rewritten[consumer.Offset] = Nop(consumer);
                }
                else if (test.Operation != CilOperation.IsInstance)
                {
                    continue;
                }
                else
                {
                    var passing = Passes(type, tested) ? boxed : new BoxPresence.Never();
                    if (_nullTests.TryFold(operations, index, index + 2, passing, rewritten)) rewritten[test.Offset] = Nop(test);
                    else if (!TryFoldNamedObject(operations, index, passing, rewritten)) continue;
                }
                changed = true;
            }
        }

        return changed ? body with { Instructions = [.. body.Instructions.Select(instruction => rewritten[instruction.Offset])] } : body;
    }

    // The branch on a pattern's local that holds the tested object. Where only the value tells, the box stays.
    private static bool TryFoldNamedObject(
        ImmutableArray<CilInstruction> operations, int box, BoxPresence passing, Dictionary<int, CilInstruction> rewritten)
    {
        if (passing is BoxPresence.WhenSet || box + 4 >= operations.Length ||
            operations[box + 2] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } ||
            operations[box + 3] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var reloaded } } reload ||
            reloaded != local ||
            operations[box + 4] is not { Operation: CilOperation.BranchIfTrue or CilOperation.BranchIfFalse } branch)
        {
            return false;
        }
        var passes = passing is BoxPresence.Always;
        if (!passes)
        {
            var test = operations[box + 1];
            rewritten[operations[box].Offset] = operations[box] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
            rewritten[test.Offset] = test with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() };
        }
        rewritten[reload.Offset] = Nop(reload);
        rewritten[branch.Offset] = branch.Operation == CilOperation.BranchIfTrue == passes
            ? branch with { Operation = CilOperation.Branch }
            : Nop(branch);
        return true;
    }

    // The runtime test admits the types the classifier relates to the target,
    // with a nullable on either side standing for its underlying type.
    private bool Passes(CliTypeIdentity type, CliTypeIdentity tested)
    {
        var boxed = _nullableTypes.Resolve(type) ?? type;
        var target = _nullableTypes.Resolve(tested) ?? tested;
        return target.Equals(boxed) || _relationships.Classify(boxed, target).IsAssignmentCompatible;
    }

    private static CilInstruction Nop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
}
