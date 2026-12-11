// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System;

// NetWasm: the report of a call that met a target the compiler's analysis ruled out
// (RuntimeExceptionHelpers.ReportDispatchMiss). The compiler lowers this declaration directly to the runtime's
// report_dispatch_miss ABI import, which writes one line to standard error with no managed formatting or stream, so
// a program that can reach a miss carries only that line and no stream writer for it.
internal static class DispatchMissRuntime
{
    [MethodImpl(MethodImplOptions.InternalCall)]
    internal static extern void Report();
}
