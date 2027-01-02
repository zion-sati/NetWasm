// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Security;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>Asks Windows who is at the other end of a pipe. What the client says about itself proves nothing.</summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsClientRightsReader(IWindowsUserRightsReader users) : IWindowsClientRightsReader
{
    private readonly IWindowsUserRightsReader _users = users ?? throw new ArgumentNullException(nameof(users));

    public WindowsUserRights? Read(Stream client)
    {
        ArgumentNullException.ThrowIfNull(client);
        WindowsUserRights? rights = null;
        try
        {
            ((NamedPipeServerStream)client).RunAsClient(() => rights = _users.Read());
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
        return rights;
    }
}
