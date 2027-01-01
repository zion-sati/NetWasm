// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The compiler writes some of CoreLib's methods where they are called. One that a delegate holds has a function that forwards to
// it, and some of these list the program's types.
public sealed class HotReloadAddressedMethodTests(HotReloadProgramRunner programs)
{
    private const string Types = "public struct Spot { public int X; } public struct Named { public string Name; public int X; } public enum Mark : long { None, Second = 4 } public class Leaf { public int Side = 3; } "
        + "public struct Own { public int X; public override bool Equals(object other) => X == 9 || base.Equals(other); public override int GetHashCode() => base.GetHashCode(); }";

    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadAddressedMethod");

    public static TheoryData<string, string> Edits { get; } = new()
    {
        // A delegate that code of the program makes, of what an added type answers.
        { "Compared(new Spot { X = value }, new Spot { X = 3 })", "last, last" },
        { "Compared(new Named { Name = \"a\", X = value }, new Named { Name = \"a\", X = 3 })", "last, last" },
        // Its base.Equals is a comparison of its own fields, which is new.
        { "Compared(new Own { X = value }, new Own { X = 3 }) + Compared(new Own { X = 9 }, 3)", "whole, last" },
        { "Compared(Mark.Second, Mark.None)", "last, last" },
        { "((Leaf)Made(typeof(Leaf))).Side", "last, last" },
        { "Shown(new Spot { X = 1 }) + Shown(Mark.Second) + Shown(new Leaf())", "last, last" },
        // The first of its kind.
        // It gets its function with a whole compile.
        { "((Func<double, double>)Math.Sqrt)(16) > 3 ? 1 : 2", "whole, last" },
        { "((Func<double, double>)Math.Abs)(-4) > 3 ? 1 : 2", "whole, last" },
        { "((Func<Type>)new Leaf().GetType)().Name.Length", "last, last" },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void DoesWhatACallOfItDoes(string asked, string served)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 }) _edits.Follow(target, asked, served, Source("", "value"), Source(Types, asked), Source(Types, $"value + ({asked})"));
    }

    private static string Source(string types, string asked) => $$"""
        using System;
        using System.Runtime.CompilerServices;
        {{types}}
        public enum Kind { One, Two }
        public struct Pair { public int X; public object Item; }
        public struct Based { public int X; public override bool Equals(object other) => X == 7 || base.Equals(other); public override int GetHashCode() => base.GetHashCode(); }
        public class Kept { public int Side = 2; }
        public static class EntryPoint
        {
            private static int Compared(object one, object other)
            {
                Func<object, bool> same = one.Equals;
                Func<int> hash = one.GetHashCode;
                return (same(other) ? 1 : 2) + (same(one) ? 10 : 20) + (hash() == one.GetHashCode() ? 100 : 200);
            }
            private static double Half(double value) { Func<double, double> half = static of => of / 2; return half(value); }
            private static object Made(Type type) { Func<Type, object> make = RuntimeHelpers.GetUninitializedObject; return make(type); }
            private static int Shown(object value) { Func<string> show = value.ToString; return show().Length; }
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + Compared(new Pair { X = value }, new Pair()) + Compared(new Based { X = value }, "") + Compared(Kind.One, Kind.Two) + Compared("a", "b") +
                ((Kept)Made(typeof(Kept))).Side + Shown(Kind.Two) + Shown(new Pair()) + typeof(Kept).Name.Length + (int)Math.Sqrt(value) + (int)Half(value);
        }
        """;
}
