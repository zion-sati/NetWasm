// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.Assemblies.StructStubs;
using NetWasm.Compiler.Metadata.Assemblies.Types;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata.Assemblies;

// Composes the parser of one compilation's assemblies. As every native library binds unless the caller says which do, a
// JavaScript host binds the imports.
internal static class ManagedAssemblyParserFactory
{
    internal static IManagedAssemblyParser Create(
        IValueTypeDefinitionStackKindResolver stackKinds,
        INativeImportDeclarationReader nativeImports,
        INativeCallbackDeclarationReader nativeCallbacks,
        INativeImportBinder? nativeBinding = null,
        INativeVariadicCallPlanner? nativeVariadics = null,
        JavaScriptImportBinding? javaScriptBinding = null,
        IDefinitionAssigner? definitions = null)
    {
        var binder = nativeBinding ?? NativeLibraryBinding.All;
        var names = new TypeDefinitionNameReader();
        var enums = new EnumBaseChecker();
        // The substitution reader, its type and signature names given by one naming Strategy.
        var substitutionNames = new SubstitutionSignatureTypeNameProvider();
        var stubs = new NativeMarshallingStubPlanner();
        var importStubs = new NativeStructStubLayer(new NativeStructLayoutPlannerFactory(), stubs);
        var functionPointerStubs = new FunctionPointerStubLayer(new NativeStructLayoutPlannerFactory(), stubs);
        var attributes = new AttributeFinder(new AttributeTypeNameReader(names));
        var delegateStubs = new DelegateStubLayer(new NativeStructLayoutPlannerFactory(), stubs,
            new NativeDelegateDeclarationReader(attributes, new NativeParameterFactsReader()));
        return new ManagedAssemblyParser(
            new EnumDefinitionValidator(enums, names),
            definitions ?? new ImageDefinitionAssigner(),
            new AssemblyDefinitionTableReader(attributes,
                new NativeVariadicDeclarationReader(nativeImports, binder, nativeVariadics ?? NoNativeVariadicCalls.Instance, stubs), StateMachineFinderFactory.CreateKickoffs(), StateMachineFinderFactory.CreateIteratorMembers()),
            AssemblyDefinitionReaderFactory.Create(stackKinds, nativeCallbacks, binder, javaScriptBinding ?? JavaScriptImportBinding.HostInterop),
            new FeatureSwitchSubstitutionReader(new EmbeddedResourceReader(), new TypeDefinitionNameFormatter(substitutionNames),
                new MethodSignatureNameFormatter(substitutionNames)),
            new AssemblyStructSourceFactory(),
            new AssemblyStructStubLayer(importStubs, functionPointerStubs, delegateStubs),
            new CrossAssemblyStructStubLayer(importStubs, functionPointerStubs, delegateStubs),
            new ManifestResourceReader());
    }
}
