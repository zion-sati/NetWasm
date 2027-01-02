// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal sealed class AddressCarrierClassifier(ITypeDefinitionResolver types) : IAddressCarrierClassifier
{
    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));

    public bool Carries(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var plain = type.Unmodified();
        return plain.StackKind == CliValueKind.ManagedAddress ||
            plain is { IsValueType: true, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation } && _types.ResolveTypeIdentity(plain).IsByRefLike;
    }
}
