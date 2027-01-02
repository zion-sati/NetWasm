// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Output;

// Hands what a program writes to the JavaScript host that NetWasm wrote for it. That host takes every write at once and
// copies the bytes before it returns, so there is no stream to open, wait for or close. A reader that has gone away is the
// host's to know: as with a closed pipe, .NET's console does not report it.
internal static unsafe partial class HostOutput
{
    // The descriptors of the two streams.
    internal const int StandardOutput = 1;
    internal const int StandardError = 2;

    internal static void Write(int stream, ReadOnlySpan<byte> contents)
    {
        if (contents.Length == 0)
        {
            return;
        }

        // The host runs no managed code before it returns, so nothing moves the bytes.
        fixed (byte* address = contents)
        {
            WriteOutput(stream, (nint)address, contents.Length);
        }
    }
}
