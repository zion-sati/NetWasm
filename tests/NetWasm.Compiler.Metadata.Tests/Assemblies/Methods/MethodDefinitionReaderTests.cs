// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies.Methods;
using NetWasm.Compiler.Metadata.Assemblies.Interop;
using NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Methods;

public sealed class MethodDefinitionReaderTests
{
    private const string Source = InteropSource.Usings + "using System.Runtime.CompilerServices; using System.Runtime.InteropServices;\n" + InteropSource.Attributes + """
        namespace System.Runtime.InteropServices.JavaScript { public sealed class JavaScriptHostOnlyAttribute : Attribute { } }
        namespace System.Runtime.CompilerServices { public sealed class IntrinsicAttribute : Attribute { } }
        public abstract class Base { public abstract Base Clone(); public virtual void Slot() { } protected virtual void Family() { } }
        public class Derived : Base
        {
            public override Derived Clone() => this;
            public sealed override void Slot() { }
            private static void Hidden<T, U>() { }
            [MethodImpl(MethodImplOptions.AggressiveInlining)] public void Inline() { }
            [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.Synchronized), StackTraceHidden] public void Marked() { }
            [Intrinsic, JavaScriptHostOnly] public void Core() { }
            public async System.Threading.Tasks.Task Async() => await System.Threading.Tasks.Task.Yield();
            public async System.Threading.Tasks.Task Long(int p0, int p1, int p2, int p3, int p4, int p5, int p6, int p7, int p8, int p9, int p10, int p11, int p12, int p13, int p14, int p15, int p16) => await System.Threading.Tasks.Task.Yield();
        }
        [StackTraceHidden] public static class HiddenType { public static void Inside() { } }
        public delegate int Callback(int a);
        public static class Boundary
        {
            [JSImport("go")] public static extern void Go();
            [JSImport("made"), DebuggerNonUserCode] public static void Made() { }
            [DllImport("lib")] public static extern int Flag(bool a);
            [DllImport("lib")] public static extern int Raw(int a);
            [UnmanagedCallersOnly] public static void Called() { }
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Inside")] public static extern void Access(object a);
        }
        public static class Streams
        {
            public static async System.Collections.Generic.IAsyncEnumerable<int> Items() { yield return 1; await System.Threading.Tasks.Task.Yield(); }
        }
        """;

    [Fact]
    public void AMethodsModelIsWhatItsDefinitionSays()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var methods = assembly.Definitions().Methods;
        MethodDefinitionModel Of(string type, string name) => methods.Values.Single(method => method.Name == name &&
            method.DeclaringType == assembly.Key(assembly.Type(type)) && method.Key.MetadataToken is > 0 and < 0x07000000);

        Assert.Equal((true, true, true, false, true), (Of("Base", "Clone").IsAbstract, Of("Base", "Clone").IsVirtual, Of("Base", "Clone").IsNewSlot,
            Of("Base", "Clone").IsFinal, Of("Base", "Clone").IsPublic));
        Assert.Equal((false, false), (Of("Base", "Family").IsPublic, Of("Base", "Family").IsPrivate));
        Assert.Equal((true, false, true), (Of("Derived", "Clone").PreservesBaseOverrides, Of("Derived", "Slot").PreservesBaseOverrides, Of("Derived", "Slot").IsFinal));
        Assert.Equal((true, true, 2), (Of("Derived", "Hidden").IsPrivate, Of("Derived", "Hidden").IsStatic, Of("Derived", "Hidden").GenericArity));
        Assert.Equal((true, false, false), (Of("Derived", "Inline").IsAggressiveInlining, Of("Derived", "Inline").IsNoInlining, Of("Derived", "Inline").IsStackTraceHidden));
        Assert.Equal((true, true, true), (Of("Derived", "Marked").IsNoInlining, Of("Derived", "Marked").IsSynchronized, Of("Derived", "Marked").IsStackTraceHidden));
        Assert.True(Of("HiddenType", "Inside").IsStackTraceHidden);
        Assert.True(Of("Callback", "BeginInvoke").IsDelegateAsynchronousCall && Of("Callback", "EndInvoke").IsDelegateAsynchronousCall);
        Assert.False(Of("Callback", "Invoke").IsDelegateAsynchronousCall || Of("Derived", "Inline").IsDelegateAsynchronousCall);
        Assert.Equal(("go", null, false, 0), (Of("Boundary", "Go").JSImport!.FunctionName, Of("Boundary", "Go").UnboundJSImport,
            Of("Boundary", "Go").RequiresJavaScriptHost, Of("Boundary", "Go").RelativeVirtualAddress));
        // A generated import's own body is set aside.
        Assert.Equal(("made", 0), (Of("Boundary", "Made").JSImport!.FunctionName, Of("Boundary", "Made").RelativeVirtualAddress));
        Assert.NotNull(Of("Boundary", "Called").NativeCallback);
        Assert.NotNull(Of("Boundary", "Access").UnsafeAccessor);
        Assert.NotEqual(0, Of("Derived", "Inline").RelativeVirtualAddress);
        Assert.True(Of("Derived", "Async").IsRuntimeAsync && Of("Derived", "Async").StateMachineMoveNext is not null);
        Assert.False(Of("Derived", "Inline").IsRuntimeAsync);
        // Only the core library's intrinsics and host-only methods are.
        Assert.False(Of("Derived", "Core").IsIntrinsic || Of("Derived", "Core").RequiresJavaScriptHost);
    }

    [Fact]
    public void AnAsyncIteratorsMembersAreRewritten()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var methods = assembly.Definitions().Methods.Values.ToArray();

        var next = methods.Single(method => method.AsyncIteratorMoveNext is not null);
        var dispose = methods.Single(method => method.AsyncIteratorDisposeOf is not null);

        Assert.EndsWith(".MoveNextAsync", next.Name, StringComparison.Ordinal);
        Assert.EndsWith(".DisposeAsync", dispose.Name, StringComparison.Ordinal);
        Assert.Equal(next.Key, dispose.AsyncIteratorDisposeOf);
        Assert.Equal((null, null), (next.AsyncIteratorDisposeOf, dispose.AsyncIteratorMoveNext));
    }

    // Beside a method are its native method before it, and its resumer after it.
    [Fact]
    public void TheMethodsBesideItKeepTheirOrder()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var definitions = assembly.Definitions();
        var order = definitions.Methods.Keys.ToList();
        var flag = definitions.Methods[assembly.Key(assembly.Method("Flag")).MetadataToken];
        var unbound = assembly.Definitions(new NoBinding()).Methods[flag.Key.MetadataToken];
        var raw = definitions.Methods[assembly.Key(assembly.Method("Raw")).MetadataToken];
        var asynchronous = assembly.Key(assembly.Method("Long")).MetadataToken;

        Assert.Equal(order.IndexOf(flag.Key.MetadataToken) - 1, order.IndexOf(flag.NativeMarshallingStub!.NativeMethod.MetadataToken));
        Assert.Equal((null, null), (flag.NativeImport, flag.UnboundNativeImport));
        Assert.Equal((null, "lib"), (unbound.NativeImport, unbound.UnboundNativeImport!.LibraryName));
        Assert.Equal(("lib", null), (raw.NativeImport!.LibraryName, raw.UnboundNativeImport));
        Assert.Equal(asynchronous, definitions.Methods[order[order.IndexOf(asynchronous) + 1]].RuntimeAsyncResumer!.Value.MetadataToken);
    }

    [Fact]
    public void TheCoreLibraryHasIntrinsicsAndHostOnlyMethods()
    {
        using var assembly = CompiledAssembly.Of(Source, CoreLibrary.Name);
        var token = assembly.Key(assembly.Method("Core")).MetadataToken;
        var other = assembly.Key(assembly.Method("Inline")).MetadataToken;
        var import = assembly.Key(assembly.Method("Go")).MetadataToken;
        var hosted = assembly.Definitions().Methods;
        var hostless = assembly.Definitions(host: JavaScriptImportBinding.NoHost).Methods;

        Assert.Equal((true, false), (hosted[token].IsIntrinsic, hosted[token].RequiresJavaScriptHost));
        Assert.Equal((true, true), (hostless[token].IsIntrinsic, hostless[token].RequiresJavaScriptHost));
        Assert.Equal((false, false), (hostless[other].IsIntrinsic, hostless[other].RequiresJavaScriptHost));
        Assert.Equal((true, null, "go"), (hostless[import].RequiresJavaScriptHost, hostless[import].JSImport, hostless[import].UnboundJSImport!.FunctionName));
    }

    private sealed class NoBinding : INativeImportBinder
    {
        public bool Binds(NativeImportDeclaration declaration) => false;
    }
}
