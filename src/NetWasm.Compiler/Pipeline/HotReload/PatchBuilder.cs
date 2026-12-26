// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A full compile numbers its functions and data again, so only a served one has a patch. The running program calls a
// function outside the build's own projects directly, so an edit of one needs a new start.
internal sealed class PatchBuilder(IPatchModuleWriter patches) : IPatchBuilder
{
    private readonly IPatchModuleWriter _patches = patches ?? throw new ArgumentNullException(nameof(patches));

    public byte[]? Build(ModuleCompilationResult module)
    {
        ArgumentNullException.ThrowIfNull(module);
        return module.PatchContent is { } content && !content.Functions.Except(module.SlottedFunctions).Any()
            ? _patches.Write(new(module.ApplicationModule, content.Functions, content.Data)
            {
                StartCalls = [.. content.Registrations, .. content.Names?.Calls ?? []],
                StartData = content.Names?.Texts ?? [],
            })
            : null;
    }
}
