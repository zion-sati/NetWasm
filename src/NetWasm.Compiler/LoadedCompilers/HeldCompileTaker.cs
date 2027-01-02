// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class HeldCompileTaker(HeldCompileSlot slot, IKeptCompileIdReader ids) : IHeldCompileTaker
{
    private readonly HeldCompileSlot _slot = slot ?? throw new ArgumentNullException(nameof(slot));
    private readonly IKeptCompileIdReader _ids = ids ?? throw new ArgumentNullException(nameof(ids));

    public HeldCompile? Take()
    {
        var held = _slot.Compile;
        _slot.Compile = null;
        // Another nwc may have kept a compile since.
        return held is not null && _ids.Read(held.Inputs.Directory) == held.Kept.Compile ? held : null;
    }
}
