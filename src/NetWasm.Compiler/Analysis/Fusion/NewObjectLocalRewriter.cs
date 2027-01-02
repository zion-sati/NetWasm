// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Object replacement, and the rules that know a local's exact class, start from `newobj; stloc`. A new object used straight
// from the stack, as the receiver of the next call in a chain or by a dup, is stored to a local of its own and loaded from
// it, once for each value a dup left. A dup that other paths reach takes their values too, so it stays, and copies the
// loaded one. An object thrown or returned escapes, and stays as it is.
internal sealed class NewObjectLocalRewriter(
    INonFallthroughEntryFinder entries,
    IReplaceableConstructionReader constructions) : IMethodRewriteRule
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var types = new List<CliTypeIdentity>();
        List<CilInstruction>[]? replacements = null;
        IReadOnlySet<int>? joins = null;
        for (var index = 0; index + 1 < instructions.Length; index++)
        {
            if (instructions[index + 1].Operation is CilOperation.StoreLocal or CilOperation.Throw or CilOperation.Return ||
                _constructions.Read(instructions[index]) is not { } construction)
            {
                continue;
            }
            var local = new CilOperand.Index(body.Locals.Length + types.Count);
            types.Add(construction.Type);
            var load = instructions[index] with { Operation = CilOperation.LoadLocal, Operand = local };
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            replacements[index].AddRange([load with { Operation = CilOperation.StoreLocal }, load]);
            if (instructions[index + 1].Operation == CilOperation.Duplicate &&
                !(joins ??= _entries.Find(body)).Contains(instructions[index + 1].Offset))
            {
                replacements[index + 1] = [load];
            }
        }
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with
            {
                Locals = body.Locals.AddRange(types.Select(static _ => CliValueKind.ManagedReference)),
                LocalSignatureTypes = body.LocalSignatureTypes.AddRange(types),
            };
    }
}
