// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

// Composes the resolver of static interface method calls.
internal static class StaticInterfaceMethodResolverFactory
{
    public static StaticInterfaceMethodResolver Create(
        IMethodImplementationResolver methodImplementations,
        IImplementedInterfaceResolver implementedInterfaces,
        IMethodInstanceResolver methodInstances,
        ISymbolFormatter symbols,
        ITypeRelationshipClassifier relationships,
        IBaseTypeResolver baseTypes)
    {
        var arguments = new MethodArgumentBinder(methodInstances, symbols);
        var explicitImplementations = new ExplicitImplementationFinder(methodImplementations, relationships, arguments);
        var interfaceMaps = new InterfaceMapReader(implementedInterfaces, baseTypes);
        return new(explicitImplementations,
            new DefaultImplementationFinder(explicitImplementations, interfaceMaps, baseTypes, relationships, arguments),
            new VariantDeclarationReader(interfaceMaps, relationships, arguments),
            baseTypes);
    }
}
