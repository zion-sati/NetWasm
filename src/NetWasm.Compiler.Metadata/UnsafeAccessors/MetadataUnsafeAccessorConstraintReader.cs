// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

// Adapter: preserve the typical declaration's type/method parameter indices.
internal sealed class MetadataUnsafeAccessorConstraintReader(
    ImmutableDictionary<AssemblyIdentity, MetadataAssemblySnapshot> assemblies,
    ITypeDefinitionResolver definitions) : IUnsafeAccessorConstraintReader
{
    public UnsafeAccessorGenericConstraints Read(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var assembly = assemblies[method.Key.Assembly];
        var reader = assembly.Reader;
        var type = reader.GetTypeDefinition((TypeDefinitionHandle)assembly.Tokens.Handle(method.DeclaringType.MetadataToken));
        var definition = reader.GetMethodDefinition((MethodDefinitionHandle)assembly.Tokens.Handle(method.Key.MetadataToken));
        return new(ReadParameters(assembly, type.GetGenericParameters()),
            ReadParameters(assembly, definition.GetGenericParameters()));
    }

    public ImmutableArray<UnsafeAccessorGenericParameterConstraints> Read(TypeDefinitionModel type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var assembly = assemblies[type.Key.Assembly];
        return ReadParameters(assembly, assembly.Reader
            .GetTypeDefinition((TypeDefinitionHandle)assembly.Tokens.Handle(type.Key.MetadataToken)).GetGenericParameters());
    }

    private ImmutableArray<UnsafeAccessorGenericParameterConstraints> ReadParameters(MetadataAssemblySnapshot assembly,
        GenericParameterHandleCollection handles)
    {
        var reader = assembly.Reader;
        var provider = SignatureTypeProviderFactory.Create(assembly.Identity, reader, assembly.AssemblyIdentityAliases, names: assembly.Names);
        var parameters = ImmutableArray.CreateBuilder<UnsafeAccessorGenericParameterConstraints>();
        foreach (var handle in handles)
        {
            var parameter = reader.GetGenericParameter(handle);
            if (parameter.Index != parameters.Count)
                throw new BadImageFormatException("Generic parameter indices must be contiguous and ordered.");
            var types = ImmutableArray.CreateBuilder<CliTypeIdentity>();
            foreach (var constraintHandle in parameter.GetConstraints())
            {
                var constraint = reader.GetGenericParameterConstraint(constraintHandle).Type;
                types.Add(constraint.Kind switch
                {
                    HandleKind.TypeDefinition => Canonical(provider.GetTypeFromDefinition(reader, (TypeDefinitionHandle)constraint, 0)),
                    HandleKind.TypeReference => Canonical(provider.GetTypeFromReference(reader, (TypeReferenceHandle)constraint, 0)),
                    // SRM's TypeDefOrRefOrSpec coded handle guarantees these
                    // three forms. TypeSpec preserves its encoded kind/index.
                    _ => provider.GetTypeFromSpecification(reader, null, (TypeSpecificationHandle)constraint, 0),
                });
            }
            parameters.Add(new(parameter.Attributes, types.ToImmutable()));
        }
        return parameters.ToImmutable();
    }

    private CliTypeIdentity Canonical(CliTypeIdentity identity) =>
        CliTypeIdentity.FromDefinition(definitions.ResolveTypeIdentity(identity));
}
