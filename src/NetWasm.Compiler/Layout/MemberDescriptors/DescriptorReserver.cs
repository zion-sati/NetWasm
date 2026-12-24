// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class DescriptorReserver(
    ManagedTypeLayouts types,
    WasmTargetLayout target,
    ManagedStaticDataBuildState state) : IDescriptorReserver
{
    private readonly ManagedTypeLayouts _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly WasmTargetLayout _target = target ?? throw new ArgumentNullException(nameof(target));
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));

    public DescriptorReservation<T> Reserve<T>(T value, TypeDefinitionModel type, Dictionary<string, int> addresses, string identity)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(addresses);
        if (!_types.Objects.TryGetValue(type.Key, out var layout))
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"object layout for '{type.Key}' was not generated"));
        }
        _state.Cursor = ManagedTypeLayoutCompiler.Align(_state.Cursor, _target.ObjectReferenceAlignment);
        var address = _state.Cursor;
        _state.Cursor += layout.Size;
        addresses.Add(identity, address);
        return new(value, type, layout, address);
    }
}
