// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ProgramCopies;

internal interface ILocalFolderChecker
{
    /// <summary>Whether a folder is on a disk of this machine.</summary>
    bool Check(string folder);
}
