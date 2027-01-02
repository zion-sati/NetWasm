// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies;

public sealed class AssemblyDefinitionTableReaderTests
{
    [Fact]
    public void ItsTablesAreReadOnce()
    {
        using var assembly = CompiledAssembly.Of("""
            using System.Runtime.InteropServices;
            public static class Members
            {
                public const int Literal = 3;
                [DllImport("lib")] public static extern int Import(int a);
                public static async System.Threading.Tasks.Task Async() => await System.Threading.Tasks.Task.Yield();
                public static async System.Collections.Generic.IAsyncEnumerable<int> Items() { yield return 1; await System.Threading.Tasks.Task.Yield(); }
            }
            """);

        var tables = assembly.Tables();

        Assert.Equal((assembly.Identity, false), (tables.Identity, tables.DisablesRuntimeMarshalling));
        // The iterator's GetAsyncEnumerator has a parameter with a default, which is a constant too.
        Assert.Equal([assembly.Key(assembly.Field("Literal")).MetadataToken, 0x08000005], tables.Constants.Keys);
        Assert.Equal([assembly.Key(assembly.Method("Import")).MetadataToken], tables.NativeImports.Keys);
        Assert.Equal([assembly.Method("Async")], tables.StateMachines.Keys);
        Assert.Equal(2, tables.Iterators.Count);
        Assert.Empty(tables.VariadicCalls);
        Assert.Throws<ArgumentNullException>("reader", () => new AssemblyDefinitionTableReader(CompiledAssembly.Attributes,

            new NativeVariadicDeclarationReader(NativeImportReaders.Create(), NativeLibraryBinding.All, NoNativeVariadicCalls.Instance, new NativeMarshallingStubPlanner()), StateMachineFinderFactory.CreateKickoffs(), StateMachineFinderFactory.CreateIteratorMembers()).Read(null!, assembly.Identity, AssignedDefinitions.Image, AssemblyIdentityAliases.Empty));
    }

    [Fact]
    public void AnAssemblyMayDisableRuntimeMarshalling()
    {
        using var assembly = CompiledAssembly.Of("[assembly: System.Runtime.CompilerServices.DisableRuntimeMarshalling] public class Empty { }");

        Assert.True(assembly.Tables().DisablesRuntimeMarshalling);
    }
}
