// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;

namespace NetWasm.Compiler.ProgramCopies;

internal interface IClosedFolderChecker
{
    /// <summary>Whether a folder belongs to this user, the system or administrators, and nobody else may use it.</summary>
    bool Check(DirectoryInfo folder);
}
