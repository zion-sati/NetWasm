// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// One user's programs run with and without the administrator's rights on Windows. One without them could write in the project's
/// folder and have this process write somewhere else with its own.
/// </summary>
internal sealed class WindowsClientRightsChecker(IWindowsUserRightsReader users, IWindowsClientRightsReader clients) : IClientRightsChecker
{
    private readonly IWindowsUserRightsReader _users = users ?? throw new ArgumentNullException(nameof(users));
    private readonly IWindowsClientRightsReader _clients = clients ?? throw new ArgumentNullException(nameof(clients));

    public bool Check(Stream client)
    {
        // First: what this loads could not be opened with the client's rights.
        var own = _users.Read();
        return _clients.Read(client) == own;
    }
}
