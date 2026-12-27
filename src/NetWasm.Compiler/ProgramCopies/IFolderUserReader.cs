// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Security.Principal;

namespace NetWasm.Compiler.ProgramCopies;

internal interface IFolderUserReader
{
    /// <summary>Who may use a folder of ours: this user, the system and administrators.</summary>
    ImmutableArray<SecurityIdentifier> Read();
}
