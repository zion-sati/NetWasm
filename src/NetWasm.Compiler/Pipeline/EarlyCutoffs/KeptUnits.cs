// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>The last compile's units and the answers they kept, read when one is first asked for.</summary>
internal sealed record KeptUnits(Lazy<UnitStore> Loaded, Lazy<UnitAnswers> Read) : IDisposable
{
    public UnitStore Store => Loaded.Value;

    public UnitAnswers Answers => Read.Value;

    public void Dispose()
    {
        if (Loaded.IsValueCreated) Loaded.Value.Dispose();
    }
}
