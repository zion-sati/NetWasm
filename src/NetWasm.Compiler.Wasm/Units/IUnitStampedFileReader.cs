// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A kept file's bytes before its stamp, and the compile it is of.</summary>
internal sealed record UnitStampedFile(byte[] Bytes, Guid Compile);

internal interface IUnitStampedFileReader
{
    // A file with its stamp; none when it is too short to have one.
    UnitStampedFile? Read(string path);
}
