// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// The compiler answers a lookup of a member by its name, and an edit may change the answer: the program after it gives the one that a
// fresh start gives. The name is often in another method than the lookup.
public sealed class HotReloadLookedUpMemberTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadLookedUpMemberProgram", All = "(System.Reflection.BindingFlags)28";
    private const string Library = """
        public static class Library
        {
            public static string Name() => "Old";
            public static string Got => "Old";
            public static readonly string Kept = "Old";
        }
        """;

    private const string Table = """
        namespace System.ComponentModel.DataAnnotations
        {
            public abstract class ValidationAttribute : System.Attribute;
            public sealed class RequiredAttribute : ValidationAttribute;
            public sealed class DisplayAttribute : System.Attribute;
            internal static class ValidatedPropertyTable
            {
                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                internal static ValidatedType Of(System.Type type) => type is null ? null : throw new System.PlatformNotSupportedException("table");
                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                internal static object GetValue(System.Type type, object instance, int index) => type is null ? null : throw new System.PlatformNotSupportedException("value");
                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                internal static ValidatedProperty[] UnattributedOf(System.Type type) => type is null ? null : throw new System.PlatformNotSupportedException("unattributed");
            }
            internal sealed class ValidatedType(System.Attribute[] attributes, ValidatedProperty[] properties)
            {
                public System.Attribute[] Attributes => attributes;
                public ValidatedProperty[] Properties => properties;
            }
            internal sealed class ValidatedProperty(string name, System.Type propertyType, System.Attribute[] attributes)
            {
                public string Name => name;
                public System.Type PropertyType => propertyType;
                public System.Attribute[] Attributes => attributes;
            }
        }
        """;

    // F: the edit is served from the last compile, W: by a whole one. Then what each version answers.
    public static TheoryData<string, string[], string, string> Edits { get; } = new()
    {
        { "a name from a method", Comes("GetField(Library.Name())", "public static int Old;"), "WWW", "1 2 1 2" },
        { "a name from a property", Comes("GetField(Library.Got)", "public static int Old;"), "WWW", "1 2 1 2" },
        { "a name from a field", Comes("GetField(Library.Kept)", "public static int Old;"), "WWW", "1 2 1 2" },
        { "a property", Comes("GetProperty(Library.Name())", "public static int Old => 4;"), "WWW", "1 2 1 2" },
        { "a method", Comes($"GetMethod(Library.Name(), {All}, null, new[] {{ typeof(int) }}, null)", "public static int Old(int value) => 4;"), "WWW", "1 2 1 2" },
        // The app has no object that describes the field before the edit that finds it, so a whole compile makes one.
        { "a lookup that an edit brings", [Source(Asks("GetField(\"Number\")"), "public static int Old;"), Source(Asks("GetField(Library.Name())"), "public static int Old;"),
            Source(Asks("GetField(Library.Name())"))], "WW", "2 2 1" },
        { "a lookup that an edit brings and that finds nothing", [Source(Asks("GetField(\"Number\")")), Source(Asks("GetField(Library.Name())")),
            Source(Asks("GetField(Library.Name())"), "public static int Old;")], "FW", "2 1 2" },
        { "a property that hides the one that was found", [Source(Hidden, "public int Old => 4;"), Source(Hidden, "public int Old => 4;", "public new int Old => 5;"),
            Source(Hidden, "public int Old => 4;")], "WW", "1 2 1" },
        { "a property of a derived type", [Source(OfDerived), Source(OfDerived, derived: "public int Old => 4;"), Source(OfDerived)], "WW", "1 2 1" },
        { "a property of a base type", [Source(OfDerived), Source(OfDerived, "public int Old => 4;"), Source(OfDerived)], "WW", "1 2 1" },
        { "an overload that fits better", [Source(Overload, "public static int Old(object value) => 1;"),
            Source(Overload, "public static int Old(object value) => 1; public static int Old(string value) => 2;"), Source(Overload, "public static int Old(object value) => 1;")], "WW", "3 2 3" },
        { "a second indexer", [Source(Indexer, "public int this[int at] => at;"), Source(Indexer, "public int this[int at] => at; public int this[string at] => 1;"),
            Source(Indexer, "public int this[int at] => at;")], "WW", "2 3 2" },
        { "a validated property", [Source(Validated, Required) + Table, Source(Validated, Required + Another) + Table, Source(Validated, Required) + Table,
            Source(Validated, Required + Another) + Table], "WWW", "1 2 1 2" },
        { "a property without validation", [Source(Unvalidated, Required) + Table, Source(Unvalidated, Required + "public int More => 5;") + Table, Source(Unvalidated, Required) + Table,
            Source(Unvalidated, Required + "public int More => 5;") + Table], "WWW", "9 1 9 1" },
        { "an accessor's method", [Source(Accessor, "private static int Old() => 4;", entry: Accessing), Source(Accessor, entry: Accessing),
            Source(Accessor, "private static int Old() => 4;", entry: Accessing)], "WW", "4 9 4" },
        { "an accessor's field", [Source(Accessor, "private static int Old;", entry: AccessingField), Source(Accessor, entry: AccessingField),
            Source(Accessor, "private static int Old;", entry: AccessingField)], "WW", "0 9 0" },
        { "an accessor that an edit brings", [Source("return Plain.Old();", "public static int Old() => 4;"), Source(Accessor, "public static int Old() => 4;", entry: Accessing),
            Source(Accessor, entry: Accessing)], "WW", "4 4 9" },
        { "an accessor that an edit is the first to call", [Source("return Plain.Old();", "public static int Old() => 4;", entry: Accessing), Source(Accessor, "public static int Old() => 4;", entry: Accessing),
            Source(Accessor, entry: Accessing)], "WW", "4 4 9" },
        // A method's signature says whether it is static, so this one went and another came.
        { "a method that is static no more", [Source(Asks(OfStatic), "public static int Old() => 4;"), Source(Asks(OfStatic), "public int Old() => 4;"),
            Source(Asks(OfStatic), "public static int Old() => 4;")], "WW", "2 1 2" },
        { "a type that an accessor names", [Source(Accessor, entry: AccessingType), Source(Accessor, entry: AccessingType) + "public class Later { private static int Old() => 4; }",
            Source(Accessor, entry: AccessingType)], "WW", "9 4 9" },
        // What a named argument of an attribute sets, the compiler finds by the name. (The app starts again where such a property goes: a delegate calls its setter.)
        { "a property that hides the one an attribute's argument sets", [Marked(Levels), Marked(Levels, Hiding)], "W", "3 0" },
        { "the same, asked of an object's type", [Marked(OfObject), Marked(OfObject, Hiding)], "W", "3 0" },
        { "a field that hides the one an attribute's argument sets", [Marked(Levels, level: ";"), Marked(Levels, "public new int Level;", ";")], "W", "3 0" },
        { "a hiding property of an attribute on a validated property", [Validating(), Validating(Hiding)], "W", "3 0" },
        // As System.Text.Json's generated code asks.
        { "a property with its type and flags", Comes("GetProperty(\"Old\", (System.Reflection.BindingFlags)52, null, typeof(int), Type.EmptyTypes, null)", "public int Old => 4;"), "WWW", "1 2 1 2" },
        // As a binding by a path asks, whose name only the running program knows. It throws, in a fresh start too.
        { "a name that nobody knows before it runs", [Source(ByPath), Source(ByPath, "public int Old => 4;"), Source(ByPath)], "FF", "3 3 3" },
        { "every property", [Source(Every), Source(Every, "public int Old => 4;"), Source(Every)], "FF", "3 3 3" },
        { "an event", [Source(OfEvent), Source(OfEvent, "public event Action Old { add { } remove { } }"), Source(OfEvent)], "FF", "3 3 3" },
        { "a property that an expression tree names", [Source("return 1;"), Source(Tree, "public int Old => 4;"), Source(Tree, "public int Old => 5;"), Source("return 1;")], "WFF", "1 3 3 1" },
        { "a property and an event nothing asks for", [Source("return 1;"), Source("var plain = new Plain(); plain.Old = 4; plain.Came += null; return plain.Old;",
            "private static int s_old; public int Old { get => s_old; set => s_old = value; } public event Action Came { add { } remove { } }"), Source("return 1;")], "FF", "1 4 1" },
        { "nullability annotations of a type whose attributes are listed", [Annotated(), Annotated(Nullables), Annotated(), Annotated(Nullables)], "WWW", "1 3 1 3" },
        { "nullability annotations of another type", [Annotated(), Annotated(other: Nullables), Annotated(), Annotated(other: Nullables)], "FFF", "1 1 1 1" },
        { "a name nothing asks for", [Source(Asks("GetField(\"Number\")")), Source(Asks("GetField(\"Number\")"), "public static int Old;"), Source(Asks("GetField(\"Number\")"))], "FF", "2 2 2" },
    };

    private const string Levels = "return ((BaseMark)typeof(Marked).GetCustomAttributes(typeof(Mark), false)[0]).Level;", OfObject = "return ((BaseMark)new Marked().GetType().GetCustomAttributes(typeof(Mark), false)[0]).Level;",
        Hiding = "public new int Level { get => 1; set { } }", ByPath = "try { return new Plain().GetType().GetProperty(Plain.Number > 5 ? \"Old\" : \"Other\") is null ? 1 : 2; } catch (Exception) { return 3; }",
        Every = "try { return new Plain().GetType().GetProperties().Length; } catch (Exception) { return 3; }", OfEvent = "try { return typeof(Plain).GetEvent(\"Old\") is null ? 1 : 2; } catch (Exception) { return 3; }",
        Tree = "System.Linq.Expressions.Expression<Func<Plain, int>> read = plain => plain.Old; return ((System.Linq.Expressions.MemberExpression)read.Body).Member.Name.Length;",
        Nullables = "public string? Old { get => null; set { } } public string? Other { get => null; set { } }";

    private const string OfStatic = "GetMethod(Library.Name(), (System.Reflection.BindingFlags)24, null, Type.EmptyTypes, null)";
    private const string Required = "[System.ComponentModel.DataAnnotations.Required] public string Old => \"text\"; ",
        Another = "[System.ComponentModel.DataAnnotations.Required] public string Other => \"text\";";

    private const string Hidden = "try { return typeof(Derived).GetProperty(Library.Name())!.DeclaringType == typeof(Derived) ? 2 : 1; } catch (Exception) { return 3; }",
        OfDerived = "return typeof(Derived).GetProperty(Library.Name()) is null ? 1 : 2;",
        Overload = $"try {{ return typeof(Plain).GetMethod(Library.Name(), {All}, null, new[] {{ typeof(string) }}, null) is null ? 1 : 2; }} catch (NotSupportedException) {{ return 3; }}",
        Indexer = "try { return typeof(Plain).GetProperty(\"Item\") is null ? 1 : 2; } catch (Exception) { return 3; }",
        Validated = "return System.ComponentModel.DataAnnotations.ValidatedPropertyTable.Of(new Plain().GetType()) is { } table ? table.Properties.Length : 9;",
        Unvalidated = "return System.ComponentModel.DataAnnotations.ValidatedPropertyTable.UnattributedOf(new Plain().GetType()) is { } others ? others.Length : 9;",
        Accessor = "try { return Get(null); } catch (Exception) { return 9; }",
        Accessing = "[System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.StaticMethod, Name = \"Old\")] private static extern int Get(Plain plain);",
        AccessingType = "[System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.StaticMethod, Name = \"Old\")] private static extern int Get([System.Runtime.CompilerServices.UnsafeAccessorType(\"Later\")] object plain);",
        AccessingField = "[System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.StaticField, Name = \"Old\")] private static extern ref int Get(Plain plain);";

    public static TheoryData<WasmTarget, string, string[], string, string> Programs()
    {
        var programs = new TheoryData<WasmTarget, string, string[], string, string>();
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            foreach (var row in Edits) programs.Add(target, row.Data.Item1, row.Data.Item2, row.Data.Item3, row.Data.Item4);
        return programs;
    }

    [Theory]
    [MemberData(nameof(Programs))]
    public void ALookupHasTheAnswerOfAFreshStart(WasmTarget target, string name, string[] versions, string served, string answers)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileUnsafeSource("Library", Library);
        var memory = new UnitStoreMemory();
        var running = Compile(assets, library, memory, target, versions[0], 0);
        List<byte[]> patches = [];
        List<int> fresh = [programs.Run(assets.Directory, target, running, [], 3)[0]];
        var how = "";
        for (var edit = 1; edit < versions.Length; edit++)
        {
            var compile = Compile(assets, library, memory, target, versions[edit], edit);
            Assert.True(compile.RestartReason is null, $"{name}, edit {edit}: {compile.RestartReason}");
            how += compile.PatchedLastCompile ? "F" : "W";
            patches.Add(compile.Patch!);
            fresh.Add(programs.Run(assets.Directory, target, Compile(assets, library, new(), target, versions[edit], edit), [], 3)[0]);
        }

        Assert.Equal((name, served, answers, answers), (name, how, Shown(fresh), Shown(programs.Run(assets.Directory, target, running, patches, 3))));
    }

    // The member keeps its name and kind, and the lookup finds it no more or finds it now. The app starts again.
    [Theory]
    [InlineData("GetField(Library.Name())", "public static int Old;", "private static int Old;")]
    [InlineData("GetField(Library.Name())", "private static int Old;", "public static int Old;")]
    [InlineData("GetField(Library.Name(), (System.Reflection.BindingFlags)24)", "public static int Old;", "public int Old;")]
    [InlineData("GetProperty(Library.Name())", "public static int Old => 4;", "private static int Old => 4;")]
    [InlineData("GetProperty(Library.Name())!.SetMethod", "public static int Old { get; set; }", "public static int Old { get; private set; }")]
    [InlineData("GetProperty(Library.Name())!.SetMethod", "public static int Old { get; set; }", "public static int Old { get; }")]
    [InlineData(OfStatic, "public static int Old() => 4;", "private static int Old() => 4;")]
    public void AMemberThatIsFoundByOtherFlagsStartsTheAppAgain(string lookup, string before, string after)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileUnsafeSource("Library", Library);
        var memory = new UnitStoreMemory();
        Compile(assets, library, memory, WasmTarget.Wasm32, Source(Asks(lookup), before), 0);

        var edit = Compile(assets, library, memory, WasmTarget.Wasm32, Source(Asks(lookup), after), 1);

        Assert.Equal((false, null), (edit.PatchedLastCompile, edit.Patch));
        Assert.StartsWith(Program + " changed a type or member it had", edit.RestartReason, StringComparison.Ordinal);
    }

    private static string Shown(IReadOnlyList<int> results) => string.Join(' ', results.Select(static result => result / 1000));

    private static string Asks(string lookup) => $"return typeof(Plain).{lookup} is null ? 1 : 2;";

    // It is added, removed and brought back.
    private static string[] Comes(string lookup, string member) => [Source(Asks(lookup)), Source(Asks(lookup), member), Source(Asks(lookup)), Source(Asks(lookup), member)];

    private static string Source(string ask, string members = "", string derived = "", string entry = "") => $$"""
        using System;
        public class Plain { public static int Number; {{members}} }
        public class Derived : Plain { {{derived}} }
        public static class EntryPoint
        {
            public static int Run(int value) => Edit(value) + Ask() * 1000;
            {{entry}}
            private static int Ask() { {{ask}} }
            private static int Edit(int value) { return value; }
        }

        """;

    private static string Marked(string ask, string member = "", string level = " { get; set; }") => Source(ask) + $$"""
        public class BaseMark : Attribute { public int Level{{level}} }
        public class Mark : BaseMark { {{member}} }
        [Mark(Level = 3)] public class Marked { }
        """;

    // The C# compiler annotates the members, and the type instead where most are alike.
    private static string Annotated(string members = "", string other = "") => "#nullable enable\n" + Source("return typeof(Noted).GetCustomAttributes(false).Length;", other) + $$"""
        [Obsolete] public class Noted { {{members}} }
        """;

    // The table's own note is of every property.
    private static string Validating(string member = "") => Marked("return System.ComponentModel.DataAnnotations.ValidatedPropertyTable.Of(new Validated().GetType()) is { } table ? ((BaseMark)table.Properties[0].Attributes[0]).Level : 9;", member)
        .Replace("class BaseMark : Attribute", "class BaseMark : System.ComponentModel.DataAnnotations.ValidationAttribute", StringComparison.Ordinal)
        + "public class Validated { [Mark(Level = 3)] public string Text => \"\"; }" + Table;

    // The edit's number is in what the program returns.
    private ModuleCompilationResult Compile(TestAssets assets, string library, UnitStoreMemory memory, WasmTarget target, string source, int edit)
    {
        var options = new CompilerOptions(assets.CompileUnsafeSource(Program, source.Replace("return value;", $"return value + {edit};", StringComparison.Ordinal), library),
            [assets.CoreLib, library], "EntryPoint", "Run", [], Target: target, Optimization: FinalWasmOptimization.O0)
        {
            HotReloadAssemblies = [Program],
            Collector = programs.Collector,
            IntermediateOutputPath = Program,
            CompiledUnits = true,
        };
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
    }
}
