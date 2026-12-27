// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>Keeps a compile that was made over the held one, whose plans' bytes are on the disk alone: they are read back for it.</summary>
internal sealed class HeldUnitKeptCompileCommitter(IUnitKeptCompileCommitter files, HeldCompile held, ServedPlans served, IUnitKeptPlanLoader plans) : IUnitKeptCompileCommitter
{
    private readonly IUnitKeptCompileCommitter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly HeldCompile _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly ServedPlans _served = served ?? throw new ArgumentNullException(nameof(served));
    private readonly IUnitKeptPlanLoader _plans = plans ?? throw new ArgumentNullException(nameof(plans));

    public void Commit(string location, UnitKeptCompile kept)
    {
        ArgumentNullException.ThrowIfNull(kept);
        var bytes = _plans.Load(location, _held.Kept.Compile);
        // Without them the next edit is compiled in full.
        if (bytes.IsEmpty) throw new IOException("The plans of the last compile are gone.");
        _files.Commit(location, kept with { Plans = bytes });
        if (_served.Plans is { } served && _held.Plans is { } held) (held.Compile, held.Plans, held.Keys) = (kept.Compile, served, _served.Keys);
    }
}
