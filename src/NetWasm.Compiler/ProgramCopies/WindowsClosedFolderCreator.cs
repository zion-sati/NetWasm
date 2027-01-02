// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Runtime.Versioning;
using System.Security.AccessControl;

namespace NetWasm.Compiler.ProgramCopies;

[SupportedOSPlatform("windows")]
internal sealed class WindowsClosedFolderCreator(IFolderUserReader users) : IClosedFolderCreator
{
    // Files and folders in it take over its list.
    private const InheritanceFlags Below = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

    private readonly IFolderUserReader _users = users ?? throw new ArgumentNullException(nameof(users));

    public void Create(DirectoryInfo folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var access = new DirectorySecurity();
        access.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var user in _users.Read()) access.AddAccessRule(new(user, FileSystemRights.FullControl, Below, PropagationFlags.None, AccessControlType.Allow));
        folder.Create(access);
    }
}
