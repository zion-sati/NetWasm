// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Runtime.Versioning;
using System.Security.Principal;

namespace NetWasm.Compiler.ProgramCopies;

[SupportedOSPlatform("windows")]
internal sealed class WindowsFolderUserReader : IFolderUserReader
{
    public ImmutableArray<SecurityIdentifier> Read()
    {
        using var user = WindowsIdentity.GetCurrent();
        return [user.User!, new(WellKnownSidType.LocalSystemSid, null), new(WellKnownSidType.BuiltinAdministratorsSid, null)];
    }
}
