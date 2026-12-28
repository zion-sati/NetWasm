// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A property or event of a type that was there. Those of a type the edit adds come with it.
internal sealed class AddedPropertyObstacleFinder(IAddedDefinitionReader definitions) : IAddedDefinitionObstacleFinder
{
    private readonly IAddedDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var changes = request.Inputs.Changes;
        var types = _definitions.Read(changes, HandleKind.TypeDefinition).ToHashSet();
        return _definitions.Read(changes, HandleKind.PropertyDefinition).Concat(_definitions.Read(changes, HandleKind.EventDefinition))
            .Select(member => Accessor(request.Metadata.Assemblies.Single(assembly => assembly.Identity.Name == member.Assembly.Name), member))
            .Select(metadata.Methods.GetMethod).FirstOrDefault(accessor => !types.Contains(accessor.DeclaringType)) is { } gained
                ? $"{metadata.Symbols.Format(gained)} is of a new property or event"
                : null;
    }

    // Each has one at least. An edit's definitions keep their numbers, which are not the rows of its image.
    private static EntityKey Accessor(ManagedAssembly assembly, EntityKey member)
    {
        MethodDefinitionHandle[] accessors;
        if (assembly.Tokens.Handle(member.MetadataToken) is { Kind: HandleKind.PropertyDefinition } property)
        {
            var found = assembly.Reader.GetPropertyDefinition((PropertyDefinitionHandle)property).GetAccessors();
            accessors = [found.Getter, found.Setter, .. found.Others];
        }
        else
        {
            accessors = [assembly.Reader.GetEventDefinition((EventDefinitionHandle)assembly.Tokens.Handle(member.MetadataToken)).GetAccessors().Adder];
        }
        return new(member.Assembly, assembly.Tokens.Of(accessors.First(static accessor => !accessor.IsNil)));
    }
}
