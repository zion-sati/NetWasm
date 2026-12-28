// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The stop put after a call that never returns: a throw that never runs, once the call's result is popped and a null pushed.
// NonReturningCallRewriter puts one after a call of a method that never returns, and WithheldCodeCutter after a call that no
// value of the program returns from. The finished program is checked for a value that does return from one, so such a call stays
// as it is: that no object reaches it is known only from the call.
internal static class CallStops
{
    public static CilOperand.NeverRuns? After(CilMethodBody body, int call)
    {
        var next = call + 1;
        while (next < body.Instructions.Length &&
            body.Instructions[next].Operation is CilOperation.Pop or CilOperation.LoadNull or CilOperation.Nop)
        {
            next++;
        }
        return next < body.Instructions.Length && body.Instructions[next] is { Operation: CilOperation.Throw, Operand: CilOperand.NeverRuns stop }
            ? stop
            : null;
    }
}
