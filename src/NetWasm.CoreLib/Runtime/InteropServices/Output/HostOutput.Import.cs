// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Output;

using System.Runtime.InteropServices.JavaScript;

// The host's service, in a file of its own so that CoreLib's desktop tests can stand in for the host.
internal static unsafe partial class HostOutput
{
    // The compiler knows that this service never fails (JavaScriptDirectImport.NeverFails).
    [JSImport("output_write", "netwasm.host.v1")]
    private static extern void WriteOutput(int stream, nint address, int length);
}
