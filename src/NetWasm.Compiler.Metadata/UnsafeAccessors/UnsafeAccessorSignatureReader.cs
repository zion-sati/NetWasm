// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

internal sealed class UnsafeAccessorSignatureReader(
    ImmutableDictionary<string, MetadataAssemblySnapshot> assemblies) : IUnsafeAccessorSignatureReader
{
    public MethodSignature<CliTypeIdentity> Read(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var assembly = assemblies[method.Key.Assembly.Name];
        var provider = SignatureTypeProviderFactory.Create(assembly.Identity, assembly.Reader,
            assembly.AssemblyIdentityAliases, preserveCustomModifiers: true, names: assembly.Names);
        return assembly.Reader.GetMethodDefinition((MethodDefinitionHandle)assembly.Tokens.Handle(method.Key.MetadataToken))
            .DecodeSignature(provider, genericContext: null);
    }

    public CliTypeIdentity Read(FieldDefinitionModel field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var assembly = assemblies[field.Key.Assembly.Name];
        var provider = SignatureTypeProviderFactory.Create(assembly.Identity, assembly.Reader,
            assembly.AssemblyIdentityAliases, preserveCustomModifiers: true, names: assembly.Names);
        return assembly.Reader.GetFieldDefinition((FieldDefinitionHandle)assembly.Tokens.Handle(field.Key.MetadataToken))
            .DecodeSignature(provider, genericContext: null);
    }
}
