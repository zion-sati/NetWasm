// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.MsBuild;

/// <summary>Leaves nwc's arguments for the edits after a build. The build itself does not need them.</summary>
internal static class EditArgumentsWriter
{
    /// <returns>Why there are none now, or null. Those of an earlier build are gone then, unless nothing can delete them.</returns>
    public static string? Write(string path, string arguments)
    {
        try
        {
            File.Delete(path);
            var part = path + ".new";
            File.WriteAllText(part, arguments);
            // A later build that has nothing for nwc to do takes the file as it is, so it is there whole or not at all.
            File.Move(part, path, overwrite: true);
            return null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return failure.Message;
        }
    }
}
