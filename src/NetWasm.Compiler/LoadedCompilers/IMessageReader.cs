// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IMessageReader
{
    // The next message, or null: the other side is gone, silent for the time, or says more than the most bytes.
    byte[]? Read(Stream stream, int longest, TimeSpan limit);
}
