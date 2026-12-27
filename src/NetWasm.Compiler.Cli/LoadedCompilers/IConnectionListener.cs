// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IConnectionListener : IDisposable
{
    // The next client, or null if none comes within the time.
    Stream? Accept(TimeSpan limit);
}
