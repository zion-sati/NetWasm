// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// The code emitted since this was created or last taken, which leaves the rest as it was.
internal sealed class EmittedCode(ElementwiseVectorCode code)
{
    private readonly int _first = code.Code.Count;

    internal ImmutableArray<CilInstruction> Take()
    {
        var count = code.Code.Count - _first;
        ImmutableArray<CilInstruction> taken = [.. code.Code.GetRange(_first, count)];
        code.Code.RemoveRange(_first, count);
        return taken;
    }
}
