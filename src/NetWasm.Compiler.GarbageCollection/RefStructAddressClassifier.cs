// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

public sealed class RefStructAddressClassifier(ITypeDefinitionResolver types) : IRefStructAddressClassifier
{
    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));

    public bool Classify(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var address = type.Unmodified();
        return address.StackKind == CliValueKind.ManagedAddress && address.ElementType!.Unmodified() is
        { IsValueType: true, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation, ContainsGenericParameters: false } target &&
            _types.ResolveTypeIdentity(target).IsByRefLike;
    }
}
