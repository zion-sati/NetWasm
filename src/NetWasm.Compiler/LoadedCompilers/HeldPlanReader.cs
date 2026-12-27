// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// The held plans, for an edit of bodies alone: of the definitions they name, it moves only the places of bodies, which nothing
/// reads through a plan. For any other edit they are decoded again, over the definitions there are now. The program's numbers, which are
/// most of what there is to decode, name no definition but by its number, so the held ones serve then too.
/// </summary>
internal sealed class HeldPlanReader(HeldCompile held, ServedPlans served, IUnitKeptPlanLoader files, IKeptPlanReader decoder) : IKeptPlanReader
{
    private readonly HeldCompile _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly ServedPlans _served = served ?? throw new ArgumentNullException(nameof(served));
    private readonly IUnitKeptPlanLoader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IKeptPlanReader _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));

    public UnitPlans? Read(UnitKeptCompile kept, CompilationInputObservation inputs, IMethodRepository methods, IFieldRepository fields)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(inputs);
        if (_held.Plans is { } held && inputs.Changes.IsBodiesOnly) (_served.Plans, _served.Keys) = (held.Plans, held.Keys);
        else
        {
            _served.Plans = _decoder.Read(kept with { Plans = _files.Load(inputs.Directory, kept.Compile), Numbers = _held.Plans?.Plans.Numbers },
                inputs, methods, fields);
        }
        return _served.Plans;
    }
}
