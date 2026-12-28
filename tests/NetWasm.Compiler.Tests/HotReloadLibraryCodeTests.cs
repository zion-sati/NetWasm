// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A library's code meets a type or a method that an edit of the program adds: wherever the compiler writes what the library's
// code does by the types and methods the program has, the patch has that code too.
public sealed class HotReloadLibraryCodeTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadLibraryCode";

    private const string Library = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        public interface IMaker { T Make<T>(T value); }

        public static class Library
        {
            public static Action Stops(IDisposable it) => it.Dispose;
            public static Func<string> Names(object it) => it.ToString;
            public static unsafe int Calls(delegate*<int, int> it, int value) => it(value);
            public static void Stop(IDisposable it) => it.Dispose();
            public static int Makes(IMaker it) => it.Make(3);
            public static object Copies(ICloneable it) => it.Clone();
            public static int Adds(IEnumerable<int> items) { int sum = 0; foreach (var item in items) sum += item; return sum; }
            public static int Counts(ICollection<int> items) => items.Count;
            public static bool Same(IEquatable<string> it, string text) => it.Equals(text);
            public static bool IsStopped(object it) => it is IDisposable;
            public static bool IsText(object it) => it.GetType() == typeof(string);
            public static int Caught(Func<int> it) { try { return it(); } catch (InvalidOperationException) { return 5; } }
            public static object Puts(object[] to, object it) { to[0] = it; return to[0]; }
            public static T New<T>() where T : new() => new T();
            public static int Opens(object it) => (int)it;
            public static int Refers(object it) => Unsafe.Unbox<int>(it);
            public static bool IsObsolete(Type type) => type.IsDefined(typeof(ObsoleteAttribute), false);
            public static int Kept(Type type) { int sum = 0; foreach (KeptAttribute kept in type.GetCustomAttributes(typeof(KeptAttribute), true)) sum += kept.Worth; return sum; }
            public static bool Takes(Type type, object it) => type.IsInstanceOfType(it);
            public static bool Fits(Type to, Type from) => to.IsAssignableFrom(from);
            public static int Interfaces(Type type) => type.GetInterfaces().Length;
            public static Array Made(Type type, int count) => Array.CreateInstance(type, count);
            public static object Blank(Type type) => RuntimeHelpers.GetUninitializedObject(type);
            public static bool Alike(object one, object other) => Equals(one, other) && one.GetHashCode() == other.GetHashCode();
            public static string Home(Type type) => type.Assembly.GetName().Name;
        }

        public class KeptAttribute : Attribute { public virtual int Worth => 3; }
        public sealed class KeptLongerAttribute : KeptAttribute { public override int Worth => 5; }
        [KeptLonger] public class KeptBase;
        """;

    private const string Stopped = "public sealed class Two : System.IDisposable { public void Dispose() => EntryPoint.Seen += 2; }";

    // What the program does before the edit is worth 3, and what the edit adds 5.
    public static TheoryData<string, string, string, string> Edits { get; } = new()
    {
        { "a delegate of an interface method", "{ Library.Stops(new One())(); return Seen; }", Stopped, "{ Library.Stops(new Two())(); return Seen; }" },
        { "a delegate of a virtual method", "=> Library.Names(new One())().Length;", "public sealed class Two { public override string ToString() => \"three\"; }", "=> Library.Names(new Two())().Length;" },
        { "a call through a pointer", "{ unsafe { return Library.Calls(&Same, value); } }", "public static class Two { public static int More(int value) => value + 2; }", "{ unsafe { return Library.Calls(&Two.More, value); } }" },
        { "a call through a pointer to an added method", "{ unsafe { return Library.Calls(&Same, value); } }", "", "{ unsafe { return Library.Calls(&Added, value); } } private static int Added(int value) => value + 2;" },
        { "an unboxed number", "=> Library.Opens(value);", "public enum Two { Five = 5 }", "=> Library.Opens(Two.Five);" },
        { "a reference to a boxed number", "=> Library.Refers(value);", "public enum Two { Five = 5 }", "=> Library.Refers(Two.Five);" },
        { "a call with one implementation", "{ Library.Stop(new One()); return Seen; }", Stopped, "{ Library.Stop(new Two()); return Seen; }" },
        { "a call of a generic method", "=> Library.Makes(new One());", "public sealed class Two : IMaker { public T Make<T>(T value) { EntryPoint.Seen += 2; return value; } }", "=> Library.Makes(new Two()) + Seen;" },
        { "a copy", "=> ((int[])Library.Copies(new int[value])).Length;", "public sealed class Two : System.ICloneable { public object Clone() => \"three\"; }", "=> ((string)Library.Copies(new Two())).Length;" },
        { "a sequence", "=> Library.Adds(new int[] { value });", "public sealed class Two : System.Collections.Generic.IEnumerable<int> { public System.Collections.Generic.IEnumerator<int> GetEnumerator() { yield return 5; } System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator(); }", "=> Library.Adds(new Two());" },
        { "a collection", "=> Library.Counts(new int[value]);", "", "=> Library.Counts(new System.Collections.Generic.HashSet<int> { 1, 2, 3, 4, 5 });" },
        { "a comparison of texts", "=> Library.Same(\"one\", \"one\") ? 3 : 0;", "public sealed class Two : System.IEquatable<string> { public bool Equals(string text) => true; }", "=> Library.Same(new Two(), \"one\") ? 5 : 0;" },
        { "a type test", "=> Library.IsStopped(\"one\") ? 0 : 3;", Stopped, "=> Library.IsStopped(new Two()) ? 5 : 0;" },
        { "a comparison of types", "=> Library.IsText(\"one\") ? 3 : 0;", "public sealed class Two;", "=> Library.IsText(new Two()) ? 0 : 5;" },
        { "a catch", "=> Library.Caught(() => value);", "public sealed class Two : System.InvalidOperationException;", "=> Library.Caught(() => throw new Two());" },
        { "an array's element", "=> Library.Puts(new object[1], \"one\") is string ? 3 : 0;", "public sealed class Two;", "=> Library.Puts(new Two[1], new Two()) is Two ? 5 : 0;" },
        { "an object of a type argument", "=> Library.New<One>().Value;", "public sealed class Two { public int Value = 5; }", "=> Library.New<Two>().Value;" },
        // Only the library's code makes the object, in the instantiation that the edit brings.
        { "an object of a type argument that answers a call", "{ Library.Stop(Library.New<One>()); return Seen; }", Stopped, "{ Library.Stop(Library.New<Two>()); return Seen; }" },
        { "an attribute", "=> Library.IsObsolete(typeof(One)) ? 0 : 3;", "[System.Obsolete] public sealed class Two;", "=> Library.IsObsolete(typeof(Two)) ? 5 : 0;" },
        { "an attribute's value", "=> Library.Kept(typeof(One));", "[Kept] public sealed class Two;", "=> Library.Kept(typeof(Two)) + 2;" },
        { "an attribute that derives from the one asked for", "=> Library.Kept(typeof(One));", "[KeptLonger] public sealed class Two;", "=> Library.Kept(typeof(Two));" },
        { "an attribute of a base type", "=> Library.Kept(typeof(One));", "public sealed class Two : KeptBase;", "=> Library.Kept(typeof(Two));" },
        { "an instance of a type", "=> Library.Takes(typeof(One), new One()) ? 3 : 0;", "public sealed class Two;", "=> Library.Takes(typeof(Two), new Two()) && !Library.Takes(typeof(One), new Two()) ? 5 : 0;" },
        { "a type that takes another", "=> Library.Fits(typeof(IMaker), typeof(One)) ? 3 : 0;", "public class Two; public sealed class Three : Two;", "=> Library.Fits(typeof(Two), typeof(Three)) && !Library.Fits(typeof(Three), typeof(Two)) ? 5 : 0;" },
        { "a type's interfaces", "=> Library.Interfaces(typeof(One)) + 1;", "public sealed class Two : IMaker { public T Make<T>(T value) => value; }", "=> Library.Interfaces(typeof(Two)) + 4;" },
        { "an array of a type", "=> Library.Made(typeof(One), value).Length;", "public sealed class Two;", "{ var made = Library.Made(typeof(Two), 5); made.SetValue(new Two(), 4); return made.GetValue(4) is Two ? made.Length : 0; }" },
        { "an object without a constructor's run", "=> ((One)Library.Blank(typeof(One))).Value + 3;", "public sealed class Two { public int Value = 9; }", "=> ((Two)Library.Blank(typeof(Two))).Value + 5;" },
        { "a comparison of objects", "=> Library.Alike(\"one\", \"one\") ? 3 : 0;", "public sealed class Two { public override bool Equals(object other) => other is Two; public override int GetHashCode() => 2; }", "=> Library.Alike(new Two(), new Two()) && !Library.Alike(new Two(), \"one\") ? 5 : 0;" },
        { "a type's assembly", "=> Library.Home(typeof(One)).Length - 17;", "public sealed class Two;", "=> Library.Home(typeof(Two)).Length - 15;" },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void ALibraryMeetsWhatAnEditAdds(string name, string used, string added, string more)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var library = assets.CompileUnsafeSource("Library", Library);
            var memory = new UnitStoreMemory();
            var before = Source($"private static int Use(int value) {used}", "", "Use(value)");
            var after = Source($"private static int Use(int value) {used} private static int More(int value) {more}", added, "Use(value) * 1000 + More(value)");

            var running = Compile(assets, library, memory, target, before);
            var edit = Compile(assets, library, memory, target, after);

            Assert.True(edit.Patch is not null, $"{name}: {edit.RestartReason}");
            Assert.Equal((name, 3005), (name, programs.Run(assets.Directory, target, Compile(assets, library, new(), target, after), [], 3)[0]));
            Assert.Equal([3, 3005], programs.Run(assets.Directory, target, running, [edit.Patch], 3));
        }
    }

    // Where a build that takes edits copies a library's method into its callers, the copy asks for the attribute, and the method
    // itself is no longer in the program.
    [Theory]
    [InlineData(ManagedMethodInlining.Auto)]
    [InlineData(ManagedMethodInlining.Enabled)]
    public void AQueryThatIsCopiedIntoItsCallerIsKnown(ManagedMethodInlining inlining)
    {
        const string Use = "private static int Use(object item) => Library.IsObsolete(item.GetType()) ? 5 : 3;";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var library = assets.CompileUnsafeSource("Library", Library);
            var memory = new UnitStoreMemory();
            var before = Source(Use, "", "Use(new One())");
            var after = Source(Use, "[System.Obsolete] public sealed class Two;", "Use(new One()) * 1000 + Use(new Two())");

            var running = Compile(assets, library, memory, target, before, inlining);
            var edit = Compile(assets, library, memory, target, after, inlining);

            Assert.True(edit.Patch is not null, edit.RestartReason);
            Assert.False(edit.PatchedLastCompile);
            Assert.Equal([3, 3005], programs.Run(assets.Directory, target, running, [edit.Patch], 3));
            var program = NetWasmCompiler.Compile(Options(assets, library, target, after, inlining)).Program;
            Assert.Equal(inlining == ManagedMethodInlining.Auto, program.Methods.Values.Any(static method => method.Method.Definition.Name == "IsObsolete"));
        }
    }

    // DataAnnotations' own library: its table is found by its name, and gets an entry for each type with such a property.
    private const string Validation = """
        using System;
        using System.Runtime.CompilerServices;

        namespace System.ComponentModel.DataAnnotations
        {
            public abstract class ValidationAttribute : Attribute;
            public sealed class MaxAttribute(int max) : ValidationAttribute { public int Max => max; }
            public sealed class DisplayAttribute : Attribute { public string Name { get; set; } }
            public class Shown { [Display(Name = "nine")] public int Number => 1; }

            public static class Validates
            {
                public static int Properties(object item) => ValidatedPropertyTable.Of(item.GetType()) is { } type ? type.Properties.Length : 0;
            }

            internal static class ValidatedPropertyTable
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                internal static ValidatedType Of(Type type) => type is null ? null : throw new PlatformNotSupportedException("table");

                [MethodImpl(MethodImplOptions.NoInlining)]
                internal static object GetValue(Type type, object instance, int index) => type is null ? null : throw new PlatformNotSupportedException("value");

                [MethodImpl(MethodImplOptions.NoInlining)]
                internal static ValidatedProperty[] UnattributedOf(Type type) => type is null ? null : throw new PlatformNotSupportedException("unattributed");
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
        """;

    [Theory]
    [InlineData("public sealed class Two { [System.ComponentModel.DataAnnotations.Max(9)] public int Number => 1; }", 1)]
    [InlineData("public sealed class Two : System.ComponentModel.DataAnnotations.Shown;", 1)]
    [InlineData("public sealed class Two { public int Number => 1; }", 0)]
    public void AnAddedTypesValidatedPropertiesAreFound(string added, int found)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var library = assets.CompileSource("Library", Validation);
            var memory = new UnitStoreMemory();
            var before = Validated("", "Use(new Checked()) + 2");
            var after = Validated(added, "(Use(new Checked()) + 2) * 1000 + Use(new Two())");

            var running = Compile(assets, library, memory, target, before);
            var edit = Compile(assets, library, memory, target, after);

            Assert.True(edit.Patch is not null, edit.RestartReason);
            Assert.Equal(found == 0, edit.PatchedLastCompile);
            Assert.Equal([3, 3000 + found], programs.Run(assets.Directory, target, running, [edit.Patch], 3));
        }
    }

    private static string Validated(string added, string edit) => $$"""
        public sealed class Checked { [System.ComponentModel.DataAnnotations.Max(3)] public int Number => 1; }
        {{added}}
        public static class EntryPoint
        {
            private static int Use(object item) => System.ComponentModel.DataAnnotations.Validates.Properties(item);
            private static int Edit(int value) => {{edit}};
            public static int Run(int value) => Edit(value);
        }
        """;

    // A build may bring another library, with the same members. Its texts are in the code of those who ask for them, so an edit
    // that changes one is never taken for the edit of a method that nothing calls. One that a delegate calls has a function too,
    // which the library calls directly: then the app starts again, and nothing in it holds the old text.
    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm64, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void ALibrarysTextThatChangesIsSeen(WasmTarget target, bool hasFunction)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var source = Source("", "", hasFunction ? "((System.Func<string>)Named.Text)().Length * 10 + Named.Text().Length" : "Named.Text().Length");

        var running = Build("one", memory);
        var edit = Build("three", memory);

        Assert.False(edit.PatchedLastCompile);
        if (hasFunction)
        {
            Assert.Contains("functions of its libraries", edit.RestartReason, StringComparison.Ordinal);
            Assert.Equal([33, 55], [programs.Run(assets.Directory, target, running, [], 3)[0], programs.Run(assets.Directory, target, edit, [], 3)[0]]);
            return;
        }

        Assert.True(edit.Patch is not null, edit.RestartReason);
        Assert.Equal([3, 5], programs.Run(assets.Directory, target, running, [edit.Patch], 3));

        ModuleCompilationResult Build(string text, UnitStoreMemory kept) => Compile(assets, assets.CompileUnsafeSource("Library",
            $$"""{{Library}} public static class Named { public static string Text() => "{{text}}"; }"""), kept, target, source);
    }

    private static string Source(string members, string added, string edit) => $$"""
        [Kept] public sealed class One : System.IDisposable, IMaker
        {
            public int Value = 3;
            public void Dispose() => EntryPoint.Seen = 3;
            public T Make<T>(T value) => value;
            public override string ToString() => "one";
        }
        {{added}}
        public static class EntryPoint
        {
            public static int Seen;
            private static int Same(int value) => value;
            {{members}}
            private static int Edit(int value) => {{edit}};
            public static int Run(int value) => Edit(value);
        }
        """;

    private ModuleCompilationResult Compile(TestAssets assets, string library, UnitStoreMemory memory, WasmTarget target, string source,
        ManagedMethodInlining inlining = ManagedMethodInlining.Auto)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(Options(assets, library, target, source, inlining));
    }

    private CompilerOptions Options(TestAssets assets, string library, WasmTarget target, string source, ManagedMethodInlining inlining) =>
        new(assets.CompileUnsafeSource(Program, source, library), [assets.CoreLib, library], "EntryPoint", "Run", [], Target: target,
            Optimization: FinalWasmOptimization.O0, OptimizationOverrides: new(ManagedMethodInlining: inlining))
        { HotReloadAssemblies = [Program], Collector = programs.Collector, IntermediateOutputPath = Program, CompiledUnits = true };
}
