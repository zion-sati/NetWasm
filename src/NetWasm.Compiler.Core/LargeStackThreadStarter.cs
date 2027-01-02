// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;

namespace NetWasm.Compiler.Core;

public sealed class LargeStackThreadStarter : ILargeStackThreadStarter
{
    public const int StackSize = 256 * 1024 * 1024;

    // Unsafe: without the execution context of the call that starts it. Started with it, the thread would keep it, and
    // the compilation it belongs to, for as long as the process runs, and hand it to work whose caller suppressed flow.
    public void Start(Action work) => new Thread(new ThreadStart(work), StackSize)
    {
        IsBackground = true,
        Name = "NetWasm compiler worker",
    }.UnsafeStart();
}
