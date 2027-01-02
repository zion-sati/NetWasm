// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// The analyzer of a finished program, for a stage after the analysis. The analysis builds its own, from the services it holds.
internal sealed class TypeObjectProducibilityAnalyzerFactory(
    ITypeFinderFactory typeFinders,
    ITypeIdentityResolverFactory identities,
    ITypeDefinitionResolverFactory definitions,
    IBaseTypeIdentityResolverFactory baseTypeIdentities,
    IBaseTypeResolverFactory baseTypes,
    IImplementedInterfaceResolverFactory interfaces,
    INullableTypeResolver nullableTypes,
    IMethodRepositoryFactory methods,
    IMethodInstanceResolverFactory methodInstances,
    ISymbolFormatterFactory symbols,
    ICalledMethodResolverFactory calledMethods) : ITypeObjectProducibilityAnalyzerFactory
{
    private readonly ITypeFinderFactory _typeFinders = typeFinders ?? throw new ArgumentNullException(nameof(typeFinders));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly ITypeDefinitionResolverFactory _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly IBaseTypeIdentityResolverFactory _baseTypeIdentities =
        baseTypeIdentities ?? throw new ArgumentNullException(nameof(baseTypeIdentities));
    private readonly IBaseTypeResolverFactory _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    private readonly IImplementedInterfaceResolverFactory _interfaces = interfaces ?? throw new ArgumentNullException(nameof(interfaces));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));
    private readonly IMethodRepositoryFactory _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolverFactory _methodInstances =
        methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatterFactory _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ICalledMethodResolverFactory _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public ITypeObjectProducibilityAnalyzer Create(MetadataCompilationSnapshot metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var identities = _identities.Create(metadata);
        var definitions = _definitions.Create(metadata);
        var interfaces = _interfaces.Create(metadata);
        var bases = _baseTypes.Create(_typeFinders.Create(metadata), identities, _baseTypeIdentities.Create(metadata));
        return new TypeObjectProducibilityAnalyzer(
            new RuntimeTypeFactsClosurePlanner(bases, definitions, identities, interfaces, _nullableTypes),
            new TypeTableScanReader(
                _calledMethods.Create(_methods.Create(metadata), _methodInstances.Create(metadata), _symbols.Create(metadata)),
                new ConstructedTypeLookupReader(new NonFallthroughEntryFinder())),
            new ConstructionFactsReader(bases, interfaces, definitions, identities));
    }
}
