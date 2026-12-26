// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

internal sealed class UnsafeAccessorTargetResolverFactory(
    MetadataCompilationMaterialization metadata,
    ITypeDefinitionResolver definitions,
    ITypeRepository types,
    IMethodRepository methods,
    IFieldRepository fields,
    IMetadataStackTypeResolver stackTypes) : IUnsafeAccessorTargetResolverFactory
{
    public IUnsafeAccessorTargetResolver Create()
    {
        var availability = new MetadataAvailabilityValidator(new MetadataLifetime());
        var finder = new MetadataTypeFinder([.. metadata.Types.Values], availability, new TypeNamesakeResolver());
        var objectType = CliTypeIdentity.FromDefinition(finder.FindType("System.Object", "an [UnsafeAccessor] method"));
        var valueType = CliTypeIdentity.FromDefinition(finder.FindType("System.ValueType", "an [UnsafeAccessor] method"));
        var signatures = new UnsafeAccessorSignatureReader(metadata.MetadataAssemblies);
        var comparer = new UnsafeAccessorSignatureComparer(definitions);
        var assemblies = new MetadataAssemblyResolver(metadata.MetadataAssemblies,
            metadata.ReferenceAssemblyAliases, availability);
        var signatureTypes = new MetadataSignatureTypeResolver(
            new MetadataTypeResolver(definitions), new MetadataTypeIdentityResolver(types));
        var assignability = new UnsafeAccessorTypeAssignability(comparer, definitions,
            new MetadataBaseTypeIdentityResolver(definitions, assemblies, signatureTypes),
            new MetadataImplementedInterfaceResolver(definitions, assemblies, signatureTypes), finder, objectType, valueType);
        var constraints = new MetadataUnsafeAccessorConstraintReader(
            metadata.MetadataAssemblies.Values.ToImmutableDictionary(assembly => assembly.Identity), definitions);
        var validator = new UnsafeAccessorConstraintValidator(comparer, assignability, definitions, methods, objectType, valueType);
        var methodResolver = new UnsafeAccessorMethodResolver(methods, signatures, comparer, constraints, validator);
        var fieldResolver = new UnsafeAccessorFieldResolver(fields, signatures, comparer);
        var members = ImmutableDictionary<UnsafeAccessorMemberKind, IUnsafeAccessorMemberResolver>.Empty
            .Add(UnsafeAccessorMemberKind.Constructor, methodResolver)
            .Add(UnsafeAccessorMemberKind.Method, methodResolver)
            .Add(UnsafeAccessorMemberKind.StaticMethod, methodResolver)
            .Add(UnsafeAccessorMemberKind.Field, fieldResolver)
            .Add(UnsafeAccessorMemberKind.StaticField, fieldResolver);
        var typeNames = new UnsafeAccessorTypeNameResolver(metadata.Types.Values,
            finder.FindType("System.Object",
                "an [UnsafeAccessor] method").Key.Assembly, new UnsafeAccessorGenericArgumentValidator(constraints, validator),
            metadata.MetadataAssemblies.Values
                .ToDictionary(assembly => assembly.Identity, assembly => assembly.AssemblyIdentityAliases));
        return Compose(signatures, definitions, members, finder, methods, stackTypes, typeNames);
    }

    // The resolver over its own actors, given what they read the compilation through.
    internal static IUnsafeAccessorTargetResolver Compose(
        IUnsafeAccessorSignatureReader signatures,
        ITypeDefinitionResolver definitions,
        ImmutableDictionary<UnsafeAccessorMemberKind, IUnsafeAccessorMemberResolver> members,
        ITypeFinder finder,
        IMethodRepository methods,
        IMetadataStackTypeResolver stackTypes,
        IUnsafeAccessorTypeNameResolver typeNames)
    {
        var failures = new UnsafeAccessorFailureBuilder(finder, methods);
        return new UnsafeAccessorTargetResolver(signatures, definitions, members, new UnsafeAccessorOwnerReader(),
            new UnsafeAccessorSignatureTranslator(typeNames), new UnsafeAccessorArrayBinder(stackTypes, failures),
            new UnsafeAccessorTranslationChecker(stackTypes), new UnsafeAccessorMemberBinder(stackTypes), failures);
    }
}
