// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Type.GetMethod with a constant name, flags and parameter types answers on typeof(X), and on x.GetType() from the
// allocated types x's static type admits (RuntimeTypeMethodLookupReducer); so do GetProperty and GetField with a
// constant name. A Type the method does not make (an argument, a field) keeps the run-time path, which throws. The
// expected values are desktop .NET 11's for the same source, but for that throw.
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
    // arguments are not the constants the compiler reads; desktop .NET answers these. An overload that cannot accept the
    // arguments leaves no choice, and is answered.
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
    // the most derived declaration the receiver's type sees, a private or static one only on the type itself. A Type the
    // method does not make throws.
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

    // What a lookup costs follows the types it is used on: classes the program has, with a member of the name looked up,
    // that no receiver can be, add nothing to it. The lookups' share of the module (their program less the same program
    // without them) beside eight such classes is that beside one, but for a few bytes of wider indices: the lookups' code
    // is the same, while the module's other indices grow with its functions. A case per class would add hundreds of
    // bytes each (its Type object, a comparison and its member's descriptor). The lookups sit in a method of their own:
    // in one with the classes' allocations, eight classes' locals push the lookups' past 127, and each use takes a byte more.
    [Fact]
    public void ALookupDoesNotGrowWithClassesItsReceiverCannotBe()
    {
        using var assets = TestAssets.Create();
        var one = LookupShare(assets, 1);
        var eight = LookupShare(assets, 8);
        Assert.True(Math.Abs(eight - one) <= IndexWidthDrift,
            $"the lookups take {one} bytes beside one unrelated class and {eight} beside eight");
    }

    // The bytes the lookups' share may move by between the two programs as the module's indices widen (in code and in
    // the name section): 33 when measured.
    private const int IndexWidthDrift = 64;

    private static long LookupShare(TestAssets assets, int unrelated) =>
        CompiledSize(assets, SizeSource(unrelated, lookup: true), $"LookupSize{unrelated}") -
        CompiledSize(assets, SizeSource(unrelated, lookup: false), $"LookupSizeNone{unrelated}");

    private static long CompiledSize(TestAssets assets, string source, string name)
    {
        var application = assets.CompileSource(name, source);
        var result = NetWasmCompiler.Compile(new(application, [assets.CoreLib, .. TestAssets.FrameworkAssemblies(assets.Root)],
            "LookupSize.EntryPoint", "Run", [new("run", "LookupSize.EntryPoint", "Run")], Target: WasmTarget.Wasm32,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform@1.0.0/platform"));
        return result.ApplicationModule.Length;
    }

    // Classes with Count, Label and Size members of their own, each allocated and kept, beside lookups of those names on
    // typeof(Target), on a Target's GetType() and on the type of a value that is a Target or a Derived.
    private static string SizeSource(int unrelated, bool lookup)
    {
        var classes = string.Concat(Enumerable.Range(0, unrelated).Select(index => $$"""

            public sealed class Unrelated{{index}} : Counted
            {
                public override int Count => {{index}};
                public int Label = {{index}};
                public int Size(string unit) => unit.Length + {{index}};
            }
            """));
        var objects = string.Join(", ", Enumerable.Range(0, unrelated).Select(index => $"new Unrelated{index}()"));
        var lookups = lookup
            ? """
                    var total = typeof(Target).GetProperty("Count")?.Name.Length ?? 0;
                    total += target.GetType().GetField("Label")?.Name.Length ?? 0;
                    total += target.GetType().GetMethod("Size", BindingFlags.Instance | BindingFlags.Public, null, [typeof(string)], null)?.Name.Length ?? 0;
                    return total + (Pick(input).GetType().GetProperty("Count")?.Name.Length ?? 0);
            """
            : """
                    return target.Count + Pick(input).Count;
            """;
        return $$"""
            using System;
            using System.Reflection;
            using System.Runtime.CompilerServices;

            namespace LookupSize;

            public abstract class Counted
            {
                public abstract int Count { get; }
            }

            public class Target
            {
                public int Count => 1;
                public int Label = 2;
                public int Size(string unit) => unit.Length;
            }

            public sealed class Derived : Target
            {
            }
            {{classes}}

            public static class EntryPoint
            {
                // A Target or a Derived: the lookup on its type walks the two.
                private static Target Pick(int input) => input > 41 ? new Target() : new Derived();

                // The lookups by themselves, so the unrelated classes' reads share none of their code.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Lookups(Target target, int input)
                {
            {{lookups}}
                }

                // The unrelated objects, which the program keeps: their classes are allocated, as a library's would be.
                public static Counted[] Kept = [];

                public static int Run(int input)
                {
                    Kept = [{{objects}}];
                    var total = input;
                    foreach (var counted in Kept)
                    {
                        total += counted.Count;
                    }
                    return total + Lookups(new Target(), input);
                }
            }
            """;
    }

    // Each receiver the compiler reads: a local stored once (typeof or GetType()), `this`, an instance method's argument, a
    // cast, a call's result, a static field and a type argument's constrained GetType(). A local stored twice, a Type two
    // branches make, and a Nullable<T>'s constrained GetType(), are not followed, and throw; so does a walk's case for a
    // type the binder has a choice for, while its other types are answered.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ALookupAnswersOnEachReceiverTheMethodShows(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var application = assets.CompileSource("LookupReceivers", ReceiverSource);
        var result = NetWasmCompiler.Compile(new(application, [assets.CoreLib, .. TestAssets.FrameworkAssemblies(assets.Root)],
            "LookupReceivers.EntryPoint", "Run", [new("run", "LookupReceivers.EntryPoint", "Run")], Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform@1.0.0/platform"));

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41, target, result.StaticDataEnd));
    }

    private const string ReceiverSource = """
        using System;
        using System.Reflection;
        using System.Runtime.CompilerServices;

        namespace LookupReceivers;

        public class Base
        {
            public virtual int Count => 0;
            public int Number = 1;

            public Type? Owner() => GetType().GetProperty("Count")?.DeclaringType;

            public Type? OwnerOf(Base other) => other.GetType().GetField("Number")?.DeclaringType;
        }

        public class Middle : Base
        {
            public override int Count => 1;
        }

        public sealed class Leaf : Middle
        {
            public new int Number = 5;
        }

        // Two Count properties of different types: the binder has a choice for a Twin, and only a Twin's lookup throws.
        public sealed class Twin : Base
        {
            public new string Count => "";
        }

        public struct Point
        {
            public int X;
        }

        public static class EntryPoint
        {
            private const BindingFlags Public = BindingFlags.Instance | BindingFlags.Public;

            private static readonly object[] Objects = [new Base(), new Middle(), new Leaf(), new Twin()];

            private static Base Held = null!;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Base Of(int input, int index) => (Base)Objects[(input - 41 + index) % 4];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Type? FieldOwner<T>(T value) => value!.GetType().GetField("X")?.DeclaringType;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Type? CountOwner<T>(T value) => value!.GetType().GetProperty("Count")?.DeclaringType;

            public static int Run(int input)
            {
                Base middle = Of(input, 1), leaf = Of(input, 2);
                var checks = 0;
                var type = typeof(Leaf);
                if (type.GetProperty("Count")?.DeclaringType == typeof(Middle) &&
                    type.GetField("Number")?.DeclaringType == typeof(Leaf)) checks |= 1;
                var runtime = leaf.GetType();
                if (runtime.GetProperty("Count")?.DeclaringType == typeof(Middle) &&
                    runtime.GetField("Number")?.DeclaringType == typeof(Leaf)) checks |= 2;
                var either = typeof(Base);
                if (input > 100) either = typeof(Leaf);
                try
                {
                    either.GetProperty("Count");
                }
                catch (PlatformNotSupportedException)
                {
                    // Desktop answers this; NetWasm does not follow a local stored twice.
                    checks |= 4;
                }
                if (leaf.Owner() == typeof(Middle) && middle.OwnerOf(leaf) == typeof(Leaf) &&
                    leaf.OwnerOf(middle) == typeof(Base)) checks |= 8;
                Held = leaf;
                if (((Base)Objects[input - 39]).GetType().GetProperty("Count")?.DeclaringType == typeof(Middle) &&
                    Of(input, 1).GetType().GetField("Number")?.DeclaringType == typeof(Base) &&
                    Held.GetType().GetField("Number")?.DeclaringType == typeof(Leaf)) checks |= 16;
                if (FieldOwner(new Point()) == typeof(Point) && CountOwner<Base>(leaf) == typeof(Middle)) checks |= 32;
                try
                {
                    FieldOwner<int?>(3);
                }
                catch (PlatformNotSupportedException)
                {
                    // Desktop answers null (an Int32 has no X); NetWasm leaves a Nullable<T>'s GetType() alone.
                    checks |= 64;
                }
                if (typeof(Base).GetProperty("Count", typeof(int), [])?.DeclaringType == typeof(Base) &&
                    middle.GetType().GetField("Number", Public | BindingFlags.DeclaredOnly) is null &&
                    leaf.GetType().GetField("Number", Public | BindingFlags.DeclaredOnly)?.DeclaringType == typeof(Leaf)) checks |= 128;
                try
                {
                    Of(input, 3).GetType().GetProperty("Count");
                }
                catch (PlatformNotSupportedException)
                {
                    // Desktop throws AmbiguousMatchException.
                    checks |= 256;
                }
                try
                {
                    (input > 100 ? typeof(Leaf) : typeof(Base)).GetProperty("Count");
                }
                catch (PlatformNotSupportedException)
                {
                    // Desktop answers this; NetWasm does not follow a Type two branches make.
                    checks |= 512;
                }
                return checks == 1023 ? input + 1 : -checks;
            }
        }
        """;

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
                var shape = (Shape)Objects[input - 41];
                var wide = (Wide)Objects[input - 40];
                var plain = (Plain)Objects[input - 39];
                var name = shape.GetType().Name == "Shape" ? "Width" : "Size";
                Type[] types = [typeof(Dog)];
                var checks = Declined(() => shape.GetType().GetProperty("Item", Public, null, null, [typeof(Dog)], null));
                checks |= Declined(() => shape.GetType().GetProperty("Item")) << 1;
                checks |= Declined(() => wide.GetType().GetProperty("Size")) << 2;
                checks |= Declined(() => shape.GetType().GetProperty("Width", Public | BindingFlags.IgnoreCase)) << 3;
                checks |= Declined(() => shape.GetType().GetProperty(name)) << 4;
                checks |= Declined(() => shape.GetType().GetField("Field", Public | BindingFlags.FlattenHierarchy)) << 5;
                checks |= Declined(() => shape.GetType().GetProperty("Item", Public, null, null, types, null)) << 6;
                checks |= Declined(() => wide.GetType().GetProperty("Size", typeof(string))) << 7;
                checks |= Declined(() => shape.GetType().GetField(name)) << 8;
                // No choice: Plain's indexer cannot take a string, and Shape's takes one exactly.
                if (plain.GetType().GetProperty("Item", Public, null, null, [typeof(string)], null) is null &&
                    plain.GetType().GetProperty("Item", Public, null, null, [typeof(Dog)], null)?.DeclaringType == typeof(Plain) &&
                    shape.GetType().GetProperty("Item", Public, null, null, [typeof(string)], null)?.DeclaringType == typeof(Shape) &&
                    shape.GetType().GetProperty("Width")?.PropertyType == typeof(int) &&
                    wide.GetType().GetField("Field")?.DeclaringType == typeof(Shape) && wide.GetType().GetField("Nothing") is null) checks |= 1 << 9;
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

            // A Type that arrives from elsewhere, which the lookup cannot see made.
            private static Type Stored = typeof(object);

            // An object the compiler cannot name: the input picks it, a Base or, for Any, anything.
            private static Base Of(int input, int index) => (Base)Objects[(input - 41 + index) % 3];

            private static object Any(int input, int index) => Objects[(input - 41 + index) % Objects.Length];

            private static Type? Count(Base value) => value.GetType().GetProperty("Count")?.DeclaringType;

            private static Type? CountAny(object value) => value.GetType().GetProperty("Count")?.DeclaringType;

            private static Type? Label(Base value) => value.GetType().GetProperty("Label", Hidden)?.DeclaringType;

            private static Type? LabelAny(object value) => value.GetType().GetProperty("Label", Hidden)?.DeclaringType;

            private static Type? Secret(Base value) => value.GetType().GetProperty("Secret", Hidden)?.DeclaringType;

            private static Type? SecretAny(object value) => value.GetType().GetProperty("Secret", Hidden)?.DeclaringType;

            private static Type? Shared(Base value) =>
                value.GetType().GetProperty("Shared", BindingFlags.Static | BindingFlags.Public)?.DeclaringType;

            private static Type? Declared(Base value) =>
                value.GetType().GetProperty("Count", Public | BindingFlags.DeclaredOnly)?.DeclaringType;

            private static PropertyInfo? Indexer(Base value, int which) => which == 0
                ? value.GetType().GetProperty("Item", Public, null, typeof(string), [typeof(string)], null)
                : value.GetType().GetProperty("Item", Public, null, null, [typeof(int)], null);

            private static PropertyInfo? IndexerAny(object value) =>
                value.GetType().GetProperty("Item", Public, null, typeof(string), [typeof(string)], null);

            private static Type? Number(Base value) => value.GetType().GetField("Number")?.DeclaringType;

            private static Type? NumberAny(object value) => value.GetType().GetField("Number")?.DeclaringType;

            private static Type? Tag(Base value) => value.GetType().GetField("Tag", Hidden)?.DeclaringType;

            private static Type? Hid(Base value) => value.GetType().GetField("Hidden", Hidden)?.DeclaringType;

            private static Type? Counter(Base value) =>
                value.GetType().GetField("Counter", BindingFlags.Static | BindingFlags.Public)?.DeclaringType;

            private static Type? LeafOnly(Base value) => value.GetType().GetField("LeafOnly")?.DeclaringType;

            private static int Passed()
            {
                var thrown = 0;
                try
                {
                    Stored.GetProperty("Count");
                }
                catch (PlatformNotSupportedException)
                {
                    thrown |= 1;
                }
                try
                {
                    Stored.GetField("Number");
                }
                catch (PlatformNotSupportedException)
                {
                    thrown |= 2;
                }
                return thrown;
            }

            public static int Run(int input)
            {
                Base base_ = Of(input, 0), middle = Of(input, 1), leaf = Of(input, 2);
                var other = Any(input, 3);
                Stored = leaf.GetType();
                var checks = 0;
                if (Count(leaf) == typeof(Middle) && Count(middle) == typeof(Middle) && Count(base_) == typeof(Base)) checks |= 1;
                if (Label(leaf) == typeof(Leaf) && Label(middle) == typeof(Base)) checks |= 2;
                if (CountAny(other) is null && LabelAny(other) is null && SecretAny(other) is null &&
                    CountAny(leaf) == typeof(Middle) && LabelAny(leaf) == typeof(Leaf)) checks |= 4;
                if (Secret(leaf) == typeof(Leaf) && Secret(middle) is null && Secret(base_) == typeof(Base)) checks |= 8;
                if (Shared(base_) == typeof(Base) && Shared(leaf) is null) checks |= 16;
                if (Declared(leaf) is null && Declared(middle) == typeof(Middle)) checks |= 32;
                if (Indexer(leaf, 0) is { } text && text.PropertyType == typeof(string) && text.DeclaringType == typeof(Base) &&
                    Indexer(leaf, 1) is { } number && number.PropertyType == typeof(int) && IndexerAny(other) is null) checks |= 64;
                if (Number(leaf) == typeof(Leaf) && Number(middle) == typeof(Base) && NumberAny(other) is null) checks |= 128;
                if (Tag(leaf) == typeof(Base) && Hid(leaf) is null && Hid(base_) == typeof(Base) && Hid(middle) is null) checks |= 256;
                if (Counter(base_) == typeof(Base) && Counter(leaf) is null && LeafOnly(leaf) == typeof(Leaf) &&
                    LeafOnly(base_) is null) checks |= 512;
                var property = leaf.GetType().GetProperty("Count")!;
                var field = leaf.GetType().GetField("LeafOnly", Public)!;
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
                // Desktop answers these; NetWasm does not see where the Type was made.
                if (Passed() == 3) checks |= 8192;
                return checks == 16383 ? input + 1 : -checks;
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
                var shape = (Shape)Objects[input - 41];
                var plain = (Plain)Objects[input - 40];
                var array = Objects[input - 39];
                Type parameter = typeof(string);
                var checks = Declined(() => shape.GetType().GetMethod("Area", Public, null, [typeof(string)], null));
                checks |= Declined(() => shape.GetType().GetMethod("Pick", Public, null, [typeof(string)], null)) << 1;
                checks |= Declined(() => shape.GetType().GetMethod("Area", Public | BindingFlags.IgnoreCase, null, [typeof(object)], null)) << 2;
                checks |= Declined(() => shape.GetType().GetMethod("Feed", Public, null, [typeof(Dog)], null)) << 3;
                checks |= Declined(() => shape.GetType().GetMethod("Scale", Public, null, [typeof(int)], null)) << 4;
                checks |= Declined(() => shape.GetType().GetMethod("Store", Public, null, [typeof(string)], null)) << 5;
                checks |= Declined(() => shape.GetType().GetMethod("Read", Public, null, [typeof(int).MakeByRefType()], null)) << 6;
                checks |= Declined(() => array.GetType().GetMethod("Get", Public, null, [typeof(int)], null)) << 7;
                checks |= Declined(() => shape.GetType().GetMethod("Area", Public, null, [parameter], null)) << 8;
                checks |= Declined(() => shape.GetType().GetMethod("Area", Public, null, [typeof(object).MakeArrayType()], null)) << 9;
                checks |= Declined(() => shape.GetType().GetMethod("Area", Public, null, [typeof(object)], [])) << 10;
                // No choice: Pack(Uri) cannot take a string, and Plain's Feed takes a Dog exactly.
                if (shape.GetType().GetMethod("Pack", Public, null, [typeof(string)], null) is null &&
                    plain.GetType().GetMethod("Feed", Public, null, [typeof(Dog)], null)?.DeclaringType == typeof(Plain)) checks |= 1 << 11;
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

            // A Type that arrives from elsewhere, which the lookup cannot see made.
            private static Type Stored = typeof(object);

            // An object the compiler cannot name: the input picks it, a Base or, for Any, anything.
            private static Base Of(int input, int index) => (Base)Objects[(input - 41 + index) % 3];

            private static object Any(int input, int index) => Objects[(input - 41 + index) % Objects.Length];

            private static Type? Get(Base value) =>
                value.GetType().GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)?.DeclaringType;

            private static Type? GetAny(object value) =>
                value.GetType().GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)?.DeclaringType;

            private static Type? Probe(Base value) =>
                value.GetType().GetMethod("Probe", Hidden, null, [typeof(string)], null)?.DeclaringType;

            private static Type? ProbeAny(object value) =>
                value.GetType().GetMethod("Probe", Hidden, null, [typeof(string)], null)?.DeclaringType;

            private static Type? Secret(Base value) =>
                value.GetType().GetMethod("Secret", Hidden, null, [typeof(int)], null)?.DeclaringType;

            private static Type? Make(Base value) =>
                value.GetType().GetMethod("Make", BindingFlags.Static | BindingFlags.Public, null, [typeof(int)], null)?.DeclaringType;

            private static Type? Declared(Base value) =>
                value.GetType().GetMethod("Get", Public | BindingFlags.DeclaredOnly, null, [typeof(string), typeof(string)], null)
                    ?.DeclaringType;

            private static Type? TryRead(Base value) =>
                value.GetType().GetMethod("TryRead", Public, null, [typeof(string), typeof(int).MakeByRefType()], null)?.DeclaringType;

            private static int Passed()
            {
                try
                {
                    Stored.GetMethod("Get", Public, null, [typeof(string), typeof(string)], null);
                    return 0;
                }
                catch (PlatformNotSupportedException)
                {
                    return 1;
                }
            }

            public static int Run(int input)
            {
                Base base_ = Of(input, 0), middle = Of(input, 1), leaf = Of(input, 2);
                var other = Any(input, 3);
                Stored = leaf.GetType();
                var checks = 0;
                if (Get(leaf) == typeof(Middle) && Get(middle) == typeof(Middle) && Get(base_) == typeof(Base)) checks |= 1;
                if (Probe(leaf) == typeof(Leaf) && Probe(middle) == typeof(Base)) checks |= 2;
                if (GetAny(other) is null && ProbeAny(other) is null && GetAny(leaf) == typeof(Middle) &&
                    ProbeAny(leaf) == typeof(Leaf)) checks |= 4;
                if (Secret(leaf) == typeof(Leaf) && Secret(middle) is null && Secret(base_) == typeof(Base)) checks |= 8;
                if (Make(base_) == typeof(Base) && Make(leaf) is null) checks |= 16;
                if (Declared(leaf) is null && Declared(middle) == typeof(Middle)) checks |= 32;
                if (TryRead(leaf) == typeof(Middle) && TryRead(base_) == typeof(Base)) checks |= 64;
                var method = leaf.GetType().GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)!;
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
                if (typeof(Leaf).GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)?.DeclaringType == typeof(Middle) &&
                    typeof(Leaf).GetMethod("Secret", Hidden, null, [typeof(int)], null)?.DeclaringType == typeof(Leaf) &&
                    typeof(Middle).GetMethod("Secret", Hidden, null, [typeof(int)], null) is null &&
                    typeof(Other).GetMethod("Get", Public, null, [typeof(string), typeof(string)], null) is null) checks |= 512;
                // Desktop answers this; NetWasm does not see where the Type was made.
                checks |= Passed() << 10;
                return checks == 2047 ? input + 1 : -checks;
            }
        }
        """;
}
