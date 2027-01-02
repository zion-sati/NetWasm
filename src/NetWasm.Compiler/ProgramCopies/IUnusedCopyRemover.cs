// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ProgramCopies;

internal interface IUnusedCopyRemover
{
    /// <summary>
    /// Removes the copies in a folder that nobody uses, all of them or all but one. <paramref name="first"/> is the file of each that its user
    /// runs or holds, so that it can't be deleted.
    /// </summary>
    void Remove(string parent, string first, string? except);
}
