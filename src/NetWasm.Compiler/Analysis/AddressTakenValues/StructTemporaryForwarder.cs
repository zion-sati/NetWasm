// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface IStructTemporaryForwarder
{
    CilMethodBody Forward(CilMethodBody body);
}

// A struct local that only carries one value to the instruction after its store (IStructTemporaryFinder) holds nothing
// the evaluation stack cannot, as RyuJIT forwards a struct copy: its store, read and clears become nops, keeping every
// offset, and the value stays on the stack for the read's consumer. A struct local lives in frame memory, where no Wasm
// pass removes a dead copy; a primitive or vector local is a Wasm local, which Binaryen forwards. Off where struct
// locals are not replaced, as the scalar replacer and the view retyper beside it are.
internal sealed class StructTemporaryForwarder(IStructTemporaryFinder temporaries, bool enabled) : IStructTemporaryForwarder
{
    private readonly IStructTemporaryFinder _temporaries = temporaries ?? throw new ArgumentNullException(nameof(temporaries));

    public CilMethodBody Forward(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var carried = _temporaries.Find(body);
        if (carried.IsEmpty) return body;
        var rewritten = body.Instructions.ToBuilder();
        foreach (var index in carried)
        {
            rewritten[index] = rewritten[index] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        }
        return body with { Instructions = rewritten.ToImmutable() };
    }
}
