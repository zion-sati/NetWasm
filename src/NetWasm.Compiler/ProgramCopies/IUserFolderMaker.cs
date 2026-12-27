// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ProgramCopies;

internal interface IUserFolderMaker
{
    /// <summary>
    /// Makes a folder below the user's own one that only this user, the system and administrators can use. False where that can't
    /// be: the user has no such folder, it is on a network or can't be written to, the folder is somebody else's or open to others,
    /// or it or one between the two is a link.
    /// </summary>
    bool Make(string folder);
}
