// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests;

internal static class MetadataCapabilityTestData
{
    internal static ITypeRepository Types(MetadataCompilationSnapshot snapshot) =>
        new MetadataTypeRepositoryFactory(Materializations()).Create(snapshot);

    internal static IFieldRepository Fields(MetadataCompilationSnapshot snapshot) =>
        new MetadataFieldRepositoryFactory(Materializations()).Create(snapshot);

    internal static IMethodRepository Methods(MetadataCompilationSnapshot snapshot)
    {
        var materializations = Materializations();
        return new MetadataMethodRepositoryFactory(materializations).Create(snapshot);
    }

    internal static ITypeFinder TypeFinder(MetadataCompilationSnapshot snapshot) =>
        new MetadataTypeFinderFactory(Materializations()).Create(snapshot);

    internal static ITypeDefinitionResolver TypeDefinitions(MetadataCompilationSnapshot snapshot)
    {
        var materializations = Materializations();
        return new MetadataTypeDefinitionResolverFactory(
            materializations,
            new MetadataTypeFinderFactory(materializations)).Create(snapshot);
    }

    internal static ITypeIdentityResolver TypeIdentities(MetadataCompilationSnapshot snapshot)
    {
        var materializations = Materializations();
        return new MetadataTypeIdentityResolverFactory(
            new MetadataTypeRepositoryFactory(materializations)).Create(snapshot);
    }

    internal static IMethodInstanceResolver MethodInstances(
        MetadataCompilationSnapshot snapshot)
    {
        var materializations = Materializations();
        var types = new MetadataTypeRepositoryFactory(materializations);
        var definitions = Definitions(materializations);
        var methods = new MetadataMethodRepositoryFactory(materializations);
        return new MetadataMethodInstanceResolverFactory(
            materializations,
            definitions,
            types,
            methods).Create(snapshot);
    }

    // The part of this type that a composed body reader decodes with, for a body as Roslyn wrote it: the reader gives the
    // rewritten one. The reader that decodes is behind the one that remembers.
    internal static T PartOf<T>(IMethodBodyReader reader) where T : class
    {
        object? Kept(object owner, Type type) => owner.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .SingleOrDefault(field => field.FieldType == type)?.GetValue(owner);
        return (T)Kept(Kept(reader, typeof(IMethodBodyReader)) ?? reader, typeof(T))!;
    }

    internal static IMethodBodyReader MethodBodies(MetadataCompilationSnapshot snapshot)
    {
        var materializations = Materializations();
        var types = new MetadataTypeRepositoryFactory(materializations);
        var fields = new MetadataFieldRepositoryFactory(materializations);
        var definitions = Definitions(materializations);
        var methods = new MetadataMethodRepositoryFactory(materializations);
        var symbols = new MetadataSymbolFormatterFactory(types);
        return new MetadataMethodBodyReaderFactory(
            materializations,
            definitions,
            types,
            fields,
            methods,
            symbols).Create(snapshot);
    }

    internal static IMethodFinder MethodFinder(MetadataCompilationSnapshot snapshot)
    {
        var materializations = Materializations();
        var methods = new MetadataMethodRepositoryFactory(materializations);
        return new MetadataMethodFinderFactory(materializations, methods).Create(snapshot);
    }

    internal static global::NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.RuntimeAsyncMemberResolver RuntimeAsyncMembers(
        MetadataCompilationSnapshot snapshot) =>
        new(new MetadataTypeFinderFactory(Materializations()), snapshot, Methods(snapshot), Fields(snapshot),
            TypeDefinitions(snapshot), new MetadataStackTypeResolver(TypeDefinitions(snapshot)));

    internal static global::NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.RuntimeAsyncFrameLayoutResolver
        RuntimeAsyncFrames(MetadataCompilationSnapshot snapshot) =>
        new(new MetadataTypeFinderFactory(Materializations()), snapshot, Fields(snapshot), TypeDefinitions(snapshot));

    internal static ISymbolFormatter Symbols(MetadataCompilationSnapshot snapshot)
    {
        var materializations = Materializations();
        return new MetadataSymbolFormatterFactory(
            new MetadataTypeRepositoryFactory(materializations)).Create(snapshot);
    }

    private static MetadataCompilationMaterializationFactory Materializations() =>
        new MetadataCompilationMaterializationFactory();

    private static MetadataTypeDefinitionResolverFactory Definitions(
        IMetadataCompilationMaterializationFactory materializations) => new(
        materializations,
        new MetadataTypeFinderFactory(materializations));
}
