// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.TypeReach;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

// A program whose assemblies, the core library aside, refer to an API that changes an ambient context keeps one body per
// runtime-async method: setting an AsyncLocal<T>'s value (a generic instantiation), suppressing the execution context's
// flow, setting a synchronization context, or a core library member that sets an AsyncLocal of its own (cultures, the
// principal, contextual reflection, the current Activity). Reading any of them, or capturing the context, changes
// nothing. A library's own use counts only where the program names the type that holds it.
public sealed class AmbientContextWriterFinderTests
{
    [Theory]
    [InlineData("new System.Threading.AsyncLocal<int>().Value = 1;", true)]
    [InlineData("System.Threading.ExecutionContext.SuppressFlow();", true)]
    [InlineData("System.Threading.SynchronizationContext.SetSynchronizationContext(null);", true)]
    [InlineData("System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;", true)]
    [InlineData("System.Threading.Thread.CurrentThread.CurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;", true)]
    [InlineData("System.Threading.Thread.CurrentPrincipal = null;", true)]
    [InlineData("using var scope = System.Runtime.Loader.AssemblyLoadContext.Default.EnterContextualReflection();", true)]
    [InlineData("System.Diagnostics.Activity.Current = null;", true)]
    [InlineData("new System.Diagnostics.Activity(\"work\").Start().Stop();", true)]
    [InlineData("_ = new System.Diagnostics.ActivitySource(\"source\").StartActivity(\"work\");", true)]
    [InlineData("_ = System.Globalization.CultureInfo.CurrentCulture; _ = System.Diagnostics.Activity.Current;", false)]
    [InlineData("_ = new System.Threading.AsyncLocal<int>().Value; _ = System.Threading.ExecutionContext.Capture();", false)]
    [InlineData("", false)]
    public void FindsAProgramThatChangesAContext(string statement, bool finds)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("ContextWriters", $$"""
            public static class Program
            {
                public static void Run()
                {
                    {{statement}}
                }
            }
            """);
        using var lease = MetadataCompilationTestFactory.Load(library, [assets.CoreLib]);

        Assert.Equal(finds, AmbientContextWriterFinderFactory.Create().Finds(lease.Snapshot));
    }

    // IL may name a writer's member on an array type (a member reference whose parent is the array's type
    // specification); it is no writer.
    [Fact]
    public void AWritersNameOnAnArrayTypeIsNoWriter()
    {
        using var assets = TestAssets.Create();
        var assembly = new System.Reflection.Emit.PersistedAssemblyBuilder(new System.Reflection.AssemblyName("ArrayStart"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("ArrayStart.dll");
        var type = module.DefineType("Program", System.Reflection.TypeAttributes.Public | System.Reflection.TypeAttributes.Abstract |
            System.Reflection.TypeAttributes.Sealed);
        var il = type.DefineMethod("Run", System.Reflection.MethodAttributes.Public | System.Reflection.MethodAttributes.Static, typeof(void),
            [typeof(int[,])]).GetILGenerator();
        il.Emit(System.Reflection.Emit.OpCodes.Ldarg_0);
        il.Emit(System.Reflection.Emit.OpCodes.Call, module.GetArrayMethod(typeof(int[,]), "Start",
            System.Reflection.CallingConventions.HasThis, typeof(void), []));
        il.Emit(System.Reflection.Emit.OpCodes.Ret);
        type.CreateType();
        var path = Path.Combine(assets.Directory, "ArrayStart.dll");
        assembly.Save(path);
        using var lease = MetadataCompilationTestFactory.Load(path, [assets.CoreLib]);

        Assert.False(AmbientContextWriterFinderFactory.Create().Finds(lease.Snapshot));
    }

    // A library's write counts where the program names the type that holds it; the library itself is in either program.
    [Theory]
    [InlineData("Library.Writer.Write();", true)]
    [InlineData("Library.Caller.Run();", true)]
    [InlineData("Library.Reader.Read();", false)]
    public void ALibrarysWriteCountsWhereItsTypeIsNamed(string statement, bool finds)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("Library", """
            namespace Library;
            public static class Writer { public static void Write() => new System.Threading.AsyncLocal<int>().Value = 1; }
            public static class Caller { public static void Run() => Writer.Write(); }
            public static class Reader { public static int Read() => new System.Threading.AsyncLocal<int>().Value; }
            """);
        var program = assets.CompileSource("Program", $"public static class Program {{ public static void Run() {{ {statement} }} }}", library);
        using var lease = MetadataCompilationTestFactory.Load(program, [assets.CoreLib, library]);

        Assert.Equal(finds, AmbientContextWriterFinderFactory.Create().Finds(lease.Snapshot));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var entities = new TypeEntityReader(new RawCilInstructionReader(new RawCilBranchTargetReader()));
        Assert.Throws<ArgumentNullException>(() => new AmbientContextWriterFinder(null!, new Unreached()));
        Assert.Throws<ArgumentNullException>(() => new AmbientContextWriterFinder(entities, null!));
        Assert.Throws<ArgumentNullException>(() => new AmbientContextWriterFinder(entities, new Unreached()).Finds(null!));
    }

    private sealed class Unreached : ITypeReachChecker
    {
        public bool Reaches(MetadataCompilationSnapshot snapshot, IEnumerable<(ManagedAssembly Assembly, TypeDefinitionHandle Type)> types) => false;
    }
}
