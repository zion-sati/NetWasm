// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class HeldFunctionIndexReader(HeldCompile held) : IKeptFunctionIndexReader
{
    private readonly HeldCompile _held = held ?? throw new ArgumentNullException(nameof(held));

    public UnitFunctionIndices Read(UnitKeptCompile kept) => _held.Functions;
}
