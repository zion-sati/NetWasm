// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Sdk.Pack.Diagnostics;

// The error a pack task logs for an exception it caught. A pack exception is a deliberate failure, so its code and safe
// message say all, but the exception it wraps, if a caught one caused it, follows whole. Any other exception is a
// defect, so its whole text follows the task's fixed sentence. Whole means its stack trace on the lines after the
// error's, as nwc reports a compiler defect (NW1011), so build logs and failure reports keep the frames with the error.
internal static class PackTaskErrorText
{
    public static string For(NetWasmPackErrorCode code, string message, Exception exception) => exception switch
    {
        NetWasmPackException { InnerException: null } => $"{code}: {message}",
        NetWasmPackException wrapper => $"{code}: {message} {wrapper.InnerException}",
        _ => $"{code}: {message} {exception}",
    };
}
