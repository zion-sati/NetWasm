// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// NetWasm's counterpart of the System.Native call that dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce's
// DateTime.Unix.cs makes (src/libraries/Common/src/Interop/Unix/System.Native/Interop.GetSystemTimeAsTicks.cs), with
// its name, type and result, so DateTime.Unix.cs ports unchanged: the system clock's time in 100-nanosecond ticks since
// the Unix epoch, from WASI's wall clock through the platform's clock service.

using System.Runtime.InteropServices;

namespace System
{
    internal static partial class Interop
    {
        internal static partial class Sys
        {
            internal static long GetSystemTimeAsTicks() => PlatformServices.Clock.GetUtcNow().Ticks - DateTime.UnixEpochTicks;
        }
    }
}
