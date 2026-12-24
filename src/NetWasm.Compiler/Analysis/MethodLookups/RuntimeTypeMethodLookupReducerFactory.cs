// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.MethodLookups;

internal static class RuntimeTypeMethodLookupReducerFactory
{
    internal static RuntimeTypeMethodLookupReducer Create(
        ICalledMethodResolver calls,
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        IBaseTypeResolver baseTypes,
        ITypeDefinitionResolver typeDefinitions,
        IMethodRepository methods,
        IMethodInstanceResolver methodInstances,
        ISymbolFormatter symbols,
        IFieldRepository fields,
        IMetadataPropertyAccessorResolver propertyAccessors,
        MethodInstanceModel associatedPropertyGetter)
    {
        var chains = new LookupTypeChainReader(baseTypes);
        var declaredMethods = new DeclaredMethodResolver(methodInstances, symbols);
        var arguments = new LookupArgumentMatcher(baseTypes, typeDefinitions);
        return new(calls, graphs, stacks,
            new ConstantLookupReader(calls, fields, symbols, associatedPropertyGetter.Definition.Key.Assembly),
            new LookupReceiverReader(chains, typeDefinitions),
            new MemberLookupResolver(
                new MethodLookupResolver(chains, typeDefinitions, methods, declaredMethods, arguments),
                new PropertyLookupResolver(chains,
                    new DeclaredPropertyReader(typeDefinitions, methods, declaredMethods, propertyAccessors), arguments),
                new FieldLookupResolver(chains, typeDefinitions, fields)),
            new LookupAnswerWriter(associatedPropertyGetter),
            new AttributeQueryBodyRewriter());
    }
}
