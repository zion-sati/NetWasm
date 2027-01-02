// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class DescriptorReserver(
    ManagedTypeLayouts types,
    WasmTargetLayout target,
    IStaticDataAllocator allocator) : IDescriptorReserver
{
    private readonly ManagedTypeLayouts _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly WasmTargetLayout _target = target ?? throw new ArgumentNullException(nameof(target));
    private readonly IStaticDataAllocator _allocator = allocator ?? throw new ArgumentNullException(nameof(allocator));

    public DescriptorReservation<T> Reserve<T>(T value, TypeDefinitionModel type, StaticDataKind kind, Dictionary<string, int> addresses,
        string identity)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(addresses);
        if (!_types.Objects.TryGetValue(type.Key, out var layout))
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"object layout for '{type.Key}' was not generated"));
        }
        var address = _allocator.Allocate(new(kind, identity), layout.Size, _target.ObjectReferenceAlignment);
        addresses.Add(identity, address);
        return new(value, type, layout, address);
    }
}
