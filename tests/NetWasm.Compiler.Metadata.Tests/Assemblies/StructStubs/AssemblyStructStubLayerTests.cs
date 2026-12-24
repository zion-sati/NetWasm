// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies;
using NetWasm.Compiler.Metadata.Assemblies.StructStubs;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.StructStubs;

public sealed class AssemblyStructStubLayerTests
{
    [Fact]
    public void EveryMethodAndSignatureIsLaidAndThoseThatMissedAStructAreKept()
    {
        using var assembly = CompiledAssembly.Of("""
            public static unsafe class Calls { public static int Go(delegate* unmanaged<int, int> a, delegate* unmanaged<long, int> b) => a(1) + b(1); }
            """);
        var definitions = assembly.Definitions();
        var laid = new List<string>();
        var methods = definitions.Methods.Keys.ToArray();
        var layer = new AssemblyStructStubLayer(new Layer(laid, methods[0]), new Layer(laid, 2));

        layer.Lay(definitions, new AssemblyStructSource(definitions));

        // The method's locals are a standalone signature as well.
        Assert.Equal([.. methods.Select(token => $"import {token:x}"), "pointer 1", "pointer 2", "pointer 3"], laid);
        Assert.Equal([methods[0]], definitions.CrossAssemblyStructMethods);
        Assert.Equal([2], definitions.CrossAssemblyCalliSignatures);
        Assert.Throws<ArgumentNullException>("definitions", () => layer.Lay(null!, new AssemblyStructSource(definitions)));
        Assert.Throws<ArgumentNullException>("structs", () => layer.Lay(definitions, null!));
    }

    private sealed class Layer(List<string> laid, params int[] missing) : INativeStructStubLayer, IFunctionPointerStubLayer
    {
        void INativeStructStubLayer.Lay(AssemblyDefinitions definitions, int token, INativeStructSource structs) => Lay("import", token, structs);

        void IFunctionPointerStubLayer.Lay(AssemblyDefinitions definitions, int row, INativeStructSource structs) => Lay("pointer", row, structs);

        private void Lay(string kind, int item, INativeStructSource structs)
        {
            laid.Add($"{kind} {item:x}");
            if (missing.Contains(item) && structs is IAssemblyStructSource source) source.Missed = true;
        }
    }
}
