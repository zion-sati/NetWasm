// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// A box only its local has becomes a struct local, and its calls the struct's own: the enumerator of a List read as an
// IEnumerable<T>. Another local says whether it is null, which the finally of a foreach tests.
internal sealed class BoxedLocalRewriter(IBoxedLocalFinder boxes) : IMethodRewriteRule
{
    private readonly IBoxedLocalFinder _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var found = _boxes.Find(body);
        if (found.IsEmpty) return body;
        var types = body.LocalSignatureTypes.ToBuilder();
        List<CilInstruction>[] replacements = [.. body.Instructions.Select(static instruction => new List<CilInstruction> { instruction })];
        foreach (var local in found)
        {
            var (value, isSet) = (new CilOperand.Index(types.Count), new CilOperand.Index(types.Count + 1));
            types.Add(local.Type);
            types.Add(CliTypeIdentity.Primitive("i4", CliValueKind.I4));
            // The store after each stores what says whether the local is null now.
            foreach (var box in local.Boxes) replacements[box] = [New(CilOperation.StoreLocal, value), New(CilOperation.LoadInt32, new CilOperand.ConstantI4(1))];
            foreach (var none in local.Nulls) replacements[none] = [New(CilOperation.LoadInt32, new CilOperand.ConstantI4(0))];
            foreach (var stored in local.Boxes.Concat(local.Nulls)) replacements[stored + 1] = [New(CilOperation.StoreLocal, isSet)];
            foreach (var test in local.Tests) replacements[test] = [New(CilOperation.LoadLocal, isSet)];
            foreach (var (load, method) in local.Calls)
            {
                replacements[load] = [New(CilOperation.LoadLocalAddress, value)];
                replacements[load + 1] = [body.Instructions[load + 1] with { Operation = CilOperation.Call, Operand = new CilOperand.MethodInstance(method) }];
            }
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            LocalSignatureTypes = types.ToImmutable(),
            Locals = [.. types.Select(static type => type.StackKind)],
        };
    }

    private static CilInstruction New(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
