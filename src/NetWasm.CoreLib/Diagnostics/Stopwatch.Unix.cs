// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Diagnostics/Stopwatch.Unix.cs
// NetWasm: GetTimestamp reads WASI's monotonic clock (nanoseconds, as the Unix one) through the platform services.

namespace System.Diagnostics
{
    public partial class Stopwatch
    {
        private static long GetFrequency()
        {
            const long SecondsToNanoSeconds = 1000000000;
            return SecondsToNanoSeconds;
        }

#if NETWASM
        // NetWasm: the timestamp is WASI's monotonic clock in nanoseconds, read through the platform services.
        public static long GetTimestamp() => Runtime.InteropServices.PlatformServices.Clock.GetTimestamp();
#else
        public static long GetTimestamp() => Interop.Sys.GetTimestamp();
#endif
    }
}
