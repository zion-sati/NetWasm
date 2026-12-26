// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies;
using NetWasm.Compiler.Metadata.Assemblies.StructStubs;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.StructStubs;

public sealed class CrossAssemblyStructStubLayerTests
{
    [Fact]
    public void OnlyThoseThatNeedAnotherAssemblysStructsAreLaid()
    {
        using var assembly = CompiledAssembly.Of("public static class Calls { public static void Go() { } }");
        var definitions = assembly.Definitions();
        definitions.CrossAssemblyStructMethods.Add(0x06000001);
        definitions.CrossAssemblyCalliSignatures.Add(3);
        definitions.CrossAssemblyDelegates.Add(0x06000002);
        var laid = new List<string>();
        var layer = new CrossAssemblyStructStubLayer(new Layer(laid), new Layer(laid), new Layer(laid));

        layer.Lay(definitions, new AssemblyStructSource(definitions));

        Assert.Equal(["import 6000001", "pointer 3", "delegate 6000002"], laid);
        Assert.Throws<ArgumentNullException>("definitions", () => layer.Lay(null!, new AssemblyStructSource(definitions)));
        Assert.Throws<ArgumentNullException>("compilation", () => layer.Lay(definitions, null!));
    }

    private sealed class Layer(List<string> laid, params int[] missing) : INativeStructStubLayer, IFunctionPointerStubLayer, IDelegateStubLayer
    {
        void INativeStructStubLayer.Lay(AssemblyDefinitions definitions, int token, INativeStructSource structs) => Lay("import", token, structs);

        void IFunctionPointerStubLayer.Lay(AssemblyDefinitions definitions, int row, INativeStructSource structs) => Lay("pointer", row, structs);

        void IDelegateStubLayer.Lay(AssemblyDefinitions definitions, int token, INativeStructSource structs) => Lay("delegate", token, structs);

        private void Lay(string kind, int item, INativeStructSource structs)
        {
            laid.Add($"{kind} {item:x}");
            if (missing.Contains(item) && structs is IAssemblyStructSource source) source.Missed = true;
        }
    }
}
