// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IPipeConnector
{
    // Null if no process of this user takes the connection within the time.
    Stream? Connect(string name, TimeSpan limit);
}
