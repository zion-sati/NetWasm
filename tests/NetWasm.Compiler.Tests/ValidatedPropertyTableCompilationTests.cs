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

                public static int Run(int input)
                {
                    var derived = new Derived { Level = 4, Extra = "e", Shown = "s" };
                    var point = new Point { X = 6 };
                    var generic = new Generic<string> { Value = "g" };
                    var (actual, expected) = input switch
                    {
                        1 => (Describe(typeof(Plain)), "-"),
                        2 => (Describe(typeof(Base)), "T[]|Level:i:[Max10,Tag5]|Shown:s:[Displayshown,Local]|Unchecked:i:[]"),
                        3 => (Describe(typeof(Derived)), "T[]|Level:i:[Max20,Tag5,Tag1,Local]|Extra:s:[Tag2]|Shown:s:[Displayshown,Local]|Unchecked:i:[]"),
                        4 => (Describe(typeof(Typed)), "T[Max4]|A:n:[]"),
                        5 => (Describe(generic.GetType()), "T[]|Value:s:[Max3]"),
                        6 => (Describe(typeof(Point)), "T[]|X:i:[Max9]"),
                        7 => (Describe(typeof(Shape)), "-"),
                        8 => (Value(typeof(Derived), derived, 0) + Value(typeof(Derived), derived, 1) + Value(typeof(Derived), derived, 2), "4es"),
                        9 => (Value(typeof(Point), point, 0) + Value(typeof(Generic<string>), generic, 0), "6g"),
                        10 => (Value(typeof(Plain), new Plain(), 0) + Value(typeof(Derived), derived, 9), "nullnull"),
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
            for (var input = 1; input <= 10; input++) data.Add(target, optimization, input);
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

    // An attribute the compiler can't build (its named property is gone from the library the program runs with) makes
    // its type's entry throw PlatformNotSupportedException with the reason when it is asked for; the build succeeds.
    [Fact]
    public void ATypeWhoseAttributesCannotBeBuiltThrowsWhenItsEntryIsAskedFor()
    {
        using var assets = TestAssets.Create();
        const string Table = """

            public abstract class ValidationAttribute : Attribute { }
            public sealed class DisplayAttribute : Attribute { }

            public static class ValidatedPropertyTable
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static ValidatedType? Of(Type type) => type is null ? null : throw new PlatformNotSupportedException("table");

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static object? GetValue(Type type, object instance, int index) =>
                    type is null ? null : throw new PlatformNotSupportedException("value");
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
        const string Usings = """
            using System;
            using System.Runtime.CompilerServices;
            namespace System.ComponentModel.DataAnnotations;
            """;
        var library = assets.CompileSource("ValidatedPropertyTableAnnotations", Usings + Table + """

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class WeightedAttribute : ValidationAttribute { public int Weight { get; set; } }
            """);
        var application = assets.CompileSource("ValidatedPropertyTableUnbuilt", """
            using System;
            using System.ComponentModel.DataAnnotations;
            namespace Validated;

            public class Heavy { [Weighted(Weight = 3)] public int A { get; set; } }

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    try { return ValidatedPropertyTable.Of(typeof(Heavy)) is null ? 1 : 2; }
                    catch (PlatformNotSupportedException error)
                    {
                        return error.Message.StartsWith(
                            "Validating 'Validated.Heavy' needs attributes the compiler could not build: ",
                            StringComparison.Ordinal) ? 0 : 3;
                    }
                }
            }
            """, library);
        // The library the program runs with: the attribute has no Weight to set.
        _ = assets.CompileSource("ValidatedPropertyTableAnnotations", Usings + Table + """

            [AttributeUsage(AttributeTargets.Property)]
            public sealed class WeightedAttribute : ValidationAttribute { }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            application, [assets.CoreLib, library], "Validated.EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0));

        Assert.Equal(0, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }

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
