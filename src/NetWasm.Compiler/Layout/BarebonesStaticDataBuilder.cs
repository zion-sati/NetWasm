// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

internal sealed class BarebonesStaticDataBuilder(
    WasmTargetLayout target,
    ManagedStaticDataBuildState state,
    IStaticFieldStorageBuilder staticFields,
    IStringDataBuilder strings,
    IPreinitializedStaticDataBuilder preinitializedStatics) : IManagedStaticDataBuilder
{
    private readonly WasmTargetLayout _target = target ?? throw new ArgumentNullException(nameof(target));
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly IStaticFieldStorageBuilder _staticFields = staticFields ?? throw new ArgumentNullException(nameof(staticFields));
    private readonly IStringDataBuilder _strings = strings ?? throw new ArgumentNullException(nameof(strings));
    private readonly IPreinitializedStaticDataBuilder _preinitializedStatics =
        preinitializedStatics ?? throw new ArgumentNullException(nameof(preinitializedStatics));

    public ManagedStaticData Build()
    {
        _staticFields.Build();
        _strings.Build();
        // After the strings, whose addresses a preinitialized field may hold.
        _preinitializedStatics.Build();
        return new ManagedStaticData(
            ManagedTypeLayoutCompiler.Align(_state.Space.Next, _target.ObjectReferenceAlignment),
            _state.StaticFields.ToImmutableDictionary(),
            _state.ConstructedStaticFields.ToImmutableDictionary(StringComparer.Ordinal),
            _state.Strings.ToImmutableDictionary(StringComparer.Ordinal),
            ImmutableDictionary<ManagedExceptionKind, int>.Empty,
            _state.Segments.ToImmutable(),
            [],
            [],
            [],
            [])
        {
            PreinitializedInitializers = [.. _state.PreinitializedInitializers],
            StringLiteralsStart = _state.StringLiteralsStart,
            StringLiteralsEnd = _state.StringLiteralsEnd,
        };
    }
}
