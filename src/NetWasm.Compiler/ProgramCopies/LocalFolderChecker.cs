// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.ProgramCopies;

internal sealed class LocalFolderChecker : ILocalFolderChecker
{
    public bool Check(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        try
        {
            return new DriveInfo(folder).DriveType == DriveType.Fixed;
        }
        // \\server\share has no drive.
        catch (ArgumentException)
        {
            return false;
        }
    }
}
