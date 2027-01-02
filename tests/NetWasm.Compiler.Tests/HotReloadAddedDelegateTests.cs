// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A delegate is called through a function of its type. The first call of a delegate of a type brings that function with the edit, be the
// type a new one, another instantiation, or one that the program has and calls none of.
public sealed class HotReloadAddedDelegateTests(HotReloadProgramRunner programs)
{
    private const string Added = """
        public delegate int Counts(Added item, int by);
        public delegate Wide Widens(long first, double second);
        public class Added { public int Side; public int Sum(Added other, int by) => Side + other.Side * by; public virtual int Twice(int value) => value * 2 + Side; }
        public sealed class Raises { public event EventHandler<Added> Raised; public int Total; public void Take(object sender, Added item) => Total += item.Side; public int Raise(Added item) { Raised?.Invoke(this, item); return Total; } }
        """;

    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadAddedDelegates");

    [Theory]
    [InlineData("(((Func<Added, bool>)(item => item.Side > value))(new Added { Side = 9 }) ? 5 : 6)", "last, last")]
    [InlineData("((Counts)new Added { Side = value }.Sum)(new Added { Side = 4 }, 10)", "last, last")]
    [InlineData("((Widens)((first, second) => new Wide { One = first + value, Two = second * 2, Text = \"wide\" }))(5, 1.5).Sum()", "last, last")]
    // The delegate holds the override, which is looked up in the object.
    [InlineData("((Func<int, int>)new Added { Side = 7 }.Twice)(value)", "whole, last")]
    // A delegate of another one's Invoke. C# keeps the inner one in a static field, and nothing in the program stores one of its type.
    [InlineData("((Func<int, int>)((Quiet)(given => given + 1)).Invoke)(value)", "whole, last")]
    [InlineData("((Func<int, int>)((Quiet)(given => given + value)).Invoke)(3)", "last, last")]
    [InlineData("((Quiet)(given => given + value))(40)", "last, last")]
    [InlineData("Raised(new Raises(), new Added { Side = value })", "last, last")]
    [InlineData("Several(value)", "last, last")]
    [InlineData("new List<Added> { new Added { Side = value }, new Added { Side = 30 } }.FindAll(item => item.Side > 20).Count", "last, last")]
    [InlineData("((object)value is Counts ? 3 : 4)", "last, last")]
    public void AnEditIsTheFirstToCallADelegateOfAType(string asked, string served)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, asked, served, Source("", "", "0"), Source(Added, Uses, asked), Source(Added, Uses, $"100 + {asked}"));
        }
    }

    // A static method is called without an object, or with the one it is bound to as its first argument.
    [Theory]
    [InlineData("((Func<int, int>)Plain.Twice)(value)", "last, last")]
    // C# keeps this one in a static field too.
    [InlineData("((Quiet)Plain.Twice)(value)", "whole, last")]
    [InlineData("((Func<int>)new Added { Side = value }.Bound)()", "last, last")]
    [InlineData("((Func<int, int>)Shape.Doubled)(value)", "last, last")]
    // The index the delegate holds names the method alone, and this one starts its type first.
    [InlineData("((Quiet)Starts.Given)(value) + Starts.Count", "whole, last")]
    public void AnEditMakesADelegateOfAStaticMethod(string asked, string served)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, asked, served, Source("", "", "0"), Source(Statics, "", asked), Source(Statics, "", $"100 + {asked}"));
        }
    }

    private const string Statics = """
        public sealed class Added { public int Side; }
        public struct Shape { public int Side; public static int Doubled(int value) => value * 2 + 1; }
        public static class Plain { public static int Twice(int value) => value * 2; public static int Bound(this Added item) => item.Side + 5; }
        public static class Starts { public static readonly int Count; static Starts() { Count = 40; } public static int Given(int value) => value + Count; }
        """;

    private const string Uses = """
        static int Raised(Raises raises, Added item) { raises.Raised += raises.Take; raises.Raised += (sender, given) => raises.Total += given.Side * 100; raises.Raise(item); raises.Raised -= raises.Take; return raises.Raise(item); }
        static int Several(int value) { var sum = 0; Action<Added> each = item => sum += item.Side; each += item => sum = sum * 10 + item.Side; each += each; each(new Added { Side = value }); return sum + each.GetInvocationList().Length * 100000; }
        """;

    private static string Source(string types, string methods, string asked) => $$"""
        using System;
        using System.Collections.Generic;
        {{types}}
        public delegate int Quiet(int given);
        public struct Seen { public int Side; }
        public struct Wide { public long One; public double Two; public string Text; public int Sum() => (int)(One + Two * 100) + Text.Length; }
        public static class EntryPoint
        {
            private static readonly List<Quiet> s_quiet = [new Known().Same];
            {{methods}}
            private static bool Alike(object one, object other) => one.Equals(other);
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + s_quiet.Count + (Alike(new Seen { Side = value }, new Seen { Side = value }) ? 0 : 1000) + new Wide { One = value, Text = "" }.Sum() + new Known().Hear();
        }
        public sealed class Known
        {
            // The first delegate that calls several, and the first event, are compiled whole: library code combines them.
            private event EventHandler<string> Heard;
            public int Same(int given) => given;
            public int Hear() { EventHandler<string> heard = (_, said) => { }; Heard += heard; Heard += heard; Heard -= heard; Heard(this, ""); return Heard.GetInvocationList().Length; }
        }
        // The first extension method of an assembly gives the assembly an attribute, which starts the program again.
        public static class Extended { public static int Same(this Known known) => 0; }
        """;
}
