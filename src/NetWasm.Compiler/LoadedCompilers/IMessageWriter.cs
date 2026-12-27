// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IMessageWriter
{
    // Whether the other side took it within the time.
    bool Write(Stream stream, byte[] message, TimeSpan limit);
}
