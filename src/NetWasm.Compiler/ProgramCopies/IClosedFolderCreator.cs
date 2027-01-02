// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;

namespace NetWasm.Compiler.ProgramCopies;

internal interface IClosedFolderCreator
{
    /// <summary>Creates a folder for this user, the system and administrators, which takes over nothing from the one above.</summary>
    void Create(DirectoryInfo folder);
}
