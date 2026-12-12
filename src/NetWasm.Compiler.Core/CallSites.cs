// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

// The keys that name a call of the program as read (CilInstruction.CallSite), so that the copies the optimizer makes of
// one call (a loop's versions, an unrolled loop's iterations, a cloned finally) are known as that one call. A key is
// unique within the function a method compiles to: a call the method's IL makes is keyed by its IL offset, the same in
// the method's loop twin, which compiles the same IL; a call an inlined body makes is keyed by the call it was inlined
// at and its own key, so each inlined instance of a callee has calls of its own. 0 names no call.
public static class CallSites
{
    // The call at an IL offset of the method's body.
    public static long Decoded(int offset) => (long)offset + 1;

    // The call an inlined body makes, inlined at a call: none unless both are known. Inlined keys have the top bit set,
    // so none is the key of a call the method makes itself.
    public static long Inlined(long call, long callee) =>
        call == 0 || callee == 0 ? 0 : (long)(Mix(Mix((ulong)call) ^ (ulong)callee) | 1UL << 63);

    // SplitMix64's finalizer: every bit of the result depends on every bit of the value.
    private static ulong Mix(ulong value)
    {
        value += 0x9E3779B97F4A7C15;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EB;
        return value ^ (value >> 31);
    }
}
