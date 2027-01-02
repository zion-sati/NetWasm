// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System;

internal static class GCFinalizerRuntime
{
    [MethodImpl(MethodImplOptions.InternalCall)]
    internal static extern void WaitForPending();

    // Runs the finalizers a collection has queued, as Mono's single-threaded runtime runs them from its event loop: the
    // command world's event loop calls it every few dozen work items, so a program that keeps working without returning
    // to its host still finalizes, and frees, what it drops. A program with no finalizable type compiles it to nothing.
    [MethodImpl(MethodImplOptions.InternalCall)]
    internal static extern void RunQueued();
}
