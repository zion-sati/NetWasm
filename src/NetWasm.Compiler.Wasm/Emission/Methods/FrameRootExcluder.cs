// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class FrameRootExcluder(IRootSourceRemover sources) : IFrameRootExcluder
{
    private readonly IRootSourceRemover _sources = sources ?? throw new ArgumentNullException(nameof(sources));

    public MethodRootMap Exclude(MethodRootMap roots, ValueFrameReferenceMap frame)
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(frame);
        return frame.Storages.IsEmpty ? roots : _sources.Remove(roots, (_, source) => frame.Covers(source));
    }
}
