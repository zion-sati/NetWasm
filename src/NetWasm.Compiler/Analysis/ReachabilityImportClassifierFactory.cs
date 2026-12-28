// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.GenericConstraints;
using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class ReachabilityImportClassifierFactory(
    IEnumMetadataRequirementClassifier enumMetadataRequirements,
    INativeDeclarationValidator nativeDeclarations) : IReachabilityImportClassifierFactory
{
    private readonly IEnumMetadataRequirementClassifier _enumMetadataRequirements =
        enumMetadataRequirements ?? throw new ArgumentNullException(nameof(enumMetadataRequirements));
    private readonly INativeDeclarationValidator _nativeDeclarations =
        nativeDeclarations ?? throw new ArgumentNullException(nameof(nativeDeclarations));

    public IReachabilityImportClassifier Create(
        ITypeFinder types,
        ITypeDefinitionResolver typeDefinitions,
        IMethodRepository methods,
        IDelegateTypeRecognizer delegateTypes,
        IJavaScriptAsyncBindingResolver javaScriptAsyncBindings,
        IJavaScriptConversionResolver conversions,
        IRuntimeIntrinsicRegistry intrinsics,
        ISymbolFormatter symbols,
        IClosedGenericConstraintValidator constraints,
        bool barebones) =>
        new DiagnosticReachabilityImportClassifier(new GenericConstraintValidatingImportClassifier(
            Compose(
                types,
                typeDefinitions,
                methods,
                delegateTypes,
                javaScriptAsyncBindings,
                intrinsics,
                symbols,
                _enumMetadataRequirements,
                barebones ? _nativeDeclarations : new ReservedImportModuleValidator(_nativeDeclarations),
                conversions),
            constraints), new CompilerDiagnosticProvenanceBinder());

    // The classifier over its readers.
    internal static ReachabilityImportClassifier Compose(
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        IMethodRepository methods,
        IDelegateTypeRecognizer delegateTypes,
        IJavaScriptAsyncBindingResolver javaScriptAsyncBindings,
        IRuntimeIntrinsicRegistry intrinsics,
        ISymbolFormatter symbols,
        IEnumMetadataRequirementClassifier enumMetadataRequirements,
        INativeDeclarationValidator nativeDeclarations,
        IJavaScriptConversionResolver conversions)
    {
        var arrays = new HostArrayReader(typeFinder);
        var objects = new HostObjectReader(typeDefinitions);
        var boundaryConversions = new BoundaryConversionCollector(conversions);
        var strings = new AllocatedStringReader(typeFinder);
        return new(
            new NativeImportReader(nativeDeclarations, typeDefinitions),
            new AsyncBoundaryReader(javaScriptAsyncBindings, typeDefinitions),
            intrinsics,
            new IntrinsicRequirementReader(
                new EnumIntrinsicReader(enumMetadataRequirements, typeDefinitions, strings),
                strings,
                new IntrinsicHelperResolver(typeFinder, methods),
                new RuntimeIntrinsicExceptionRequirementProvider(intrinsics)),
            new JavaScriptImportReader(
                new HostCallbackReader(delegateTypes, typeDefinitions, methods, typeFinder, objects, arrays),
                arrays,
                objects,
                boundaryConversions),
            new ExportConversionReader(boundaryConversions),
            symbols);
    }
}
