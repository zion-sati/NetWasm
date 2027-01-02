// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// Holds the compile that it keeps on the disk, as reading it back from there would, so that the next edit need not wait for that. One whose
/// plans are not held is read back, as they are decoded over the assemblies there are by then.
/// </summary>
internal sealed class HoldingUnitKeptCompileCommitter(IUnitKeptCompileCommitter files, IKeptFunctionIndexReader functions, HeldCompileSlot slot) : IUnitKeptCompileCommitter
{
    private readonly IUnitKeptCompileCommitter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IKeptFunctionIndexReader _functions = functions ?? throw new ArgumentNullException(nameof(functions));
    private readonly HeldCompileSlot _slot = slot ?? throw new ArgumentNullException(nameof(slot));

    public void Commit(string location, UnitKeptCompile kept)
    {
        ArgumentNullException.ThrowIfNull(kept);
        _files.Commit(location, kept);
        // Its inputs were kept before it.
        if (_slot.Plans is not { } plans || plans.Compile != kept.Compile ||
            _slot.Inputs.Last is not { } inputs || inputs.Compile != kept.Compile || inputs.Directory != location)
        {
            return;
        }
        // Without what only writing it needs.
        var compile = kept with { Plans = [], Program = default, Numbers = null, Carried = null };
        _slot.Compile = new(inputs, compile, _functions.Read(compile)) { Plans = plans };
        _slot.Read = kept.Compile;
    }
}
