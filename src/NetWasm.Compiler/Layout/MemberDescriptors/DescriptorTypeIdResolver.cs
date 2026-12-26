// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class DescriptorTypeIdResolver(ManagedTypeLayouts types) : IDescriptorTypeIdResolver
{
    private readonly ManagedTypeLayouts _types = types ?? throw new ArgumentNullException(nameof(types));

    public int Resolve(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _types.ConstructedObjects.TryGetValue(type, out var constructed)
            ? constructed.TypeId.Value
            : _types.ObjectIdentities.TryGetValue(type, out var named)
                ? named.TypeId.Value
                : throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.RuntimeContract,
                    $"object layout for descriptor type '{type.CanonicalName}' was not generated"));
    }
}
