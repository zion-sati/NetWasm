// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedModuleWriter(IModulePatcher patcher) : IEditedModuleWriter
{
    private readonly IModulePatcher _patcher = patcher ?? throw new ArgumentNullException(nameof(patcher));

    public byte[]? Write(byte[] module, EditedMethodPatch patch)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(patch);
        return _patcher.Patch(module, new(patch.Bodies) { Functions = patch.Appended, CallTypes = patch.CallTypes, Data = patch.Content.Data });
    }
}
