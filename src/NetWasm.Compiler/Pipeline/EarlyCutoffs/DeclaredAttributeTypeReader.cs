// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// C# compiles two attributes of a type to flags of it, and no type inherits those. Any other attribute of a base type is read
/// whether or not a type that derives from it inherits the attribute, so the answer may name one a query would not find, and
/// never lacks one.
/// </summary>
internal sealed class DeclaredAttributeTypeReader(
    ICustomAttributeDescriptorReaderFactory typeAttributes,
    IPropertyAttributeDescriptorReaderFactory propertyAttributes,
    IMetadataIdentityBaseTypeResolverFactory bases,
    ITypeIdentityResolverFactory identities,
    ITypeFinderFactory finders) : IDeclaredAttributeTypeReader
{
    private static readonly (int Flag, string Attribute)[] s_flags =
        [(0x1000, "System.Runtime.InteropServices.ComImportAttribute"), (0x2000, "System.SerializableAttribute")];

    private readonly ICustomAttributeDescriptorReaderFactory _typeAttributes = typeAttributes ?? throw new ArgumentNullException(nameof(typeAttributes));
    private readonly IPropertyAttributeDescriptorReaderFactory _propertyAttributes = propertyAttributes ?? throw new ArgumentNullException(nameof(propertyAttributes));
    private readonly IMetadataIdentityBaseTypeResolverFactory _bases = bases ?? throw new ArgumentNullException(nameof(bases));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly ITypeFinderFactory _finders = finders ?? throw new ArgumentNullException(nameof(finders));

    public IEnumerable<CliTypeIdentity> Read(CliTypeIdentity type, MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(metadata);
        var (identities, finder, bases) = (_identities.Create(snapshot), _finders.Create(snapshot), _bases.Create(snapshot));
        var ofTypes = _typeAttributes.Create(snapshot, metadata.TypeDefinitions, identities);
        var ofProperties = _propertyAttributes.Create(snapshot, metadata.TypeDefinitions, identities);
        var properties = snapshot.Assemblies.SelectMany(static assembly => assembly.Properties.Values).ToLookup(static property => property.DeclaringType);
        var flags = metadata.TypeDefinitions.ResolveTypeIdentity(type).Attributes;
        foreach (var (flag, name) in s_flags)
        {
            if ((flags & flag) != 0) yield return identities.GetTypeIdentity(finder.FindType(name, "a type's flags").Key);
        }
        for (var current = type; current is not null; current = bases.GetBaseType(current))
        {
            foreach (var attribute in ofTypes.Read(current)) yield return attribute.AttributeType;
            foreach (var attribute in properties[metadata.TypeDefinitions.ResolveTypeIdentity(current).Key].SelectMany(property => ofProperties.Read(property.Key, new(current.TypeArguments, []))))
            {
                yield return attribute.AttributeType;
            }
        }
    }
}
