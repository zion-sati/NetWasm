// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.ProgramCopies;

internal interface ICheckedCopier
{
    /// <summary>
    /// Copies the files that are missing, the first one first, and compares every file with its source. Until the result is
    /// disposed nobody can write or delete them. Null where one differs or is a link, where a name leads outside, and where the
    /// folder has any other file: Windows looks for a program's libraries beside it first. An error says that a file can't be
    /// read or written, which may be so only while another build puts the same copy there.
    /// </summary>
    IDisposable? Copy(IReadOnlyList<CopiedFile> files, string folder);
}
