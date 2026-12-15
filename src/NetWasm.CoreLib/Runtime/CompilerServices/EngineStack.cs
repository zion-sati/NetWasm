// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.JavaScript;

namespace System.Runtime.CompilerServices
{
    // The engine's stack, which Wasm code can't read and whose exhaustion Wasm code can't catch. A JavaScript host can:
    // stack_headroom_levels tries to use the room RuntimeHelpers.TryEnsureSufficientExecutionStack promises, as
    // NativeAOT's MinExecutionStackSize for 32-bit targets (64 KiB), and reports whether the engine refused. Trying
    // costs about as much as the room tried, so the host also says how many further levels of methods that check the
    // stack it has room for, at most 1 KiB each.
    //
    // The compiler counts those methods as they run, in the runtime: the rise is how many were entered since the host
    // last answered and are still running, each having checked the stack as it was entered. A check passes without
    // asking while the rise is within the levels the host vouched for, however often the same levels check, as
    // building a Regex does; a deeper one asks again. The count can't see stack used by code that never checks, such as
    // a method that recurses through a helper that checks and returns, or JavaScript calling back into .NET, so one
    // answer also expires after ChecksPerLevel checks for each level it vouched for: an answer near the limit, which
    // vouches for no level, for every further check.
    internal static class EngineStack
    {
        private const string Module = "netwasm.host.v1";

        // A check the count can't see stays within the 1 KiB a level may use at 256 bytes each, more than Regex used
        // between checks (137). Asking costs about 2 µs, so the 1,024 checks the host's largest answer allows spread it
        // to about 2 ns each.
        private const int ChecksPerLevel = 4;

        // The most levels an answer vouches for: the host's largest grant. A host's answer is not trusted beyond it, so
        // ChecksPerLevel times it can't overflow.
        private const int MaxVouchedLevels = 256;

        // The levels the last answer vouched for, or -1 when no answer vouches.
        private static int s_vouchedLevels = -1;
        private static int s_checksLeft;

        internal static bool HasHeadroom()
        {
            if ((int)DepthRise() <= s_vouchedLevels && --s_checksLeft >= 0)
            {
                return true;
            }
            int levels = Math.Min(HeadroomLevels(), MaxVouchedLevels);
            if (levels < 0)
            {
                s_vouchedLevels = -1;
                return false;
            }
            DepthAnchor();
            s_vouchedLevels = levels;
            s_checksLeft = levels * ChecksPerLevel;
            return true;
        }

        // The further levels of methods that check the stack the engine has room for, at most 1 KiB each, or -1 when
        // it lacks the headroom.
        [JSImport("stack_headroom_levels", Module)]
        private static extern int HeadroomLevels();

        // The runtime's count of running methods that check the stack, entered since the anchor.
        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern uint DepthRise();

        // Starts the rise from the current count.
        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern void DepthAnchor();
    }
}
