// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.Versioning;
using System.Security.Principal;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

[SupportedOSPlatform("windows")]
internal sealed class WindowsUserRightsReader : IWindowsUserRightsReader
{
    public WindowsUserRights Read()
    {
        using var user = WindowsIdentity.GetCurrent();
        // The account can be an administrator's although the program has none of its rights.
        return new(user.User!.Value, new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator));
    }
}
