// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.JavaScript;

namespace System.Runtime.CompilerServices
{
    // The engine's stack, which Wasm code can't read and whose exhaustion Wasm code can't catch. A JavaScript host can:
    // stack_headroom_checks tries to use the room RuntimeHelpers.TryEnsureSufficientExecutionStack promises, as
    // NativeAOT's MinExecutionStackSize for 32-bit targets (64 KiB), and reports whether the engine refused. Trying
    // costs about as much as the room tried, so far from the limit the host vouches for the next checks too (a
    // recursion that checks at every level then asks once in that many levels); near it, every check asks.
    internal static class EngineStack
    {
        private const string Module = "netwasm.host.v1";

        private static int s_vouchedChecks;

        internal static bool HasHeadroom()
        {
            if (s_vouchedChecks > 0)
            {
                s_vouchedChecks--;
                return true;
            }
            int checks = HeadroomChecks();
            if (checks < 0)
            {
                return false;
            }
            s_vouchedChecks = checks;
            return true;
        }

        // The further checks that may pass without asking, or -1 when the engine's stack lacks the headroom.
        [JSImport("stack_headroom_checks", Module)]
        private static extern int HeadroomChecks();
    }
}
