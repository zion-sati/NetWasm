// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

// What a file operation in a directory that builds share may meet.
internal static class WasmToolsCacheFailures
{
    // A file another build removed or is replacing, or one this build may not change.
    public static bool IsFileSystemFailure(Exception exception) =>
        exception is System.IO.IOException or UnauthorizedAccessException;

    // Builds share the directory, so a file another build removed or is replacing, or one this build may not
    // change, is left as it is.
    public static bool Tolerate(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception exception) when (IsFileSystemFailure(exception))
        {
            return false;
        }
    }
}
