// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Sidecars
{
    using System.Runtime.InteropServices.JavaScript;

    // The host's service, in a file of its own so that CoreLib's desktop tests can stand in for the host.
    internal sealed unsafe partial class HostSidecarFileReader
    {
        // The length of the program's symbols file of a kind (SymbolSidecar), or -1 without one. Copies it to an address
        // other than zero, which has room for all of it. The compiler knows that this service never fails.
        [JSImport("symbols_read", "netwasm.host.v1")]
        private static extern int ReadSymbols(int kind, nint address);
    }
}
