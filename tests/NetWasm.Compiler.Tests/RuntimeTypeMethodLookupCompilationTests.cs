// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Type.GetMethod with a constant name, flags and parameter types answers on typeof(X) (RuntimeTypeMethodLookupReducer);
// so do GetProperty and GetField with a constant name. A Type that arrives any other way (an argument, a field, a local,
// a join, an object's GetType()) keeps the run-time path, which throws. The expected values are desktop .NET 11's for the
// same source, but for that throw.
public sealed class RuntimeTypeMethodLookupCompilationTests
{
    [Theory]
    [MemberData(nameof(Levels))]
    public void AConstantLookupOnTypeofFindsTheMostDerivedDeclaration(WasmTarget target, FinalWasmOptimization optimization) =>
        AssertRuns(target, optimization, "MethodLookupProbe", Source);

    // A lookup the binder could answer otherwise throws PlatformNotSupportedException, as does one whose arguments are
    // not the constants the compiler reads; desktop .NET answers these. An overload that cannot accept the arguments
    // leaves no choice, and is answered.
    [Theory]
    [MemberData(nameof(Levels))]
    public void ALookupWithAChoiceForTheBinderThrows(WasmTarget target, FinalWasmOptimization optimization) =>
        AssertRuns(target, optimization, "MethodLookupDeclined", DeclinedSource);

    // GetProperty and GetField with a constant name (and flags, return type and index parameter types) answer the same way:
    // the most derived declaration the type sees, a private or static one only on the type itself.
    [Theory]
    [MemberData(nameof(Levels))]
    public void AConstantPropertyOrFieldLookupOnTypeofFindsTheDeclaration(WasmTarget target, FinalWasmOptimization optimization) =>
        AssertRuns(target, optimization, "MemberLookupProbe", MemberSource);

    // A property or field lookup the binder could answer otherwise throws PlatformNotSupportedException, as does one
    // whose arguments are not the constants the compiler reads (desktop throws AmbiguousMatchException for some).
    [Theory]
    [MemberData(nameof(Levels))]
    public void APropertyOrFieldLookupWithAChoiceForTheBinderThrows(WasmTarget target, FinalWasmOptimization optimization) =>
        AssertRuns(target, optimization, "MemberLookupDeclined", MemberDeclinedSource);

    // Only typeof(X) is answered: a Type from an object's GetType() (this, a value of one known class or of several), an
    // argument, a field, a local or a join throws, where desktop answers.
    [Theory]
    [MemberData(nameof(Levels))]
    public void ALookupOnAnyOtherReceiverThrows(WasmTarget target, FinalWasmOptimization optimization) =>
        AssertRuns(target, optimization, "LookupReceivers", ReceiverSource);

    // Edge cases, each checked against desktop's binder: a non-public member stays hidden without NonPublic, names match
    // exactly (case and all), flags without Instance or Static find nothing, an interface's lookup does not reach
    // object's members, value types, core library types and constants answer, and a null name throws as desktop does.
    [Theory]
    [MemberData(nameof(Levels))]
    public void ALookupOnTypeofAnswersEdgeCasesAsDesktopDoes(WasmTarget target, FinalWasmOptimization optimization) =>
        AssertRuns(target, optimization, "LookupEdges", EdgeSource);

    // The answer may not depend on the optimization level: [] compiles to Array.Empty<Type>(), a call that only O3 and Oz
    // inline. Every level runs on wasm32, and the two ends of the range on wasm64.
    public static TheoryData<WasmTarget, FinalWasmOptimization> Levels => new()
    {
        { WasmTarget.Wasm32, FinalWasmOptimization.O0 },
        { WasmTarget.Wasm32, FinalWasmOptimization.O1 },
        { WasmTarget.Wasm32, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm32, FinalWasmOptimization.Os },
        { WasmTarget.Wasm32, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm64, FinalWasmOptimization.O0 },
        { WasmTarget.Wasm64, FinalWasmOptimization.Oz },
    };

    // An empty parameter list is the same however it is written: [], Array.Empty<Type>(), Type.EmptyTypes and new Type[0],
    // as a method's, a property's and a constructor-less lookup's.
    [Theory]
    [MemberData(nameof(Levels))]
    public void AnEmptyParameterListIsAnsweredHoweverItIsWritten(WasmTarget target, FinalWasmOptimization optimization) =>
        AssertRuns(target, optimization, "EmptyListForms", EmptyListSource);

    private static void AssertRuns(WasmTarget target, FinalWasmOptimization optimization, string name, string source)
    {
        using var assets = TestAssets.Create();
        var application = assets.CompileSource(name, source);
        var result = NetWasmCompiler.Compile(new(application, [assets.CoreLib, .. TestAssets.FrameworkAssemblies(assets.Root)],
            $"{name}.EntryPoint", "Run", [new("run", $"{name}.EntryPoint", "Run")], Target: target, Optimization: optimization,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform@1.0.0/platform"));

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41, target, result.StaticDataEnd));
    }

    // What a lookup costs follows the type it names: classes the program has, with a member of the name looked up, add
    // nothing to it, and neither does a lookup on an object's GetType(), which keeps its run-time path. The lookups' share
    // of the module (their program less the same program without them) beside 32 such classes is that beside one, but for
    // the bytes the module's indices take as they widen with its functions; a case per class would add hundreds of bytes
    // each. The lookups sit in a method of their own, so the classes' allocations share none of their locals.
    [Fact]
    public void ALookupDoesNotGrowWithOtherClasses()
    {
        using var assets = TestAssets.Create();
        var one = LookupShare(assets, 1);
        var many = LookupShare(assets, 32);
        Assert.True(Math.Abs(many - one) <= IndexWidthDrift,
            $"the lookups take {one} bytes beside one unrelated class and {many} beside 32");
    }

    // The bytes the lookups' share may move by between the two programs as the module's indices widen (in code and in
    // the name section). Between 2 and 32 classes the typeof lookups' share grew 51 bytes and the GetType() lookup's 38,
    // neither steadily.
    private const int IndexWidthDrift = 128;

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
    // typeof(Target) and on the type of a value that is a Target or a Derived.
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
                    total += typeof(Target).GetField("Label")?.Name.Length ?? 0;
                    total += typeof(Target).GetMethod("Size", BindingFlags.Instance | BindingFlags.Public, null, [typeof(string)], null)?.Name.Length ?? 0;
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

    private const string EdgeSource = """
        using System;
        using System.Reflection;

        namespace LookupEdges;

        public class Vault
        {
            private int secret = 1;
            private static int Key = 2;
            internal int Shared = 3;
            public int Open = 4;
            private int Hidden => secret;
            private int Peek(int value) => value + Key + Shared;
            public int Total() => Hidden + Peek(0);
        }

        public interface IShape
        {
            int Area { get; }
            int Scale(int factor);
        }

        public struct Point
        {
            public int X;
            public readonly int Length => X;
        }

        public static class Limits
        {
            public const int Max = 3;
        }

        public static class EntryPoint
        {
            private const BindingFlags Public = BindingFlags.Instance | BindingFlags.Public;
            private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

            public static int Run(int input)
            {
                var checks = 0;
                // Non-public members are found only with NonPublic.
                if (typeof(Vault).GetField("secret") is null && typeof(Vault).GetField("Shared") is null &&
                    typeof(Vault).GetProperty("Hidden") is null &&
                    typeof(Vault).GetMethod("Peek", Public, null, [typeof(int)], null) is null &&
                    typeof(Vault).GetField("Key", BindingFlags.Static | BindingFlags.Public) is null) checks |= 1;
                if (typeof(Vault).GetField("secret", Hidden)?.Name == "secret" &&
                    typeof(Vault).GetField("Shared", Hidden)?.Name == "Shared" &&
                    typeof(Vault).GetField("Key", BindingFlags.Static | BindingFlags.NonPublic)?.Name == "Key" &&
                    typeof(Vault).GetProperty("Hidden", Hidden)?.PropertyType == typeof(int) &&
                    typeof(Vault).GetMethod("Peek", Hidden, null, [typeof(int)], null)?.Name == "Peek") checks |= 2;
                // Names match exactly.
                if (typeof(Vault).GetField("open") is null && typeof(Vault).GetField("") is null &&
                    typeof(Vault).GetMethod("total", Public, null, [], null) is null &&
                    typeof(Vault).GetField("Open ") is null) checks |= 4;
                // Flags without Instance or Static find nothing.
                if (typeof(Vault).GetField("Open", BindingFlags.Public) is null &&
                    typeof(Vault).GetField("Open", (BindingFlags)0) is null &&
                    typeof(Vault).GetMethod("Total", BindingFlags.Public, null, [], null) is null &&
                    typeof(Vault).GetField("Open", Public | BindingFlags.DeclaredOnly)?.Name == "Open") checks |= 8;
                // An interface's lookup sees its own members, and not object's.
                if (typeof(IShape).GetProperty("Area")?.DeclaringType == typeof(IShape) &&
                    typeof(IShape).GetMethod("Scale", Public, null, [typeof(int)], null)?.DeclaringType == typeof(IShape) &&
                    typeof(IShape).GetMethod("ToString", Public, null, [], null) is null &&
                    typeof(object).GetMethod("ToString", Public, null, [], null)?.DeclaringType == typeof(object)) checks |= 16;
                // Value types, core library types and constants.
                if (typeof(Point).GetField("X")?.FieldType == typeof(int) &&
                    typeof(Point).GetProperty("Length")?.DeclaringType == typeof(Point) &&
                    typeof(string).GetProperty("Length")?.PropertyType == typeof(int) &&
                    typeof(Limits).GetField("Max")?.Name == "Max") checks |= 32;
                // A null name is no constant: the call keeps its run-time path, which throws as desktop does.
                try
                {
                    typeof(Vault).GetProperty(null!);
                }
                catch (ArgumentNullException)
                {
                    checks |= 64;
                }
                return checks == 127 ? input + 1 : -checks;
            }
        }
        """;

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
        }

        public sealed class Leaf : Base
        {
            public override int Count => 1;
        }

        public static class EntryPoint
        {
            private static readonly object[] Objects = [new Leaf(), new Base()];

            private static Type Held = typeof(Leaf);

            private static int Throws(Func<object?> lookup)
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

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static PropertyInfo? Passed(Type type) => type.GetProperty("Count");

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static object? Local()
            {
                var type = typeof(Leaf);
                var count = type.GetProperty("Count");
                return type.GetField("Number") ?? (object?)count;
            }

            public static int Run(int input)
            {
                var leaf = (Base)Objects[input - 41];
                var checks = Throws(() => leaf.GetType().GetProperty("Count"));
                checks |= Throws(() => leaf.Owner()) << 1;
                checks |= Throws(() => Held.GetField("Number")) << 2;
                checks |= Throws(() => Passed(typeof(Leaf))) << 3;
                checks |= Throws(() => (input > 100 ? typeof(Base) : typeof(Leaf)).GetProperty("Count")) << 4;
                checks |= Throws(() => new Leaf().GetType().GetField("Number")) << 5;
                checks |= Throws(Local) << 6;
                if (typeof(Leaf).GetProperty("Count")?.DeclaringType == typeof(Leaf)) checks |= 1 << 7;
                return checks == 255 ? input + 1 : -checks;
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

        public sealed class Keyed
        {
            public int this[Animal animal] => 0;
        }

        public sealed class Fed
        {
            public Animal this[Dog dog] => null!;
        }

        public static class EntryPoint
        {
            private const BindingFlags Public = BindingFlags.Instance | BindingFlags.Public;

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
                var name = input == 41 ? "Width" : "Size";
                Type[] types = [typeof(Dog)];
                var checks = Declined(() => typeof(Shape).GetProperty("Item", Public, null, null, [typeof(Dog)], null));
                checks |= Declined(() => typeof(Shape).GetProperty("Item")) << 1;
                checks |= Declined(() => typeof(Wide).GetProperty("Size")) << 2;
                checks |= Declined(() => typeof(Shape).GetProperty("Width", Public | BindingFlags.IgnoreCase)) << 3;
                checks |= Declined(() => typeof(Shape).GetProperty(name)) << 4;
                checks |= Declined(() => typeof(Shape).GetField("Field", Public | BindingFlags.FlattenHierarchy)) << 5;
                checks |= Declined(() => typeof(Shape).GetProperty("Item", Public, null, null, types, null)) << 6;
                checks |= Declined(() => typeof(Wide).GetProperty("Size", typeof(string))) << 7;
                checks |= Declined(() => typeof(Shape).GetField(name)) << 8;
                // Desktop answers null: Width is no int[].
                checks |= Declined(() => typeof(Shape).GetProperty("Width", typeof(int).MakeArrayType())) << 9;
                // No choice: Plain's indexer cannot take a string, and Shape's takes one exactly.
                if (typeof(Plain).GetProperty("Item", Public, null, null, [typeof(string)], null) is null &&
                    typeof(Plain).GetProperty("Item", Public, null, null, [typeof(Dog)], null)?.DeclaringType == typeof(Plain) &&
                    typeof(Shape).GetProperty("Item", Public, null, null, [typeof(string)], null)?.DeclaringType == typeof(Shape) &&
                    typeof(Shape).GetProperty("Width")?.PropertyType == typeof(int) &&
                    typeof(Wide).GetField("Field")?.DeclaringType == typeof(Shape) && typeof(Wide).GetField("Nothing") is null) checks |= 1 << 10;
                // A return type the property's type cannot take leaves no choice either.
                if (typeof(Keyed).GetProperty("Item", Public, null, typeof(object), [typeof(Dog)], null) is null &&
                    typeof(Keyed).GetProperty("Item", Public, null, typeof(string), [typeof(Dog)], null) is null &&
                    typeof(Keyed).GetProperty("Item", Public, null, typeof(object), [typeof(Animal)], null) is null &&
                    typeof(Fed).GetProperty("Item", Public, null, typeof(object), [typeof(Dog)], null) is null) checks |= 1 << 11;
                // One the binder could take: desktop answers each with the indexer.
                checks |= Declined(() => typeof(Keyed).GetProperty("Item", Public, null, typeof(int), [typeof(Dog)], null)) << 12;
                checks |= Declined(() => typeof(Keyed).GetProperty("Item", Public, null, typeof(short), [typeof(Dog)], null)) << 13;
                checks |= Declined(() => typeof(Fed).GetProperty("Item", Public, null, typeof(Dog), [typeof(Dog)], null)) << 14;
                // An array with no element types: desktop throws ArgumentNullException.
                checks |= Declined(() => typeof(Keyed).GetProperty("Item", new Type[1])) << 15;
                return checks == 65535 ? input + 1 : -checks;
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

        public sealed class Box<T>
        {
            public T Value = default!;
            public int Count => 0;
        }

        public static class EntryPoint
        {
            private const BindingFlags Public = BindingFlags.Instance | BindingFlags.Public;
            private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

            private static readonly object[] Objects = [new Base(), new Middle(), new Leaf(), new Other()];

            // A Type that arrives from elsewhere.
            private static Type Stored = typeof(object);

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
                var leaf = Objects[input - 39];
                Stored = leaf.GetType();
                var checks = 0;
                if (typeof(Leaf).GetProperty("Count")?.DeclaringType == typeof(Middle) &&
                    typeof(Middle).GetProperty("Count")?.DeclaringType == typeof(Middle) &&
                    typeof(Base).GetProperty("Count")?.DeclaringType == typeof(Base)) checks |= 1;
                if (typeof(Leaf).GetProperty("Label", Hidden)?.DeclaringType == typeof(Leaf) &&
                    typeof(Middle).GetProperty("Label", Hidden)?.DeclaringType == typeof(Base)) checks |= 2;
                if (typeof(Other).GetProperty("Count") is null && typeof(Other).GetProperty("Label", Hidden) is null &&
                    typeof(Other).GetProperty("Secret", Hidden) is null &&
                    typeof(Other).GetProperty("Item", Public, null, typeof(string), [typeof(string)], null) is null &&
                    typeof(Other).GetField("Number") is null) checks |= 4;
                if (typeof(Leaf).GetProperty("Secret", Hidden)?.DeclaringType == typeof(Leaf) &&
                    typeof(Middle).GetProperty("Secret", Hidden) is null &&
                    typeof(Base).GetProperty("Secret", Hidden)?.DeclaringType == typeof(Base)) checks |= 8;
                if (typeof(Base).GetProperty("Shared", BindingFlags.Static | BindingFlags.Public)?.DeclaringType == typeof(Base) &&
                    typeof(Leaf).GetProperty("Shared", BindingFlags.Static | BindingFlags.Public) is null) checks |= 16;
                if (typeof(Leaf).GetProperty("Count", Public | BindingFlags.DeclaredOnly) is null &&
                    typeof(Middle).GetProperty("Count", Public | BindingFlags.DeclaredOnly)?.DeclaringType == typeof(Middle)) checks |= 32;
                if (typeof(Leaf).GetProperty("Item", Public, null, typeof(string), [typeof(string)], null) is { } text &&
                    text.PropertyType == typeof(string) && text.DeclaringType == typeof(Base) &&
                    typeof(Leaf).GetProperty("Item", Public, null, null, [typeof(int)], null) is { } number &&
                    number.PropertyType == typeof(int)) checks |= 64;
                if (typeof(Leaf).GetField("Number")?.DeclaringType == typeof(Leaf) &&
                    typeof(Middle).GetField("Number")?.DeclaringType == typeof(Base) &&
                    typeof(Middle).GetField("Number", Public | BindingFlags.DeclaredOnly) is null &&
                    typeof(Leaf).GetField("Number", Public | BindingFlags.DeclaredOnly)?.DeclaringType == typeof(Leaf)) checks |= 128;
                if (typeof(Leaf).GetField("Tag", Hidden)?.DeclaringType == typeof(Base) && typeof(Leaf).GetField("Hidden", Hidden) is null &&
                    typeof(Base).GetField("Hidden", Hidden)?.DeclaringType == typeof(Base) &&
                    typeof(Middle).GetField("Hidden", Hidden) is null) checks |= 256;
                if (typeof(Base).GetField("Counter", BindingFlags.Static | BindingFlags.Public)?.DeclaringType == typeof(Base) &&
                    typeof(Leaf).GetField("Counter", BindingFlags.Static | BindingFlags.Public) is null &&
                    typeof(Leaf).GetField("LeafOnly")?.DeclaringType == typeof(Leaf) && typeof(Base).GetField("LeafOnly") is null) checks |= 512;
                var property = typeof(Leaf).GetProperty("Count")!;
                var field = typeof(Leaf).GetField("LeafOnly", Public)!;
                if (property.Name == "Count" && property.PropertyType == typeof(int) && property.GetGetMethod() is { IsStatic: false } &&
                    field.Name == "LeafOnly" && field.FieldType == typeof(int) && !field.IsStatic) checks |= 1024;
                if (typeof(Base).GetProperty("Boxed", Public)?.PropertyType == typeof(object) &&
                    typeof(Base).GetProperty("Count", typeof(int))?.DeclaringType == typeof(Base) &&
                    typeof(Base).GetProperty("Count", typeof(string)) is null &&
                    typeof(Base).GetProperty("Boxed", typeof(object), Type.EmptyTypes)?.DeclaringType == typeof(Base)) checks |= 2048;
                if (typeof(Box<int>).GetField("Value")?.FieldType == typeof(int) &&
                    typeof(Box<string>).GetProperty("Count")?.DeclaringType == typeof(Box<string>)) checks |= 4096;
                // Desktop answers these: a generic definition's members, and a Type that arrives from elsewhere.
                checks |= Declined(() => typeof(Box<>).GetField("Value")) << 13;
                checks |= Declined(() => typeof(Box<>).GetProperty("Count")) << 14;
                checks |= Declined(() => Stored.GetProperty("Count")) << 15;
                checks |= Declined(() => Stored.GetField("Number")) << 16;
                checks |= Declined(() => leaf.GetType().GetField("LeafOnly")) << 17;
                return checks == 262143 ? input + 1 : -checks;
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
            public void Label(string text) { }
        }

        public sealed class Plain
        {
            public void Feed(Dog dog) { }
        }

        // A field named as Type's is no Type.EmptyTypes.
        public static class Holder
        {
            public static Type[] EmptyTypes = [typeof(object)];
        }

        public static class EntryPoint
        {
            private const BindingFlags Public = BindingFlags.Instance | BindingFlags.Public;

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
                Type parameter = input == 41 ? typeof(string) : typeof(object);
                var checks = Declined(() => typeof(Shape).GetMethod("Area", Public, null, [typeof(string)], null));
                checks |= Declined(() => typeof(Shape).GetMethod("Pick", Public, null, [typeof(string)], null)) << 1;
                checks |= Declined(() => typeof(Shape).GetMethod("Area", Public | BindingFlags.IgnoreCase, null, [typeof(object)], null)) << 2;
                checks |= Declined(() => typeof(Shape).GetMethod("Feed", Public, null, [typeof(Dog)], null)) << 3;
                checks |= Declined(() => typeof(Shape).GetMethod("Scale", Public, null, [typeof(int)], null)) << 4;
                checks |= Declined(() => typeof(Shape).GetMethod("Store", Public, null, [typeof(string)], null)) << 5;
                checks |= Declined(() => typeof(Shape).GetMethod("Read", Public, null, [typeof(int).MakeByRefType()], null)) << 6;
                checks |= Declined(() => typeof(int[]).GetMethod("Get", Public, null, [typeof(int)], null)) << 7;
                checks |= Declined(() => typeof(Shape).GetMethod("Area", Public, null, [parameter], null)) << 8;
                checks |= Declined(() => typeof(Shape).GetMethod("Area", Public, null, [typeof(object).MakeArrayType()], null)) << 9;
                checks |= Declined(() => typeof(Shape).GetMethod("Area", Public, null, [typeof(object)], [])) << 10;
                checks |= Declined(() => typeof(Shape).GetMethod("Area", Public, null, Holder.EmptyTypes, null)) << 11;
                // An array's Set and Address, which desktop answers.
                checks |= Declined(() => typeof(int[]).GetMethod("Set", Public, null, [typeof(int), typeof(int)], null)) << 12;
                checks |= Declined(() => typeof(int[]).GetMethod("Address", Public, null, [typeof(int)], null)) << 13;
                // No choice: Pack(Uri) cannot take a string, Read(ref long) a long, Label(string) an int or Scale(long) a
                // string, and Plain's Feed takes a Dog exactly.
                if (typeof(Shape).GetMethod("Pack", Public, null, [typeof(string)], null) is null &&
                    typeof(Shape).GetMethod("Read", Public, null, [typeof(long)], null) is null &&
                    typeof(Shape).GetMethod("Label", Public, null, [typeof(int)], null) is null &&
                    typeof(Shape).GetMethod("Scale", Public, null, [typeof(string)], null) is null &&
                    typeof(Plain).GetMethod("Feed", Public, null, [typeof(Dog)], null)?.DeclaringType == typeof(Plain)) checks |= 1 << 14;
                return checks == 32767 ? input + 1 : -checks;
            }
        }
        """;

    private const string Source = """
        using System;
        using System.Reflection;
        using System.Runtime.CompilerServices;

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

        public sealed class Box<T>
        {
            public T Value = default!;
            public T Get() => Value;
        }

        public static class EntryPoint
        {
            private const BindingFlags Public = BindingFlags.Instance | BindingFlags.Public;
            private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

            private static readonly object[] Objects = [new Base(), new Middle(), new Leaf(), new Other()];

            // A Type that arrives from elsewhere.
            private static Type Stored = typeof(object);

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

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Type? GetOf<T>() =>
                typeof(T).GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)?.DeclaringType;

            public static int Run(int input)
            {
                var leaf = Objects[input - 39];
                Stored = leaf.GetType();
                var checks = 0;
                if (typeof(Leaf).GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)?.DeclaringType == typeof(Middle) &&
                    typeof(Middle).GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)?.DeclaringType == typeof(Middle) &&
                    typeof(Base).GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)?.DeclaringType == typeof(Base)) checks |= 1;
                if (typeof(Leaf).GetMethod("Probe", Hidden, null, [typeof(string)], null)?.DeclaringType == typeof(Leaf) &&
                    typeof(Middle).GetMethod("Probe", Hidden, null, [typeof(string)], null)?.DeclaringType == typeof(Base)) checks |= 2;
                if (typeof(Other).GetMethod("Get", Public, null, [typeof(string), typeof(string)], null) is null &&
                    typeof(Other).GetMethod("Probe", Hidden, null, [typeof(string)], null) is null) checks |= 4;
                if (typeof(Leaf).GetMethod("Secret", Hidden, null, [typeof(int)], null)?.DeclaringType == typeof(Leaf) &&
                    typeof(Middle).GetMethod("Secret", Hidden, null, [typeof(int)], null) is null &&
                    typeof(Base).GetMethod("Secret", Hidden, null, [typeof(int)], null)?.DeclaringType == typeof(Base)) checks |= 8;
                if (typeof(Base).GetMethod("Make", BindingFlags.Static | BindingFlags.Public, null, [typeof(int)], null)?.DeclaringType == typeof(Base) &&
                    typeof(Leaf).GetMethod("Make", BindingFlags.Static | BindingFlags.Public, null, [typeof(int)], null) is null) checks |= 16;
                if (typeof(Leaf).GetMethod("Get", Public | BindingFlags.DeclaredOnly, null, [typeof(string), typeof(string)], null) is null &&
                    typeof(Middle).GetMethod("Get", Public | BindingFlags.DeclaredOnly, null, [typeof(string), typeof(string)], null)
                        ?.DeclaringType == typeof(Middle)) checks |= 32;
                if (typeof(Leaf).GetMethod("TryRead", Public, null, [typeof(string), typeof(int).MakeByRefType()], null)?.DeclaringType == typeof(Middle) &&
                    typeof(Base).GetMethod("TryRead", Public, null, [typeof(string), typeof(int).MakeByRefType()], null)?.DeclaringType == typeof(Base)) checks |= 64;
                var method = typeof(Leaf).GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)!;
                if (method.Name == "Get" && method.ReturnType == typeof(int) && method.GetParameters().Length == 2 &&
                    method.GetParameters()[1].ParameterType == typeof(string) && !method.IsStatic) checks |= 128;
                if (typeof(Box<int>).GetMethod("Get", Public, null, Type.EmptyTypes, null)?.ReturnType == typeof(int) &&
                    typeof(Box<string>).GetMethod("Get", Public, null, [], null)?.ReturnType == typeof(string)) checks |= 256;
                if (GetOf<Leaf>() == typeof(Middle)) checks |= 512;
                // Desktop answers these: a generic definition's methods, and a Type that arrives from elsewhere.
                checks |= Declined(() => typeof(Box<>).GetMethod("Get", Public, null, Type.EmptyTypes, null)) << 10;
                checks |= Declined(() => Stored.GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)) << 11;
                checks |= Declined(() => leaf.GetType().GetMethod("Get", Public, null, [typeof(string), typeof(string)], null)) << 12;
                return checks == 8191 ? input + 1 : -checks;
            }
        }
        """;
    // The same lookups with each spelling of "no parameters": none may differ from the others, at any level.
    private const string EmptyListSource = """
        using System;
        using System.Reflection;
        using System.Runtime.CompilerServices;

        namespace EmptyListForms;

        public class Base
        {
            public int Count => 1;
            public int this[int index] => index;
            public int Total() => 1;
        }

        public sealed class Leaf : Base
        {
            public new int Total() => 2;
        }

        public static class EntryPoint
        {
            private const BindingFlags Public = BindingFlags.Instance | BindingFlags.Public;

            // A list another method returns is not a constant, so the lookup keeps its run-time path; NoInlining keeps
            // the call from being replaced by the list at the levels that inline.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Type[] None() => Array.Empty<Type>();

            // Named as Array's, but not the core library's.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static T[] Empty<T>() => new T[0];

            public static int Run(int input)
            {
                var checks = 0;
                // A method, through each spelling.
                if (typeof(Leaf).GetMethod("Total", Public, null, [], null)?.DeclaringType == typeof(Leaf)) checks |= 1;
                if (typeof(Leaf).GetMethod("Total", Public, null, Array.Empty<Type>(), null)?.DeclaringType == typeof(Leaf)) checks |= 2;
                if (typeof(Leaf).GetMethod("Total", Public, null, Type.EmptyTypes, null)?.DeclaringType == typeof(Leaf)) checks |= 4;
                if (typeof(Leaf).GetMethod("Total", Public, null, new Type[0], null)?.DeclaringType == typeof(Leaf)) checks |= 8;
                // An inherited method, and the object's own.
                if (typeof(Leaf).GetMethod("ToString", Public, null, [], null)?.DeclaringType == typeof(object)) checks |= 16;
                // A property with an empty index list, and one whose list is not empty.
                if (typeof(Leaf).GetProperty("Count", typeof(int), [])?.DeclaringType == typeof(Base)) checks |= 32;
                if (typeof(Leaf).GetProperty("Count", typeof(int), Array.Empty<Type>())?.DeclaringType == typeof(Base)) checks |= 64;
                if (typeof(Leaf).GetProperty("Item", typeof(int), [typeof(int)])?.DeclaringType == typeof(Base)) checks |= 128;
                // The empty list no lookup answers, as desktop answers: a method with no such overload.
                if (typeof(Leaf).GetMethod("Missing", Public, null, Array.Empty<Type>(), null) is null) checks |= 256;
                // A list a method returns is not a constant, whatever the method is named.
                try
                {
                    typeof(Leaf).GetMethod("Total", Public, null, None(), null);
                }
                catch (PlatformNotSupportedException)
                {
                    checks |= 512;
                }
                try
                {
                    typeof(Leaf).GetMethod("Total", Public, null, Empty<Type>(), null);
                }
                catch (PlatformNotSupportedException)
                {
                    checks |= 1024;
                }
                return checks == 2047 ? input + 1 : -checks;
            }
        }
        """;
}
