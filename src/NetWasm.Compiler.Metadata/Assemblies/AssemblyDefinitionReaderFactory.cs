// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Core.JavaScriptInterop;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.Assemblies.Fields;
using NetWasm.Compiler.Metadata.Assemblies.Interop;
using NetWasm.Compiler.Metadata.Assemblies.Methods;
using NetWasm.Compiler.Metadata.Assemblies.Types;
using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.Compiler.Metadata.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.Assemblies;

// Composes the reader of an assembly's definitions, for a program whose native imports and JavaScript host are given.
internal static class AssemblyDefinitionReaderFactory
{
    internal static IAssemblyDefinitionReader Create(IValueTypeDefinitionStackKindResolver stackKinds,
        INativeCallbackDeclarationReader nativeCallbacks, INativeImportBinder nativeBinding, JavaScriptImportBinding host)
    {
        var names = new TypeDefinitionNameReader();
        var enums = new EnumBaseChecker();
        var valueTypes = new ValueTypeBaseChecker();
        var attributeNames = new AttributeTypeNameReader(names);
        var attributes = new AttributeFinder(attributeNames);
        var interop = new InteropDeclarationReader(
            new InteropAttributeReader(attributeNames, new JSImportReader(), new JSExportReader(), new WitNameReader(),
                new JSMarshalAsReader(), new ParameterNameReader(), new NonNullableReader(attributes)),
            new JavaScriptImportBinder(host, JavaScriptSignatureValidatorFactory.CreateImports()),
            new GeneratedExportDecliner(new GeneratedExportWrapperFinder(attributes), JavaScriptSignatureValidatorFactory.CreateExports()));
        var stubs = new NativeMarshallingStubPlanner();
        var methods = new MethodDefinitionReader(interop, new RuntimeAsyncDeclarationReader(new StateMachineBuilderReader()),
            new RuntimeAsyncMethodBuilder(), new NativeImportMethodBuilder(nativeBinding, stubs, new NativeVariadicSignatureLowerer(stubs)), nativeCallbacks,
            new UnsafeAccessorDeclarationReader(new CustomAttributeTypeNameProvider()), attributes, host);
        var types = new TypeDefinitionReader(names, enums, valueTypes, new DelegateBaseChecker(), stackKinds, new EnumMemberReader(),
            new InlineArrayLengthReader(attributeNames), attributes);
        return new AssemblyDefinitionReader(new FieldDefinitionReader(new LiteralValueReader(), new FieldMarshallingReader()), methods,
            new PropertyDefinitionReader(), types, new FieldInitialDataReader(), valueTypes, new FeatureSwitchNameReader(attributes),
            attributes);
    }
}
