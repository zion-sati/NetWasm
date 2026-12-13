// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Type.GetMethod with a constant name, flags and parameter types answers on a Type known only at run time from the
// classes that declare such a method (RuntimeTypeMethodLookupReducer), as Jint's ObjectInstance asks which class
// overrides its virtual methods; the expected values are desktop .NET 11's for the same source.
public sealed class RuntimeTypeMethodLookupCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AConstantLookupFindsTheMostDerivedDeclarationOfTheRunTimeType(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var application = assets.CompileSource("MethodLookupProbe", Source);
        var result = NetWasmCompiler.Compile(new(application, [assets.CoreLib, .. TestAssets.FrameworkAssemblies(assets.Root)],
            "MethodLookupProbe.EntryPoint", "Run", [new("run", "MethodLookupProbe.EntryPoint", "Run")], Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform@1.0.0/platform"));

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41, target, result.StaticDataEnd));
    }

    // A lookup the binder could answer otherwise throws PlatformNotSupportedException for that type, as does one whose
    // arguments are not the constants the compiler reads; desktop .NET answers these. Its other types are still answered:
    // an overload that cannot accept the arguments leaves no choice.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ALookupWithAChoiceForTheBinderThrowsForThatType(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var application = assets.CompileSource("MethodLookupDeclined", DeclinedSource);
        var result = NetWasmCompiler.Compile(new(application, [assets.CoreLib, .. TestAssets.FrameworkAssemblies(assets.Root)],
            "MethodLookupDeclined.EntryPoint", "Run", [new("run", "MethodLookupDeclined.EntryPoint", "Run")], Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform@1.0.0/platform"));

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41, target, result.StaticDataEnd));
    }

    private const string DeclinedSource = """
        using System;
        using System.Reflection;

        namespace MethodLookupDeclined;

        public class Animal
        {
        }

        public sealed class Dog : Animal
        {
        }

        public class Shape
        {
            public virtual int Area(object scale) => 1;
            public T Pick<T>(string value) => default!;
            public void Feed(Animal animal) { }
            public void Scale(long factor) { }
            public void Store(IComparable value) { }
            public void Read(ref long value) { }
            public void Pack(Uri address) { }
        }

        public sealed class Plain
        {
            public void Feed(Dog dog) { }
        }

        public static class EntryPoint
        {
            private const BindingFlags Public = BindingFlags.Instance | BindingFlags.Public;

            private static readonly object[] Objects = [new Shape(), new Plain(), new int[1]];

            private static int Declined(Func<MethodInfo?> lookup)
            {
                try
                {
                    lookup();
                    return 0;
                }
                catch (PlatformNotSupportedException)
                {
                    return 1;
                }
            }

            public static int Run(int input)
            {
                var shape = Objects[input - 41].GetType();
                var plain = Objects[input - 40].GetType();
                var array = Objects[input - 39].GetType();
                Type parameter = typeof(string);
                var checks = Declined(() => shape.GetMethod("Area", Public, null, [typeof(string)], null));
                checks |= Declined(() => shape.GetMethod("Pick", Public, null, [typeof(string)], null)) << 1;
                checks |= Declined(() => shape.GetMethod("Area", Public | BindingFlags.IgnoreCase, null, [typeof(object)], null)) << 2;
                checks |= Declined(() => shape.GetMethod("Feed", Public, null, [typeof(Dog)], null)) << 3;
                checks |= Declined(() => shape.GetMethod("Scale", Public, null, [typeof(int)], null)) << 4;
                checks |= Declined(() => shape.GetMethod("Store", Public, null, [typeof(string)], null)) << 5;
                checks |= Declined(() => shape.GetMethod("Read", Public, null, [typeof(int).MakeByRefType()], null)) << 6;
                checks |= Declined(() => array.GetMethod("Get", Public, null, [typeof(int)], null)) << 7;
                checks |= Declined(() => shape.GetMethod("Area", Public, null, [parameter], null)) << 8;
                checks |= Declined(() => shape.GetMethod("Area", Public, null, [typeof(object).MakeArrayType()], null)) << 9;
                checks |= Declined(() => shape.GetMethod("Area", Public, null, [typeof(object)], [])) << 10;
                // No choice: Pack(Uri) cannot take a string, and Plain's Feed takes a Dog exactly.
                if (shape.GetMethod("Pack", Public, null, [typeof(string)], null) is null &&
                    plain.GetMethod("Feed", Public, null, [typeof(Dog)], null)?.DeclaringType == typeof(Plain)) checks |= 1 << 11;
                return checks == 4095 ? input + 1 : -checks;
            }
        }
        """;

    private const string Source = """
        using System;
        using System.Reflection;

        namespace MethodLookupProbe;

        public class Base
        {
            public virtual int Get(string key, string receiver) => 0;
            protected virtual bool Probe(string key) => false;
            public virtual bool TryRead(string key, ref int value) => false;
            private int Secret(int value) => value;
            public static int Make(int value) => value;
        }

        public class Middle : Base
        {
            public override int Get(string key, string receiver) => 1;
            public override bool TryRead(string key, ref int value) => true;
        }

        public class Leaf : Middle
        {
            protected override bool Probe(string key) => true;
            private int Secret(int value) => -value;
        }

        public sealed class Other
        {
        }

        public static class EntryPoint
        {
            private const BindingFlags Public = BindingFlags.Instance | BindingFlags.Public;
            private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

            private static readonly object[] Objects = [new Base(), new Middle(), new Leaf(), new Other()];

            // The type of an object the compiler cannot name: the input picks it.
            private static Type Of(int input, int index) => Objects[(input - 41 + index) % Objects.Length].GetType();

            private static Type? Get(Type type) =>
                type.GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)?.DeclaringType;

            private static Type? Probe(Type type) =>
                type.GetMethod("Probe", Hidden, null, [typeof(string)], null)?.DeclaringType;

            private static Type? Secret(Type type) =>
                type.GetMethod("Secret", Hidden, null, [typeof(int)], null)?.DeclaringType;

            private static Type? Make(Type type) =>
                type.GetMethod("Make", BindingFlags.Static | BindingFlags.Public, null, [typeof(int)], null)?.DeclaringType;

            private static Type? Declared(Type type) =>
                type.GetMethod("Get", Public | BindingFlags.DeclaredOnly, null, [typeof(string), typeof(string)], null)
                    ?.DeclaringType;

            private static Type? TryRead(Type type) =>
                type.GetMethod("TryRead", Public, null, [typeof(string), typeof(int).MakeByRefType()], null)?.DeclaringType;

            public static int Run(int input)
            {
                Type base_ = Of(input, 0), middle = Of(input, 1), leaf = Of(input, 2), other = Of(input, 3);
                var checks = 0;
                if (Get(leaf) == typeof(Middle) && Get(middle) == typeof(Middle) && Get(base_) == typeof(Base)) checks |= 1;
                if (Probe(leaf) == typeof(Leaf) && Probe(middle) == typeof(Base)) checks |= 2;
                if (Get(other) is null && Probe(other) is null) checks |= 4;
                if (Secret(leaf) == typeof(Leaf) && Secret(middle) is null && Secret(base_) == typeof(Base)) checks |= 8;
                if (Make(base_) == typeof(Base) && Make(leaf) is null) checks |= 16;
                if (Declared(leaf) is null && Declared(middle) == typeof(Middle)) checks |= 32;
                if (TryRead(leaf) == typeof(Middle) && TryRead(base_) == typeof(Base)) checks |= 64;
                var method = leaf.GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)!;
                if (method.Name == "Get" && method.ReturnType == typeof(int) && method.GetParameters().Length == 2 &&
                    method.GetParameters()[1].ParameterType == typeof(string) && !method.IsStatic) checks |= 128;
                try
                {
                    Get(null!);
                }
                catch (NullReferenceException)
                {
                    checks |= 256;
                }
                return checks == 511 ? input + 1 : -checks;
            }
        }
        """;
}
