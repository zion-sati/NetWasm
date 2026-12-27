// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>An edit's files go where the last compile's are. Where that folder is gone, somebody deleted it, and it stays gone.</summary>
internal sealed class AbsentUnitFolderCreator : IUnitFolderCreator
{
    public void Create(string location)
    {
    }
}
