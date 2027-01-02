// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// Where a local holds a box on some paths and another object on others, the struct gets a local of its own, and one more says
// which of the two there is. Each call and each test for null asks it first, and a call goes to the struct's own method or
// to the object's.
internal sealed class ChosenBoxRewriter(IBoxedLocalFinder boxes) : INonEscapingAllocationReplacer
{
    private readonly IBoxedLocalFinder _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // Each round leaves a type less in each local.
        while (_boxes.Find(body) is { IsEmpty: false } found) body = Replaced(body, found);
        return body;
    }

    private static CilMethodBody Replaced(CilMethodBody body, ImmutableArray<BoxedLocal> found)
    {
        var instructions = body.Instructions;
        var types = body.LocalSignatureTypes.ToBuilder();
        List<CilInstruction>[] replacements = [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
        foreach (var local in found)
        {
            var (value, isBox) = (new CilOperand.Index(types.Count), new CilOperand.Index(types.Count + 1));
            types.Add(local.Type);
            types.Add(CliTypeIdentity.Primitive("i4", CliValueKind.I4));
            foreach (var box in local.Boxes)
            {
                replacements[box] = [New(CilOperation.StoreLocal, value), Number(1)];
                // The object before it is held no longer, and a round after this one sees that there is none of its type.
                replacements[box + 1] = [New(CilOperation.StoreLocal, isBox), New(CilOperation.LoadNull, new CilOperand.None()), instructions[box + 1]];
            }
            // What is loaded for these is stored as it was, null too.
            foreach (var store in local.Others.Concat(local.Nulls.Select(static none => none + 1)))
            {
                replacements[store].AddRange([Number(0), New(CilOperation.StoreLocal, isBox)]);
            }
            foreach (var test in local.Tests)
            {
                var branch = instructions[test + 1];
                var whereSet = branch.Operation == CilOperation.BranchIfTrue ? branch.Operand : new CilOperand.BranchTarget(branch.NextOffset);
                replacements[test] = [New(CilOperation.LoadLocal, isBox), New(CilOperation.BranchIfTrue, whereSet), instructions[test]];
            }
            foreach (var (load, method) in local.Calls)
            {
                replacements[load] =
                [
                    New(CilOperation.LoadLocal, isBox),
                    New(CilOperation.BranchIfFalse, RenumberedInstructions.Local(5)),
                    New(CilOperation.LoadLocalAddress, value),
                    instructions[load + 1] with { Operation = CilOperation.Call, Operand = new CilOperand.MethodInstance(method) },
                    New(CilOperation.Branch, new CilOperand.BranchTarget(instructions[load + 1].NextOffset)),
                    instructions[load],
                ];
            }
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            LocalSignatureTypes = types.ToImmutable(),
            Locals = [.. types.Select(static type => type.StackKind)],
        };
    }

    private static CilInstruction Number(int value) => New(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction New(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
