// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// DataAnnotations' validation table: ValidatedPropertyTable.Of answers, for each run-time type that carries a
// validation attribute on itself or on a property, its attributes and its public instance properties (most-derived
// declaration first, each name once) with their types and their validation and display attributes, merged over the
// declarations of the same name from the base down as TypeDescriptor merges them: an attribute on a base's declaration
// that an override replaces stays only if its usage is inherited (one on the declaring member stays), and a later one
// of the same type replaces it in place unless the usage allows multiple.
// GetValue reads a property by its index there. Other types answer null. The marker types are this source's own,
// found by name as the compiler finds DataAnnotations' (System.ComponentModel.Annotations' ValidatedPropertyTable.cs).
// Each case compares what the program sees with the text it expects and returns 0 when they match.
public sealed class ValidatedPropertyTableCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace System.ComponentModel.DataAnnotations
        {
            public abstract class ValidationAttribute : Attribute { public abstract int Weight { get; } }

            [AttributeUsage(AttributeTargets.Property | AttributeTargets.Class)]
            public sealed class MaxAttribute(int max) : ValidationAttribute { public override int Weight => max; }

            [AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
            public sealed class TagAttribute(int tag) : ValidationAttribute { public override int Weight => tag; }

            [AttributeUsage(AttributeTargets.Property, Inherited = false)]
            public sealed class LocalAttribute : ValidationAttribute { public override int Weight => 0; }

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class DisplayAttribute : Attribute { public string? Name { get; set; } }

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class OtherAttribute : Attribute { }

            internal static class ValidatedPropertyTable
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                internal static ValidatedType? Of(Type type) => type is null ? null : throw new PlatformNotSupportedException("table");

                [MethodImpl(MethodImplOptions.NoInlining)]
                internal static object? GetValue(Type type, object instance, int index) =>
                    type is null ? null : throw new PlatformNotSupportedException("value");

                [MethodImpl(MethodImplOptions.NoInlining)]
                internal static ValidatedProperty[]? UnattributedOf(Type type) =>
                    type is null ? null : throw new PlatformNotSupportedException("unattributed");
            }

            internal sealed class ValidatedType(Attribute[] attributes, ValidatedProperty[] properties)
            {
                public Attribute[] Attributes => attributes;
                public ValidatedProperty[] Properties => properties;
            }

            internal sealed class ValidatedProperty(string name, Type propertyType, Attribute[] attributes)
            {
                public string Name => name;
                public Type PropertyType => propertyType;
                public Attribute[] Attributes => attributes;
            }
        }

        namespace Validated
        {
            using System.ComponentModel.DataAnnotations;

            public class Plain { public int A { get; set; } }

            public class Base
            {
                [Max(10), Tag(5)] public virtual int Level { get; set; }
                [Display(Name = "shown"), Local] public string? Shown { get; set; }
                [Other] public int Unchecked { get; set; }
                [Max(1)] public static int Static { get; set; }
                [Max(2)] private int Hidden { get; set; }
                [Max(3)] public int WriteOnly { set { } }
                public int this[int index] => index;
            }

            public class Derived : Base
            {
                [Tag(1), Max(20), Local] public override int Level { get; set; }
                [Tag(2)] public string? Extra { get; set; }
            }

            [Max(4)] public class Typed { public int? A { get; set; } }

            public class Generic<T> { [Max(3)] public T? Value { get; set; } }

            public struct Point { [Max(9)] public int X { get; set; } }

            public abstract class Shape { [Max(1)] public int Sides { get; set; } }

            public class Labeled { [Display(Name = "l")] public int L { get; set; } public int M { get; set; } }

            public static class EntryPoint
            {
                private static string Code(Type type) =>
                    type == typeof(int) ? "i" : type == typeof(string) ? "s" : type == typeof(int?) ? "n" : "?";

                private static string Name(Attribute attribute) => attribute switch
                {
                    MaxAttribute max => "Max" + max.Weight,
                    TagAttribute tag => "Tag" + tag.Weight,
                    LocalAttribute => "Local",
                    DisplayAttribute display => "Display" + display.Name,
                    _ => "?",
                };

                private static string Names(Attribute[] attributes)
                {
                    var text = "[";
                    for (var index = 0; index < attributes.Length; index++) text += (index > 0 ? "," : "") + Name(attributes[index]);
                    return text + "]";
                }

                private static string Describe(Type type)
                {
                    if (ValidatedPropertyTable.Of(type) is not { } table) return "-";
                    var text = "T" + Names(table.Attributes);
                    foreach (var property in table.Properties)
                        text += "|" + property.Name + ":" + Code(property.PropertyType) + ":" + Names(property.Attributes);
                    return text;
                }

                private static string Value(Type type, object instance, int index) =>
                    ValidatedPropertyTable.GetValue(type, instance, index) is { } value ? value.ToString()! : "null";

                private static string Others(Type type)
                {
                    if (ValidatedPropertyTable.UnattributedOf(type) is not { } properties) return "-";
                    var text = "";
                    foreach (var property in properties)
                        text += "|" + property.Name + ":" + Code(property.PropertyType) + ":" + Names(property.Attributes);
                    return text;
                }

                public static int Run(int input)
                {
                    var derived = new Derived { Level = 4, Extra = "e", Shown = "s" };
                    var point = new Point { X = 6 };
                    var generic = new Generic<string> { Value = "g" };
                    var labeled = new Labeled { L = 7, M = 8 };
                    var (actual, expected) = input switch
                    {
                        1 => (Describe(typeof(Plain)), "-"),
                        2 => (Describe(typeof(Base)), "T[]|Level:i:[Max10,Tag5]|Shown:s:[Displayshown,Local]"),
                        3 => (Describe(typeof(Derived)), "T[]|Level:i:[Max20,Tag5,Tag1,Local]|Extra:s:[Tag2]|Shown:s:[Displayshown,Local]"),
                        4 => (Describe(typeof(Typed)), "T[Max4]"),
                        5 => (Describe(generic.GetType()), "T[]|Value:s:[Max3]"),
                        6 => (Describe(typeof(Point)), "T[]|X:i:[Max9]"),
                        7 => (Describe(typeof(Shape)), "-"),
                        8 => (Value(typeof(Derived), derived, 0) + Value(typeof(Derived), derived, 1) + Value(typeof(Derived), derived, 2), "4es"),
                        9 => (Value(typeof(Point), point, 0) + Value(typeof(Generic<string>), generic, 0), "6g"),
                        10 => (Value(typeof(Plain), new Plain(), 0) + Value(typeof(Derived), derived, 9), "nullnull"),
                        11 => (Others(typeof(Base)) + Others(typeof(Derived)) + Others(typeof(Typed)) + Others(typeof(Plain)) +
                            Others(typeof(Point)), "|Unchecked:i:[]|Unchecked:i:[]|A:n:[]--"),
                        12 => (Describe(typeof(Labeled)) + Value(typeof(Labeled), labeled, 0) + Others(typeof(Labeled)),
                            "T[]|L:i:[Displayl]null|M:i:[]"),
                        _ => ("", "?"),
                    };
                    return actual == expected ? 0 : 1;
                }
            }
        }
        """;

    public static TheoryData<WasmTarget, FinalWasmOptimization, int> Cases()
    {
        var data = new TheoryData<WasmTarget, FinalWasmOptimization, int>();
        foreach (var (target, optimization) in new[]
        {
            (WasmTarget.Wasm32, FinalWasmOptimization.O0), (WasmTarget.Wasm32, FinalWasmOptimization.Oz),
            (WasmTarget.Wasm64, FinalWasmOptimization.O3),
        })
        {
            for (var input = 1; input <= 12; input++) data.Add(target, optimization, input);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void TheTableAnswersEachRunTimeTypesValidatedProperties(WasmTarget target, FinalWasmOptimization optimization,
        int input)
    {
        var (module, staticDataEnd, directory) = Compiled(target, optimization);
        Assert.Equal(0, ExecuteWithStandardWasiNode(module, directory, input, target, staticDataEnd));
    }

    // A standalone DataAnnotations stub, for the tests that compile their own library.
    private const string StubTable = """

        public abstract class ValidationAttribute : Attribute { }
        public sealed class DisplayAttribute : Attribute { }

        public static class ValidatedPropertyTable
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static ValidatedType? Of(Type type) => type is null ? null : throw new PlatformNotSupportedException("table");

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static object? GetValue(Type type, object instance, int index) =>
                type is null ? null : throw new PlatformNotSupportedException("value");

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static ValidatedProperty[]? UnattributedOf(Type type) =>
                type is null ? null : throw new PlatformNotSupportedException("unattributed");
        }

        public sealed class ValidatedType(Attribute[] attributes, ValidatedProperty[] properties)
        {
            public Attribute[] Attributes => attributes;
            public ValidatedProperty[] Properties => properties;
        }

        public sealed class ValidatedProperty(string name, Type propertyType, Attribute[] attributes)
        {
            public string Name => name;
            public Type PropertyType => propertyType;
            public Attribute[] Attributes => attributes;
        }
        """;

    private const string StubUsings = """
        using System;
        using System.Runtime.CompilerServices;
        namespace System.ComponentModel.DataAnnotations;
        """;

    // An attribute the compiler can't build (its named property is gone from the library the program runs with) makes
    // its type's entry throw PlatformNotSupportedException with the reason when it is asked for; the build succeeds. A
    // generic instantiation is named by its canonical name. GetValue and UnattributedOf answer null for such a type, as
    // Validator never asks them about a type whose entry threw.
    [Fact]
    public void ATypeWhoseAttributesCannotBeBuiltThrowsWhenItsEntryIsAskedFor()
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("ValidatedPropertyTableAnnotations", StubUsings + StubTable + """

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class WeightedAttribute : ValidationAttribute { public int Weight { get; set; } }
            """);
        var application = assets.CompileSource("ValidatedPropertyTableUnbuilt", """
            using System;
            using System.ComponentModel.DataAnnotations;
            namespace Validated;

            public class Heavy { [Weighted(Weight = 3)] public int A { get; set; } public int B { get; set; } }

            public class HeavyOf<T> { [Weighted(Weight = 3)] public T? A { get; set; } }

            public static class EntryPoint
            {
                private const string Reason = "' needs attributes the compiler could not build: ";

                public static int Run(int input)
                {
                    if (ValidatedPropertyTable.GetValue(typeof(Heavy), new Heavy(), 0) is not null ||
                        ValidatedPropertyTable.UnattributedOf(typeof(Heavy)) is not null)
                    {
                        return 4;
                    }
                    try { _ = ValidatedPropertyTable.Of(typeof(HeavyOf<string>)); return 5; }
                    catch (PlatformNotSupportedException error) when (error.Message.StartsWith("Validating '[",
                        StringComparison.Ordinal) && error.Message.Contains("HeavyOf`1<", StringComparison.Ordinal) &&
                        error.Message.Contains(Reason, StringComparison.Ordinal))
                    {
                    }
                    try { return ValidatedPropertyTable.Of(typeof(Heavy)) is null ? 1 : 2; }
                    catch (PlatformNotSupportedException error)
                    {
                        return error.Message.StartsWith("Validating 'Validated.Heavy" + Reason, StringComparison.Ordinal)
                            ? 0 : 3;
                    }
                }
            }
            """, library);
        // The library the program runs with: the attribute has no Weight to set.
        _ = assets.CompileSource("ValidatedPropertyTableAnnotations", StubUsings + StubTable + """

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class WeightedAttribute : ValidationAttribute { }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            application, [assets.CoreLib, library], "Validated.EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0));

        Assert.Equal(0, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }

    // The compiler answers the table's calls by the signatures it knows; a library whose method takes other arguments
    // fails the build rather than getting an answer built for another stack.
    [Fact]
    public void ATableMethodWithAnotherSignatureFailsTheBuild()
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("ValidatedPropertyTableAnnotations", StubUsings + StubTable.Replace(
            "GetValue(Type type, object instance, int index)", "GetValue(Type type, object instance)", StringComparison.Ordinal) +
            """

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class MaxAttribute : ValidationAttribute { }
            """);
        var application = assets.CompileSource("ValidatedPropertyTableSkewed", """
            using System.ComponentModel.DataAnnotations;
            namespace Validated;

            public class Checked { [Max] public int A { get; set; } }

            public static class EntryPoint
            {
                public static int Run(int input) =>
                    ValidatedPropertyTable.GetValue(typeof(Checked), new Checked { A = input }) is null ? 1 : 0;
            }
            """, library);

        var exception = Record.Exception(() => NetWasmCompiler.Compile(new CompilerOptions(
            application, [assets.CoreLib, library], "Validated.EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0)));

        Assert.NotNull(exception);
        Assert.Contains("The call takes 3 arguments.", exception.ToString(), StringComparison.Ordinal);
    }

    // A program pays for what it reaches. A getter is built in only where its property carries a ValidationAttribute, the
    // only values Validator reads: a property with only a DisplayAttribute is listed without one. The properties that
    // carry neither are named only where the program reaches UnattributedOf, as TryValidateProperty and ValidateProperty
    // do. The unlisted property is declared first, so the listed ones keep their own indexes (0 and 1).
    [Theory]
    [InlineData(false, FinalWasmOptimization.O0)]
    [InlineData(true, FinalWasmOptimization.O0)]
    [InlineData(false, FinalWasmOptimization.Oz)]
    [InlineData(true, FinalWasmOptimization.Oz)]
    public void AProgramPaysOnlyForTheGettersAndNamesItReaches(bool reachesUnattributed, FinalWasmOptimization optimization)
    {
        const string Program = """
            namespace Quiet
            {
                using System;
                using System.ComponentModel.DataAnnotations;

                public class Holder
                {
                    public string QuietUnlistedProperty => "quiet-getter-literal";
                    [Display(Name = "shown")] public string DisplayedOnlyProperty => "display-getter-literal";
                    [Max(5)] public int LoudListedProperty { get; set; } = 3;
                }

                public static class EntryPoint
                {
                    public static int Run(int input)
                    {
                        var holder = new Holder();
                        var table = ValidatedPropertyTable.Of(typeof(Holder))!;
                        // Names are checked by length, so only the table puts them in the module.
                        var listed = table.Properties.Length == 2 && table.Properties[0].Name.Length == 21 &&
                            table.Properties[1].Name.Length == 18;
                        var values = ValidatedPropertyTable.GetValue(typeof(Holder), holder, 1) is 3 &&
                            ValidatedPropertyTable.GetValue(typeof(Holder), holder, 0) is null;
                        return listed && values && OTHERS ? 0 : 1;
                    }
                }
            }
            """;
        var others = reachesUnattributed
            ? "ValidatedPropertyTable.UnattributedOf(typeof(Holder)) is [var other] && other.Name.Length == 21 && " +
                "other.PropertyType == typeof(string) && other.Attributes.Length == 0"
            : "true";
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource($"ValidatedPropertyTablePays{reachesUnattributed}{optimization}",
            Source[..Source.IndexOf("namespace Validated", StringComparison.Ordinal)] + Program.Replace("OTHERS", others));
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "Quiet.EntryPoint", "Run", [], Optimization: optimization));

        Assert.Equal(0, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32,
            result.StaticDataEnd));
        Assert.True(Holds(result.ApplicationModule, "LoudListedProperty"));
        Assert.True(Holds(result.ApplicationModule, "DisplayedOnlyProperty"));
        Assert.Equal(reachesUnattributed, Holds(result.ApplicationModule, "QuietUnlistedProperty"));
        Assert.False(Holds(result.ApplicationModule, "quiet-getter-literal"));
        Assert.False(Holds(result.ApplicationModule, "display-getter-literal"));
    }

    private static bool Holds(byte[] module, string text) =>
        module.AsSpan().IndexOf(System.Text.Encoding.Unicode.GetBytes(text)) >= 0 ||
        module.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(text)) >= 0;

    private static readonly Dictionary<(WasmTarget, FinalWasmOptimization), (byte[], int, string)> s_compiled = [];
    private static readonly List<TestAssets> s_assets = [];
    private static readonly object Gate = new();

    // One compile per target and level serves its cases.
    private static (byte[] Module, int StaticDataEnd, string Directory) Compiled(WasmTarget target,
        FinalWasmOptimization optimization)
    {
        lock (Gate)
        {
            if (s_compiled.TryGetValue((target, optimization), out var cached)) return cached;
            var assets = TestAssets.Create();
            s_assets.Add(assets);
            var assembly = assets.CompileSource($"ValidatedPropertyTable{target}{optimization}", Source);
            var result = NetWasmCompiler.Compile(new CompilerOptions(
                assembly, [assets.CoreLib], "Validated.EntryPoint", "Run", [], Target: target, Optimization: optimization));
            cached = (result.ApplicationModule, result.StaticDataEnd, assets.Directory);
            s_compiled.Add((target, optimization), cached);
            return cached;
        }
    }
}
