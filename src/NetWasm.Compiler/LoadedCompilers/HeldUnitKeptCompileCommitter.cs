// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>Keeps a compile that was made over the held one, and lets the held plans be the ones of this compile.</summary>
internal sealed class HeldUnitKeptCompileCommitter(IUnitKeptCompileCommitter files, HeldCompile held, ServedPlans served) : IUnitKeptCompileCommitter
{
    private readonly IUnitKeptCompileCommitter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly HeldCompile _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly ServedPlans _served = served ?? throw new ArgumentNullException(nameof(served));

    public void Commit(string location, UnitKeptCompile kept)
    {
        ArgumentNullException.ThrowIfNull(kept);
        _files.Commit(location, kept);
        if (_served.Plans is { } served && _held.Plans is { } held) (held.Compile, held.Plans, held.Keys) = (kept.Compile, served, _served.Keys);
    }
}
