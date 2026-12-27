// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A compile that numbers its functions and data again has no patch.
internal sealed class PatchBuilder(IPatchModuleWriter patches) : IPatchBuilder
{
    private readonly IPatchModuleWriter _patches = patches ?? throw new ArgumentNullException(nameof(patches));

    public byte[]? Build(ModuleCompilationResult module)
    {
        ArgumentNullException.ThrowIfNull(module);
        return module.PatchContent is { } content
            ? _patches.Write(new(module.ApplicationModule, content.Functions, content.Data)
            {
                StartCalls = [.. content.Registrations, .. content.Names?.Calls ?? []],
                StartData = content.Names?.Texts ?? [],
            })
            : null;
    }
}
