// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System;

// Ends the program at once: Wasm's unreachable.
internal static class TrapRuntime
{
    [MethodImpl(MethodImplOptions.InternalCall)]
    internal static extern void Trap();
}
