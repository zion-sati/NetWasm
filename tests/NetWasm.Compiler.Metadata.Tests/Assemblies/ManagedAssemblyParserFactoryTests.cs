// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies;

public sealed class ManagedAssemblyParserFactoryTests
{
    private const string Source = InteropImport + """
        public static class Calls
        {
            [System.Runtime.InteropServices.JavaScript.JSImport("go")] public static extern void Go();
            [System.Runtime.InteropServices.DllImport("lib")] public static extern int Native(int a);
        }
        """;
    private const string InteropImport =
        "namespace System.Runtime.InteropServices.JavaScript { public sealed class JSImportAttribute(string name) : Attribute { } }\n";

    // Every native library and JavaScript import binds unless the caller says otherwise.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatBindsIsTheCallersChoice(bool restricted)
    {
        using var assembly = CompiledAssembly.Of(Source);
        var parser = restricted
            ? ManagedAssemblyParserFactory.Create(new ValueTypeDefinitionStackKindResolver(), NativeImportReaders.Create(),
                new NativeCallbackDeclarationReader(), new NoBinding(), NoNativeVariadicCalls.Instance, JavaScriptImportBinding.NoHost)
            : ManagedAssemblyParserFactory.Create(new ValueTypeDefinitionStackKindResolver(), NativeImportReaders.Create(),
                new NativeCallbackDeclarationReader());

        using var parsed = parser.Parse("memory/fixture.dll", assembly.Bytes, AssemblyIdentityAliases.Empty);

        var go = parsed.Methods[assembly.Key(assembly.Method("Go")).MetadataToken];
        var native = parsed.Methods[assembly.Key(assembly.Method("Native")).MetadataToken];
        Assert.Equal((restricted, !restricted), (go.UnboundJSImport is not null, go.JSImport is not null));
        Assert.Equal((restricted, !restricted), (native.UnboundNativeImport is not null, native.NativeImport is not null));
    }

    private sealed class NoBinding : INativeImportBinder
    {
        public bool Binds(NativeImportDeclaration declaration) => false;
    }
}
