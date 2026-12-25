// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedModuleWriter(IModuleFunctionAppender functions, IModuleDataAppender data) : IEditedModuleWriter
{
    private readonly IModuleFunctionAppender _functions = functions ?? throw new ArgumentNullException(nameof(functions));
    private readonly IModuleDataAppender _data = data ?? throw new ArgumentNullException(nameof(data));

    public byte[]? Write(byte[] module, EditedMethodPatch patch)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(patch);
        return WasmCodePatcher.ReplaceBodies(module, patch.Bodies) is { } replaced
            ? _data.Append(_functions.Append(replaced, patch.Appended), patch.Content.Data)
            : null;
    }
}
