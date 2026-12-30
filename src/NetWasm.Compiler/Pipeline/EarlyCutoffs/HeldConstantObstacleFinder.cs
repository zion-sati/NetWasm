// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Code that reads a read-only static field may hold the constant that the class's constructor stores in it. The last full compile
// recorded what each constructor stores (ConstructorStoreFactReader), but not of one that an edit brought since.
internal sealed class HeldConstantObstacleFinder : IAddedDefinitionObstacleFinder
{
    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        return request.Inputs.Changes.Assemblies.SelectMany(assembly => Holding(assembly, metadata))
            .FirstOrDefault(constructor => !request.Inputs.Previous.Contributions.Values.Any(method =>
                method.Assembly == constructor.Key.Assembly.Name && method.Token == constructor.Key.MetadataToken)) is { } unrecorded
            ? $"{metadata.Types.GetTypeDefinition(unrecorded.DeclaringType).Name} has a read-only field, and an edit brought its static constructor"
            : null;
    }

    // The changed static constructors of classes that had such a field before this edit.
    private static IEnumerable<MethodDefinitionModel> Holding(AssemblyInputDelta assembly, ProgramMetadataServices metadata) => assembly.ChangedBodies
        .Select(token => metadata.Methods.GetMethod(new(new(assembly.Name), token)))
        .Where(method => method.Name == ".cctor" && metadata.Types.GetTypeDefinition(method.DeclaringType).Fields
            .Any(field => !assembly.Added.Contains(field.MetadataToken) && metadata.Fields.GetField(field) is { IsStatic: true, IsInitOnly: true }));
}
