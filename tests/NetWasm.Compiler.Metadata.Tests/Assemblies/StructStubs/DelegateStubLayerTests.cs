// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies;
using NetWasm.Compiler.Metadata.Assemblies.StructStubs;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.StructStubs;

public sealed class DelegateStubLayerTests
{
    private const string Source = """
        using System.Runtime.InteropServices;
        public delegate int Plain(int a, long b);
        public delegate bool Converted(string a, bool b);
        public delegate int Foreign(System.DateTime a);
        public delegate T Open<T>(T a);
        public interface IInvoke { int Invoke(bool a); }
        public static class Other { public static int Invoke(bool a) => 0; }
        """;

    private static readonly DelegateStubLayer Layer = new(new NativeStructLayoutPlannerFactory(), new NativeMarshallingStubPlanner(),
        new NativeDelegateDeclarationReader(CompiledAssembly.Attributes, new NativeParameterFactsReader()));

    // A delegate type that is not generic gets one stub: the object holding the pointer, then Invoke's own parameters. An
    // interface's or a class's method of that name is no delegate's.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADelegateTypeGetsItsStub(bool disablesRuntimeMarshalling)
    {
        using var assembly = CompiledAssembly.Of(Source);
        var definitions = assembly.Definitions();
        foreach (var token in definitions.Methods.Keys.ToArray())
        {
            definitions.Methods[token] = definitions.Methods[token] with { DisablesRuntimeMarshalling = disablesRuntimeMarshalling };
        }
        var structs = new AssemblyStructSource(definitions);

        foreach (var token in definitions.Methods.Keys.ToArray()) Layer.Lay(definitions, token, structs);

        var laid = definitions.Methods.Values.Where(method => method.NativeDelegateStub is not null)
            .ToDictionary(method => definitions.Types[method.DeclaringType.MetadataToken].Name);
        Assert.Equal(["Converted", "Foreign", "Plain"], laid.Keys.Order(StringComparer.Ordinal));
        Assert.All(laid.Values, invoke =>
        {
            var stub = definitions.Methods[invoke.NativeDelegateStub!.Value.MetadataToken];
            Assert.Equal(invoke.NativeDelegateStub, stub.Key);
            Assert.Equal(invoke.DeclaringType, stub.DeclaringType);
            Assert.True(stub.IsStatic && stub.IsStackTraceHidden);
            Assert.Equal(disablesRuntimeMarshalling, stub.DisablesRuntimeMarshalling);
            Assert.Equal(CliValueKind.ManagedReference, stub.Signature.ParameterTypes[0]);
            Assert.Equal(invoke.Signature.ParameterSignatureTypes, stub.Signature.ParameterSignatureTypes.Skip(1));
            Assert.Equal(invoke.Signature.ReturnSignatureType, stub.Signature.ReturnSignatureType);
            Assert.Equal(stub.Key, stub.NativeMarshallingStub!.NativeMethod);
            Assert.True(stub.NativeMarshallingStub.FunctionPointer!.HeldByFirstArgument);
        });
        MethodSignatureModel Native(string name) =>
            definitions.Methods[laid[name].NativeDelegateStub!.Value.MetadataToken].NativeMarshallingStub!.FunctionPointer!.Native;
        Assert.Equal(laid["Plain"].Signature, Native("Plain"));
        Assert.Equal(disablesRuntimeMarshalling, laid["Converted"].Signature == Native("Converted"));
        // Native code calls such a delegate through a callback of its own, which takes the native arguments and then the pointer.
        // Without runtime marshalling there is none for a string.
        foreach (var (name, invoke) in laid)
        {
            Assert.Equal(name != "Converted" || !disablesRuntimeMarshalling, invoke.NativeDelegateCallback is not null);
            if (invoke.NativeDelegateCallback is not { } key) continue;
            var callback = definitions.Methods[key.MetadataToken];
            Assert.Equal((key, invoke.Key, invoke.DeclaringType), (callback.Key, callback.NativeDelegateCallbackOf!.Value, callback.DeclaringType));
            Assert.True(callback.IsStatic && callback.IsStackTraceHidden && callback.HasManagedBody);
            Assert.Null(callback.NativeCallback!.EntryPoint);
            Assert.Equal(disablesRuntimeMarshalling, callback.DisablesRuntimeMarshalling);
            Assert.Equal([.. Native(name).ParameterSignatureTypes, CliTypeIdentity.FromStackKind(CliValueKind.NativeInt)],
                callback.Signature.ParameterSignatureTypes);
            Assert.Equal(Native(name).ReturnSignatureType, callback.Signature.ReturnSignatureType);
        }
        // The struct of another assembly waits for the compilation, unless nothing is marshalled.
        Assert.Equal(!disablesRuntimeMarshalling, structs.Missed);
    }

    // Native code passes a by-reference argument and every object as a pointer. A calling convention that is not C's leaves the
    // type without a callback.
    [Fact]
    public void ACallbackTakesPointersForReferences()
    {
        using var assembly = CompiledAssembly.Of("public delegate void ByReference(ref int a, out long b); public delegate object Objects(object a, int[] b); " +
            "[System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.FastCall)] public delegate void Fast();");
        var definitions = assembly.Definitions();
        var structs = new AssemblyStructSource(definitions);

        foreach (var token in definitions.Methods.Keys.ToArray()) Layer.Lay(definitions, token, structs);

        var callbacks = definitions.Methods.Values.Where(method => method.NativeDelegateCallbackOf is not null)
            .ToDictionary(callback => definitions.Types[callback.DeclaringType.MetadataToken].Name, callback => callback.Signature);
        Assert.Equal(["ByReference", "Objects"], callbacks.Keys.Order(StringComparer.Ordinal));
        Assert.All(callbacks.Values, signature =>
            Assert.Equal([CliValueKind.NativeInt, CliValueKind.NativeInt, CliValueKind.NativeInt], signature.ParameterTypes));
        Assert.Equal(CliValueKind.NativeInt, callbacks["Objects"].ReturnType);
    }

    // Once the compilation has the struct, the same token is laid again, and a stub's own token is left alone.
    [Fact]
    public void LayingAgainReplacesTheStub()
    {
        using var assembly = CompiledAssembly.Of("public delegate int Converted(bool a);");
        var definitions = assembly.Definitions();
        var structs = new AssemblyStructSource(definitions);

        for (var round = 0; round < 2; round++)
        {
            foreach (var token in definitions.Methods.Keys.ToArray()) Layer.Lay(definitions, token, structs);
        }

        Assert.Single(definitions.Methods.Values, method => method.NativeMarshallingStub is not null);
        Assert.Single(definitions.Methods.Values, method => method.NativeDelegateCallbackOf is not null);
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var definitions = assembly.Definitions();

        Assert.Throws<ArgumentNullException>("definitions", () => Layer.Lay(null!, 1, new AssemblyStructSource(definitions)));
        Assert.Throws<ArgumentNullException>("structs", () => Layer.Lay(definitions, 1, null!));
    }
}
