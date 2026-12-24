// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

public sealed class TypeInitializerAllocationClassifier(
    ITypeRepository types,
    IMethodRepository methods) : ITypeInitializerAllocationClassifier
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public bool IsAllocating(
        EntityKey typeDefinition,
        CliTypeIdentity? declaringType,
        IMembership<EntityKey> allocatingMethods,
        IMembership<string> allocatingConstructedMethods)
    {
        // Asked only of an access with an initialization check, whose type declares the initializer.
        var initializer = _types.GetTypeDefinition(typeDefinition)
            .Methods.Select(_methods.GetMethod)
            .Single(method => method.Name == ".cctor");
        // Allocation capabilities include the failure boundary of every
        // reachable initializer, even if its managed body does not allocate.
        if (declaringType is { Shape: CliTypeShape.GenericInstantiation })
        {
            var canonicalName =
                $"{declaringType.CanonicalName}::" +
                $"0x{initializer.Key.MetadataToken:x8}";
            return allocatingConstructedMethods.Contains(canonicalName);
        }
        return allocatingMethods.Contains(initializer.Key);
    }
}
