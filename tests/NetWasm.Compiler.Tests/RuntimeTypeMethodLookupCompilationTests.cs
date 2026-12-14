// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Type.GetMethod with a constant name, flags and parameter types answers on a Type known only at run time from the
// classes that declare such a method (RuntimeTypeMethodLookupReducer), as Jint's ObjectInstance asks which class
// overrides its virtual methods; so do GetProperty and GetField with a constant name. The expected values are desktop
// .NET 11's for the same source.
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

    // GetProperty and GetField with a constant name (and flags, return type and index parameter types) answer the same way:
    // the most derived declaration a Type that only the run knows sees, a private or static one only on the type itself.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AConstantPropertyOrFieldLookupFindsTheDeclarationOfTheRunTimeType(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var application = assets.CompileSource("MemberLookupProbe", MemberSource);
        var result = NetWasmCompiler.Compile(new(application, [assets.CoreLib, .. TestAssets.FrameworkAssemblies(assets.Root)],
            "MemberLookupProbe.EntryPoint", "Run", [new("run", "MemberLookupProbe.EntryPoint", "Run")], Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform@1.0.0/platform"));

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41, target, result.StaticDataEnd));
    }

    // A property or field lookup the binder could answer otherwise throws PlatformNotSupportedException for that type, as
    // does one whose arguments are not the constants the compiler reads (desktop throws AmbiguousMatchException for some).
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void APropertyOrFieldLookupWithAChoiceForTheBinderThrowsForThatType(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var application = assets.CompileSource("MemberLookupDeclined", MemberDeclinedSource);
        var result = NetWasmCompiler.Compile(new(application, [assets.CoreLib, .. TestAssets.FrameworkAssemblies(assets.Root)],
            "MemberLookupDeclined.EntryPoint", "Run", [new("run", "MemberLookupDeclined.EntryPoint", "Run")], Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform@1.0.0/platform"));

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41, target, result.StaticDataEnd));
    }

    private const string MemberDeclinedSource = """
        using System;
        using System.Reflection;

        namespace MemberLookupDeclined;

        public class Animal
        {
        }

        public sealed class Dog : Animal
        {
        }

        public class Shape
        {
            public int this[Animal animal] => 0;
            public int this[string key] => 0;
            public int Size => 1;
            public int Width => 1;
            public int Field = 1;
        }

        public sealed class Wide : Shape
        {
            public new string Size => "";
        }

        public sealed class Plain
        {
            public int this[Dog dog] => 0;
        }

        public static class EntryPoint
        {
            private const BindingFlags Public = BindingFlags.Instance | BindingFlags.Public;

            private static readonly object[] Objects = [new Shape(), new Wide(), new Plain()];

            private static int Declined(Func<object?> lookup)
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
                var wide = Objects[input - 40].GetType();
                var plain = Objects[input - 39].GetType();
                var name = shape.Name == "Shape" ? "Width" : "Size";
                Type[] types = [typeof(Dog)];
                var checks = Declined(() => shape.GetProperty("Item", Public, null, null, [typeof(Dog)], null));
                checks |= Declined(() => shape.GetProperty("Item")) << 1;
                checks |= Declined(() => wide.GetProperty("Size")) << 2;
                checks |= Declined(() => shape.GetProperty("Width", Public | BindingFlags.IgnoreCase)) << 3;
                checks |= Declined(() => shape.GetProperty(name)) << 4;
                checks |= Declined(() => shape.GetField("Field", Public | BindingFlags.FlattenHierarchy)) << 5;
                checks |= Declined(() => shape.GetProperty("Item", Public, null, null, types, null)) << 6;
                checks |= Declined(() => wide.GetProperty("Size", typeof(string))) << 7;
                checks |= Declined(() => shape.GetField(name)) << 8;
                // No choice: Plain's indexer cannot take a string, and Shape's takes one exactly.
                if (plain.GetProperty("Item", Public, null, null, [typeof(string)], null) is null &&
                    plain.GetProperty("Item", Public, null, null, [typeof(Dog)], null)?.DeclaringType == typeof(Plain) &&
                    shape.GetProperty("Item", Public, null, null, [typeof(string)], null)?.DeclaringType == typeof(Shape) &&
                    shape.GetProperty("Width")?.PropertyType == typeof(int) &&
                    wide.GetField("Field")?.DeclaringType == typeof(Shape) && wide.GetField("Nothing") is null) checks |= 1 << 9;
                return checks == 1023 ? input + 1 : -checks;
            }
        }
        """;

    private const string MemberSource = """
        using System;
        using System.Reflection;

        namespace MemberLookupProbe;

        public class Base
        {
            public virtual int Count => 0;
            protected virtual string Label => "base";
            private int Secret => 1;
            public static int Shared { get; set; }
            public string this[string key] => key;
            public int this[int index] => index;
            public object Boxed { get; set; } = null!;
            public int Number = 1;
            protected string Tag = "";
            private int Hidden = 3;
            public static int Counter = 4;
            public int Reveal() => Secret + Hidden + Tag.Length;
        }

        public class Middle : Base
        {
            public override int Count => 1;
        }

        public class Leaf : Middle
        {
            protected override string Label => "leaf";
            private int Secret => 2;
            public new int Number = 5;
            public int LeafOnly = 6;
            public int Reveal2() => Secret;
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

            private static Type? Count(Type type) => type.GetProperty("Count")?.DeclaringType;

            private static Type? Label(Type type) => type.GetProperty("Label", Hidden)?.DeclaringType;

            private static Type? Secret(Type type) => type.GetProperty("Secret", Hidden)?.DeclaringType;

            private static Type? Shared(Type type) =>
                type.GetProperty("Shared", BindingFlags.Static | BindingFlags.Public)?.DeclaringType;

            private static Type? Declared(Type type) =>
                type.GetProperty("Count", Public | BindingFlags.DeclaredOnly)?.DeclaringType;

            private static PropertyInfo? Indexer(Type type, int which) => which == 0
                ? type.GetProperty("Item", Public, null, typeof(string), [typeof(string)], null)
                : type.GetProperty("Item", Public, null, null, [typeof(int)], null);

            private static Type? Number(Type type) => type.GetField("Number")?.DeclaringType;

            private static Type? Tag(Type type) => type.GetField("Tag", Hidden)?.DeclaringType;

            private static Type? Hid(Type type) => type.GetField("Hidden", Hidden)?.DeclaringType;

            private static Type? Counter(Type type) =>
                type.GetField("Counter", BindingFlags.Static | BindingFlags.Public)?.DeclaringType;

            private static Type? LeafOnly(Type type) => type.GetField("LeafOnly")?.DeclaringType;

            public static int Run(int input)
            {
                Type base_ = Of(input, 0), middle = Of(input, 1), leaf = Of(input, 2), other = Of(input, 3);
                var checks = 0;
                if (Count(leaf) == typeof(Middle) && Count(middle) == typeof(Middle) && Count(base_) == typeof(Base)) checks |= 1;
                if (Label(leaf) == typeof(Leaf) && Label(middle) == typeof(Base)) checks |= 2;
                if (Count(other) is null && Label(other) is null && Secret(other) is null) checks |= 4;
                if (Secret(leaf) == typeof(Leaf) && Secret(middle) is null && Secret(base_) == typeof(Base)) checks |= 8;
                if (Shared(base_) == typeof(Base) && Shared(leaf) is null) checks |= 16;
                if (Declared(leaf) is null && Declared(middle) == typeof(Middle)) checks |= 32;
                if (Indexer(leaf, 0) is { } text && text.PropertyType == typeof(string) && text.DeclaringType == typeof(Base) &&
                    Indexer(leaf, 1) is { } number && number.PropertyType == typeof(int) && Indexer(other, 0) is null) checks |= 64;
                if (Number(leaf) == typeof(Leaf) && Number(middle) == typeof(Base) && Number(other) is null) checks |= 128;
                if (Tag(leaf) == typeof(Base) && Hid(leaf) is null && Hid(base_) == typeof(Base) && Hid(middle) is null) checks |= 256;
                if (Counter(base_) == typeof(Base) && Counter(leaf) is null && LeafOnly(leaf) == typeof(Leaf) &&
                    LeafOnly(base_) is null) checks |= 512;
                var property = leaf.GetProperty("Count")!;
                var field = leaf.GetField("LeafOnly", Public)!;
                if (property.Name == "Count" && property.PropertyType == typeof(int) && property.GetGetMethod() is { IsStatic: false } &&
                    field.Name == "LeafOnly" && field.FieldType == typeof(int) && !field.IsStatic) checks |= 1024;
                if (typeof(Leaf).GetProperty("Count")?.DeclaringType == typeof(Middle) &&
                    typeof(Base).GetProperty("Boxed", Public)?.PropertyType == typeof(object) &&
                    typeof(Base).GetProperty("Count", typeof(int))?.DeclaringType == typeof(Base) &&
                    typeof(Base).GetProperty("Count", typeof(string)) is null &&
                    typeof(Base).GetProperty("Boxed", typeof(object), Type.EmptyTypes)?.DeclaringType == typeof(Base) &&
                    typeof(Base).GetField("Counter", BindingFlags.Static | BindingFlags.Public)?.DeclaringType == typeof(Base) &&
                    typeof(Leaf).GetField("Hidden", Hidden) is null) checks |= 2048;
                try
                {
                    Count(null!);
                }
                catch (NullReferenceException)
                {
                    checks |= 4096;
                }
                return checks == 8191 ? input + 1 : -checks;
            }
        }
        """;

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
