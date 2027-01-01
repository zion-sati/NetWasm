// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

// A program reads a type's name from its Type object, so a type whose Type object it can never make needs no name: one it
// only tests for, a class of static members, a definition none of whose facts it reads. The analysis that folds type switches
// answers which those are. Only classes, structs and instantiations are left out: an array's Type object can come from its
// element's, and the other shapes are few.
internal sealed class UnnamedTypeFinder(
    ITypeObjectProducibilityAnalyzerFactory typeObjects,
    ITypeIdentityResolverFactory identities) : IUnnamedTypeFinder
{
    private readonly ITypeObjectProducibilityAnalyzerFactory _typeObjects = typeObjects ?? throw new ArgumentNullException(nameof(typeObjects));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));

    public ImmutableHashSet<int> Find(MetadataCompilationSnapshot metadata, ReachableProgram program, ITypeDescriptorSource descriptors)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(descriptors);
        // Null where the program looks types up by name or lists them: it can then make any type's.
        if (_typeObjects.Create(metadata).Producible(program) is not { } producible) return [];
        return [.. Types(descriptors, _identities.Create(metadata))
            .Where(type => type.Identity.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation && !producible.Contains(type.Identity))
            .Select(static type => type.Id)];
    }

    private static IEnumerable<(int Id, CliTypeIdentity Identity)> Types(ITypeDescriptorSource descriptors, ITypeIdentityResolver identities) =>
        descriptors.TypeDescriptors.Select(type => (type.TypeId.Value, identities.GetTypeIdentity(type.Type)))
            .Concat(descriptors.ConstructedTypeDescriptors.Select(static type => (type.TypeId.Value, type.Type)))
            .Concat(descriptors.ValueTypeDescriptors.Select(static type => (type.TypeId.Value, type.Type)))
            .Concat(descriptors.MetadataTypeDescriptors.Select(static type => (type.TypeId.Value, type.Type)));
}
