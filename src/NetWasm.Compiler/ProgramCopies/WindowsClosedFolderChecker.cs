// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace NetWasm.Compiler.ProgramCopies;

[SupportedOSPlatform("windows")]
internal sealed class WindowsClosedFolderChecker(IFolderUserReader users) : IClosedFolderChecker
{
    private readonly IFolderUserReader _users = users ?? throw new ArgumentNullException(nameof(users));

    public bool Check(DirectoryInfo folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var access = folder.GetAccessControl();
        var allowed = _users.Read();
        return access.AreAccessRulesProtected &&
            // What an administrator's process creates belongs to the group.
            access.GetOwner(typeof(SecurityIdentifier)) is SecurityIdentifier owner && allowed.Contains(owner) &&
            access.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
                .All(rule => rule.AccessControlType == AccessControlType.Deny || rule.IdentityReference is SecurityIdentifier user && allowed.Contains(user));
    }
}
