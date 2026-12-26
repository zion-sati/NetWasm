// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Tests;

internal static class ManagedAssemblyTestFactory
{
    internal static ManagedAssembly Load(string path, NetWasm.Compiler.Core.NativeInterop.INativeImportBinder? binder = null,
        NetWasm.Compiler.Core.NativeInterop.INativeVariadicCallPlanner? variadics = null,
        NetWasm.Compiler.Core.JavaScriptImportBinding? javaScriptBinding = null) =>
        new ManagedAssemblyLoader(
            new ManagedAssemblyImageReader(),
            new ValueTypeDefinitionStackKindResolver(),
            NativeImportReaders.Create(),
            new NativeCallbackDeclarationReader()).Load(path, System.Collections.Immutable.ImmutableDictionary<string, string>.Empty, nativeBinding: binder, nativeVariadics: variadics,
                javaScriptBinding: javaScriptBinding);

    internal static ManagedAssembly Parse(string path, byte[] image, AssemblyIdentityAliases aliases, IValueTypeDefinitionStackKindResolver stackKinds,
        INativeImportDeclarationReader nativeImports, INativeCallbackDeclarationReader? nativeCallbacks = null,
        NetWasm.Compiler.Core.NativeInterop.INativeImportBinder? nativeBinding = null,
        NetWasm.Compiler.Core.NativeInterop.INativeVariadicCallPlanner? nativeVariadics = null,
        NetWasm.Compiler.Core.JavaScriptImportBinding? javaScriptBinding = null, IDefinitionAssigner? definitions = null) =>
        NetWasm.Compiler.Metadata.Assemblies.ManagedAssemblyParserFactory.Create(stackKinds, nativeImports,
            nativeCallbacks ?? new NativeCallbackDeclarationReader(), nativeBinding, nativeVariadics, javaScriptBinding, definitions).Parse(path, image, aliases);
}
