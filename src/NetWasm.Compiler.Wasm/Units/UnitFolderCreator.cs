// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitFolderCreator : IUnitFolderCreator
{
    public void Create(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        Directory.CreateDirectory(UnitStoreFiles.Directory(location));
    }
}
