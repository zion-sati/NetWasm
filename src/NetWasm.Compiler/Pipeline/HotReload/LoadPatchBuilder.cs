// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

// The program has not run, so it takes the data a running one keeps as its own too. Its files of names are the newest.
internal sealed class LoadPatchBuilder(IStaticImageReader images, IPatchModuleWriter patches) : ILoadPatchBuilder
{
    private readonly IStaticImageReader _images = images ?? throw new ArgumentNullException(nameof(images));
    private readonly IPatchModuleWriter _patches = patches ?? throw new ArgumentNullException(nameof(patches));

    public byte[]? Build(ModuleCompilationResult module)
    {
        ArgumentNullException.ThrowIfNull(module);
        if (module.BaseChanges is not { } changes) return null;
        var image = _images.Read(module.ApplicationModule, module.PatchLedger!.EndAddress);
        // The base's own would register what the base had, and it would run only as the program starts.
        ImmutableArray<int> initializers = changes.StateInitializer is { } initializer ? [initializer] : [];
        return _patches.Write(new(module.ApplicationModule, [.. changes.Functions, .. initializers],
            [.. changes.Data.Select(range => new DataSegment(range.Address, [.. image.AsSpan(range.Address, range.Length)]))])
        {
            StartCalls = [.. initializers.Select(static initializer => new PatchStartCall(initializer, []))],
        });
    }
}
