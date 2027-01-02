// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IWindowsClientRightsReader
{
    // Null if Windows does not say.
    WindowsUserRights? Read(Stream client);
}
