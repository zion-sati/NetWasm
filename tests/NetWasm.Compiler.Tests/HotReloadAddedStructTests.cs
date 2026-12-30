// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// An object that is a struct is compared, hashed and made by code of the program's that has a case for each struct.
public sealed class HotReloadAddedStructTests(HotReloadProgramRunner programs)
{
    // The fields of Holds are asked in every way: one with an answer of its own, one without, a nullable of each, a class and an interface's.
    private const string Structs = """
        public struct Plain { public int Number; public long Other; }
        public struct Own { public int Number; public override bool Equals(object other) => other is Own own && own.Number / 2 == Number / 2; public override int GetHashCode() => Number / 2; }
        public struct Pair(int first, string name) : IHeld { public int First = first; public string Name = name; public int Held() => First + 20; public override string ToString() => Name + First; }
        public struct Holds(int number) { public Own Own = new() { Number = number }; public Plain Plain = new() { Number = number }; public int? Maybe = number; public Known Known = new(number); public Own? Second = new() { Number = number }; }
        """;

    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadAddedStructs");

    public static TheoryData<WasmTarget, string> Asked { get; } = Rows(
        "Alike(new Plain { Number = value }, new Plain { Number = 3 }) * 100 + Alike(new Plain { Number = value }, new Plain { Number = 4 })",
        "Alike(new Pair(value, \"a\"), new Pair(3, \"a\")) * 100 + Alike(new Pair(value, \"a\"), new Pair(3, \"b\"))",
        "Alike(new Holds(value), new Holds(3)) * 100 + Alike(new Holds(value), new Holds(4))",
        "Alike(new Plain(), new Own())",
        "Alike((Own?)new Own { Number = value }, new Own { Number = 2 })",
        "AlikeValues(new Holds(value), new Holds(3))",
        "((IHeld)new Pair(value, \"a\")).Held() + new Pair(value, \"abc\").ToString().Length * 100",
        "$\"{new Pair(value, \"it\")}\".Length",
        "new Plain { Number = value }.ToString().Length + new Pair(value, \"a\").GetType().Name.Length * 100",
        "new Holds(value).Equals(new Holds(3)) ? 5 : 6",
        "new Holds(value).GetHashCode() == new Holds(3).GetHashCode() ? 5 : 6",
        "Alike(System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Plain)), new Plain())",
        "Alike(Made(typeof(Holds)), new Holds())",
        "Alike(Made(typeof(Own?)), new Own())",
        "Under(typeof(Own?)) + Under(typeof(Own)) * 100 + Under(typeof(Before?)) * 1000");

    [Theory]
    [MemberData(nameof(Asked))]
    public void IsServedFromTheLastCompile(WasmTarget target, string asked) =>
        _edits.Follow(target, asked, "last, last", Source("", "0"), Source(Structs, asked), Source(Structs, $"1000 + ({asked})"));

    // The program has a struct from the edit that adds it, so a later one that first boxes it brings only what it writes.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void IsBoxedByAnEditAfterTheOneThatAddsIt(WasmTarget target) =>
        _edits.Follow(target, "boxed later", "last, last, last, last", Source("", "0"), Source(Structs, "new Pair(value, \"a\").First + new Holds(value).Maybe.Value"),
            Source(Structs, "Alike(new Pair(value, \"a\"), new Pair(3, \"a\")) + new Holds(value).Maybe.Value"),
            Source(Structs, "AlikeValues(new Holds(value), new Holds(3))"),
            Source(Structs, "new Plain { Number = value }.Equals(new Plain { Number = 3 }) ? 5 : 6"));

    // The program has no description of the struct's fields for native code.
    [Fact]
    public void OfAProgramThatMarshalsStructs() =>
        _edits.Follow(WasmTarget.Wasm32, "marshals", "whole, last", Marshals("", "0"), Marshals("public struct Own { public int Number; public short Half; }", "Size(new Own { Number = value })"),
            Marshals("public struct Own { public int Number; public short Half; }", "1000 + Size(new Own { Number = value })"));

    // Marshal refuses a class that native code can't take, whose description says so. One that no code named before the edit has none.
    [Theory]
    [InlineData("", "typeof(Known)")]
    [InlineData("public class Added { }", "typeof(Added)")]
    public void OfAProgramThatAsksHowNativeCodeSeesAClass(string added, string named) =>
        _edits.Follow(WasmTarget.Wasm32, named, "whole, last", Marshals("", "0"), Marshals(added, $"SizeOf({named})"), Marshals(added, $"1000 + SizeOf({named})"));

    private static string Marshals(string types, string asked) => $$"""
        {{types}}
        public struct Wire { public int Number; }
        public class Known { public int Number = 2; }
        public static class EntryPoint
        {
            private static int SizeOf(System.Type type)
            {
                try { return System.Runtime.InteropServices.Marshal.SizeOf(type); }
                catch (System.ArgumentException) { return -7; }
            }
            private static int Size(object item) => System.Runtime.InteropServices.Marshal.SizeOf(item);
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + Size(new Wire()) + SizeOf(typeof(Wire)) + new Known().Number;
        }
        """;

    // The program boxes no struct before the edit, so its calls of an object's Equals share a function, which has no place for a comparison.
    [Theory]
    [InlineData("Same(new Pair { Text = Name(value), Number = value }, new Pair { Text = Name(value), Number = value })")]
    [InlineData("new Pair { Number = value }.Equals(new Pair { Number = value }) ? 1 : 2")]
    [InlineData("((object)new Pair { Number = value }).ToString().Length")]
    public void AProgramThatBoxesNoStruct(string asked)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, asked, "whole, last", Plain("", "0"), Plain("private struct Pair { public string Text; public int Number; }", asked),
                Plain("private struct Pair { public string Text; public int Number; }", $"1000 + ({asked})"));
        }
    }

    // Its calls have their comparisons in place, for an enum's, but it lacks the method that compares a field with an object in it.
    [Theory]
    [InlineData("new Pair { Text = Name(value), Number = value }.Equals(new Pair { Text = Name(value), Number = value }) ? 1 : 2", "last, last")]
    [InlineData("new Pair { Text = Name(value) }.GetHashCode() == new Pair { Text = Name(value) }.GetHashCode() ? 1 : 2", "last, last")]
    [InlineData("((object)new Pair { Text = Name(value) }).Equals(new Pair { Text = Name(value) }) ? 1 : 2", "last, last")]
    // Whole: the program asks no enum for its hash code.
    [InlineData("((System.DayOfWeek)value).ToString().Length + ((System.DayOfWeek)value).GetHashCode()", "whole, last")]
    public void AProgramThatBoxesAnEnumAlone(string asked, string served)
    {
        const string Pair = "public struct Pair { public string Text; public int Number; }";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, asked, served, BoxesAnEnum("", "0"), BoxesAnEnum(Pair, asked), BoxesAnEnum(Pair, $"1000 + ({asked})"));
        }
    }

    private static string BoxesAnEnum(string types, string asked) => $$"""
        {{types}}
        public static class EntryPoint
        {
            private static object s_day = System.DayOfWeek.Friday;
            private static string Name(int value) => value < 0 ? "none" : new string('a', value);
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + Name(value).Length + (s_day.Equals(System.DayOfWeek.Monday) ? 1 : 0);
        }
        """;

    private static string Plain(string types, string asked) => $$"""
        public static class EntryPoint
        {
            {{types}}
            private static int Same(object one, object other) => (one.Equals(other) ? 20 : 10) + (one.GetHashCode() == other.GetHashCode() ? 2 : 1);
            private static string Name(int value) => value + "abc";
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + (value < 0 ? Same(Name(1), Name(2)) : 0);
        }
        """;

    // .NET compares no inline array.
    [Theory]
    [InlineData(WasmTarget.Wasm32, "((Holds)Boxed(new Holds { Number = value })).Number * 10 + Compared(new Holds(), new Holds())", "last, last")]
    [InlineData(WasmTarget.Wasm64, "((Holds)Boxed(new Holds { Number = value })).Number * 10 + Compared(new Holds(), new Holds())", "last, last")]
    [InlineData(WasmTarget.Wasm32, "((Holds)Boxed(new Holds(\"abc\"))).Three[2].Length", "last, last")]
    [InlineData(WasmTarget.Wasm64, "((Holds)Boxed(new Holds(\"abc\"))).Three[2].Length", "last, last")]
    public void OneWithAnInlineArray(WasmTarget target, string asked, string served)
    {
        const string Types = "[System.Runtime.CompilerServices.InlineArray(3)] public struct Three { public string First; } " +
            "public struct Holds { public int Number; public Three Three; public Holds(string last) { Three[2] = last; } }";

        _edits.Follow(target, asked, served, Source("", "0"), Source(Types, asked), Source(Types, "1000 + " + asked));
    }

    private static TheoryData<WasmTarget, string> Rows(params string[] asked)
    {
        var rows = new TheoryData<WasmTarget, string>();
        foreach (var one in asked)
        {
            rows.Add(WasmTarget.Wasm32, one);
            rows.Add(WasmTarget.Wasm64, one);
        }

        return rows;
    }

    private static string Source(string types, string asked) => $$"""
        {{types}}
        public interface IHeld { int Held(); }
        public sealed class Known(int number) : IHeld { public int Held() => number; public override bool Equals(object other) => other is Known known && known.Held() == number; public override int GetHashCode() => number; }
        public struct Before { public int Number; public Known Known; }
        public static class EntryPoint
        {
            private static int Alike(object one, object other) => (one.Equals(other) ? 20 : 10) + (one.GetHashCode() == other.GetHashCode() ? 2 : 1);
            private static int Compared(object one, object other) { try { return one.Equals(other) ? 1 : 2; } catch (System.NotSupportedException) { return 3; } }
            private static int AlikeValues<T>(T one, T other) => Alike(one, other);
            private static int Under(System.Type type) => System.Nullable.GetUnderlyingType(type) is { } inner ? inner.Name.Length + 1 : 1;
            private static object Boxed(object value) => value;
            private static int? Maybe(int value) => value;
            private static object Made(System.Type type) => System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + Alike(new Before { Number = value, Known = new(1) }, new Before { Number = 3, Known = new(1) }) + ((Before)Made(typeof(Before))).Number + $"{value}{new Before()}".Length + Maybe(value).Value + Compared("a", "b") + Under(typeof(int?));
        }
        """;
}
