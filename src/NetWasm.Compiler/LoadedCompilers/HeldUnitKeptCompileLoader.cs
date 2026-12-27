// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class HeldUnitKeptCompileLoader(HeldCompile held) : IUnitKeptCompileLoader
{
    private readonly HeldCompile _held = held ?? throw new ArgumentNullException(nameof(held));

    public UnitKeptCompile? Load(string location) => _held.Kept;
}
