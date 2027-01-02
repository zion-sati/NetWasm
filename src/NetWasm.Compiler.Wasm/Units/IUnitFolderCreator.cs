// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitFolderCreator
{
    // The folder of the units kept beside a module, unless it is there.
    void Create(string location);
}
