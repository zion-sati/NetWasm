// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

internal sealed class BoxedReceiverSplicer : IBoxedReceiverSplicer
{
    // The box becomes a store to a new local and that local's address, the cast
    // goes, and the call gains the constrained prefix the receiver now needs.
    // Every other instruction stays as it is, with all it carries: a lowered
    // runtime-async method's suspension return stays one.
    public CilMethodBody Splice(CilMethodBody body, IReadOnlyList<BoxedReceiverSite> sites)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(sites);
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        List<CilInstruction>[] replacements =
            [.. body.Instructions.Select(static instruction => new List<CilInstruction> { instruction })];
        foreach (var site in sites)
        {
            var copy = new CilOperand.Index(localTypes.Count);
            localTypes.Add(site.Type);
            replacements[site.Box] =
            [
                new CilInstruction(0, 1, CilOperation.StoreLocal, copy),
                new CilInstruction(0, 1, CilOperation.LoadLocalAddress, copy),
            ];
            if (site.Cast is { } cast)
            {
                replacements[cast] = [new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None())];
            }
            replacements[site.Call] =
            [
                new CilInstruction(0, 1, CilOperation.Constrained, new CilOperand.TypeIdentity(site.Type)),
                body.Instructions[site.Call],
            ];
        }

        return RenumberedInstructions.Splice(body, replacements) with
        {
            LocalSignatureTypes = localTypes.ToImmutable(),
            Locals = [.. localTypes.Select(type => type.StackKind)],
        };
    }
}
