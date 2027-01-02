// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class KeptPlanReader(IRecordingDefinitionsFactory definitions) : IKeptPlanReader
{
    private readonly IRecordingDefinitionsFactory _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    public UnitPlans? Read(UnitKeptCompile kept, CompilationInputObservation inputs, IMethodRepository methods, IFieldRepository fields)
    {
        ArgumentNullException.ThrowIfNull(kept);
        var named = new HashSet<EntityKey>();
        var recording = _definitions.Create(methods, fields, named);
        return UnitPlanCodec.Decode(kept.Plans, recording.Methods, recording.Fields, kept.Numbers) is { } plans
            ? plans with { NamedDefinitions = named.ToFrozenSet() }
            : null;
    }
}
