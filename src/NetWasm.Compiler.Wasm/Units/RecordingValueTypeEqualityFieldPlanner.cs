// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// The shared bodies of object's virtual calls compare the program's structs, whose declarations their units do not depend
/// on: a field's struct may gain an Equals, and a struct a field where it had padding, with no other answer changing.
/// </summary>
internal sealed class RecordingValueTypeEqualityFieldPlanner(
    IValueTypeEqualityFieldPlanner inner,
    IUnitDependencyRecorder recorder) : IValueTypeEqualityFieldPlanner
{
    private readonly IValueTypeEqualityFieldPlanner _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IUnitDependencyRecorder _recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));

    public ImmutableArray<ValueTypeEqualityField> Plan(CliTypeIdentity type, StructComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(type);
        var fields = _inner.Plan(type, comparison);
        var answer = new UnitFingerprintBuilder();
        answer.Add(fields.Length);
        foreach (var field in fields)
        {
            answer.Add(field.Offset);
            answer.Add(field.Type);
            answer.Add(field.Method);
        }
        _recorder.Record(comparison == StructComparison.Equality ? UnitQueryKind.StructEquality : UnitQueryKind.StructHashCode,
            type.CanonicalName, answer.Answer(), fields);
        return fields;
    }
}
