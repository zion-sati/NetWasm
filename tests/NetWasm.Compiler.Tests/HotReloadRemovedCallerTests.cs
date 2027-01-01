// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// Code has a case for each type of the program that may answer a virtual call. What the program was built from still names such code
// after an edit removed it, and then an edit adds a type. The code may come back after that.
public sealed class HotReloadRemovedCallerTests(HotReloadProgramRunner programs)
{
    private const string Mark = "public enum Mark { First, Second }",
        Named = "public sealed class Named { public override string ToString() => \"named\"; public override bool Equals(object other) => other is Named; public override int GetHashCode() => 3; }",
        Spot = "public struct Spot { public int X; }";

    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadRemovedCaller");

    public static TheoryData<string, string, string[]> Edits { get; } = new()
    {
        { "a call on an enum", "last, last, last", Removing("private static int Later(Kind kind) => kind.ToString().Length;", "Later(Kind.One)", Mark, "Mark.Second.ToString().Length") },
        { "a call on an object", "last, last, last", Removing("private static bool Later(object one, object other) => one.Equals(other);", "(Later(3, value) ? 1 : 2)", Named, "(Same(new Named(), new Named()) ? 1 : 2)", "(Later(new Named(), new Named()) ? 3 : 4)") },
        { "a call on a struct", "last, last, last", Removing("private static bool Later(Pair pair, object other) => pair.Equals(other);", "(Later(default, new Pair { X = 1 }) ? 1 : 2)", Spot, "(new Spot { X = 1 }.Equals(new Spot { X = 1 }) ? 1 : 2)") },
        { "an instantiation of a method", "last, last, last", Removing("private static int Later<T>(T shown) => shown.ToString().Length + (shown.Equals(default(T)) ? 10 : 20);", "Later(Kind.One) + Later(\"text\") + Later(default(Pair))", Mark, "Mark.Second.ToString().Length", "Later(Kind.One) + Later(Mark.Second)") },
        // The page still runs it, and a fresh start runs what does the same.
        { "code that a delegate runs", "last, last", [Source("Holds(\"text\")", "private static int Holds(object shown) { s_held ??= Later; return s_held(shown, shown); } private static int Later(object one, object other) => one.ToString().Length + (one.Equals(other) ? 10 : 20);"),
            Source("value"), Source("s_held is { } held ? held(new Named(), new Named()) : 15", types: Named)] },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void HasNoCaseForATypeThatAnEditAdds(string name, string served, string[] versions)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 }) _edits.Follow(target, name, served, versions);
    }

    private static string[] Removing(string caller, string called, string type, string use, string? again = null) =>
        [Source($"{called} + value", caller), Source("value"), Source($"{use} + value", types: type), Source($"{again ?? called} + {use}", caller, type)];

    private static string Source(string edited, string members = "", string types = "") => $$"""
        using System;
        {{types}}
        public enum Kind { One, Two }
        public struct Pair { public int X; }
        public static class EntryPoint
        {
            private static Func<object, object, int> s_held;
            {{members}}
            private static bool Same(object one, object other) => one.Equals(other);
            private static int Edit(int value) => {{edited}};
            public static int Run(int value) => Edit(value) + Kind.Two.ToString().Length + ((object)Kind.One).ToString().Length + (Same(new Pair(), new Pair()) ? 1 : 0) + (Same(Kind.One, "") ? 1 : 0) + (s_held is null ? 0 : 0);
        }
        """;
}
