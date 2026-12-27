// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class KeptFunctionIndexReader : IKeptFunctionIndexReader
{
    public UnitFunctionIndices Read(UnitKeptCompile kept)
    {
        ArgumentNullException.ThrowIfNull(kept);
        return UnitFunctionIndices.Read(kept.FunctionIndices);
    }
}
