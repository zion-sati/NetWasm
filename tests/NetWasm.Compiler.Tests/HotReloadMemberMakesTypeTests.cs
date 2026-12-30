// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests;

// The first object of a type comes from a member that an edit adds, or from a field that nothing used, and code that no edit changed
// compares a Type with it. Each program asks for the one type, so that nothing else stands in the way of the last compile. The edit is compiled whole and the app
// starts again; the next one is served.
public sealed class HotReloadMemberMakesTypeTests(HotReloadProgramRunner programs)
{
    private const string Item = "class Item { public int First = 1; }";
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadMemberMakesType");

    public static TheoryData<string, string, string, string, string> Members { get; } = new()
    {
        { "an added field's initializer", "Unmade", Item, "class Item { public int First = 1; public object Made = new Unmade(); }", "Is(new Item().Made)" },
        { "an added field of the type", "Unmade", Item, "class Item { public int First = 1; public Unmade Made = new(); }", "Is(new Item().Made)" },
        { "an added field's boxed struct", "Small", Item, "class Item { public int First = 1; public object Made = new Small(); }", "Is(new Item().Made)" },
        { "an added field's boxed enum", "Mark", Item, "class Item { public int First = 1; public object Made = Mark.Two; }", "Is(new Item().Made)" },
        { "an added field's array", "Unmade[]", Item, "class Item { public int First = 1; public object Made = new Unmade[1]; }", "Is(new Item().Made)" },
        { "an added field's generic object", "Box<int>", Item, "class Item { public int First = 1; public object Made = new Box<int>(); }", "Is(new Item().Made)" },
        { "an added field's Type", "Unmade", Item, "class Item { public int First = 1; public System.Type Made = typeof(Unmade); }", "Of(new Item().Made)" },
        { "an added field of a struct, boxed", "Small", Item, "class Item { public int First = 1; public Small Made; }", "Is(s_item.Made)" },
        { "an added nullable field, boxed", "Small", Item, "class Item { public int First = 1; public Small? Made = new Small(); }", "Is(new Item().Made)" },
        { "an added event's delegate", "System.Func<Unmade>", Item, "class Item { public int First = 1; public event System.Func<Unmade> Made; public object Heard() { Made += static () => null; return Made; } }", "Is(s_item.Heard())" },
        { "an added property's body", "Unmade", Item, "class Item { public int First = 1; public object Made => new Unmade(); }", "Is(s_item.Made)" },
        { "an added property's own field", "Unmade", Item, "class Item { public int First = 1; public Unmade Made { get; set; } = new(); }", "Is(new Item().Made)" },
        { "an initializer", "Unmade", "class Item { public object Made; }", "class Item { public object Made = new Unmade(); }", "Is(new Item().Made ?? s_item)" },
        { "an initializer that calls", "Unmade", "class Item { public object Made; }", "class Item { public object Made = Make(); static object Make() => new Unmade(); }", "Is(new Item().Made ?? s_item)" },
        { "a call before the base constructor", "Unmade", "class Base { public object Made; public Base(object made) => Made = made; } class Item : Base { public Item() : base(null) { } }",
            "class Base { public object Made; public Base(object made) => Made = made; } class Item : Base { public Item() : base(new Unmade()) { } }", "Is(new Item().Made ?? s_item)" },
        // The objects have these from the start, so the types have numbers, and nothing boxed one.
        { "a struct's field, boxed", "Small", "class Item { public Small Made; }", "class Item { public Small Made; }", "Is(s_item.Made)" },
        { "an enum's field, boxed", "Mark", "class Item { public Mark Made; }", "class Item { public Mark Made; }", "Is(s_item.Made)" },
        { "a generic struct's field, boxed", "Pair<int>", "class Item { public Pair<int> Made; }", "class Item { public Pair<int> Made; }", "Is(s_item.Made)" },
        { "a struct's field in a generic method", "Small", "class Item { public Small Made; }", "class Item { public Small Made; }", "Boxed(s_item.Made)" },
    };

    [Theory]
    [MemberData(nameof(Members))]
    public void ItsTypeIsKnown(string name, string type, string before, string after, string asked)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, name, "whole, last", Source(type, before, "0"), Source(type, after, asked), Source(type, after, $"100 + ({asked})"));
    }

    private static string Source(string type, string item, string asked) => $$"""
        public sealed class Unmade { }
        public struct Small { public int Side; }
        public struct Pair<T> { public T One; }
        public enum Mark { One, Two }
        public sealed class Box<T> { public T Value; }
        {{item}}
        public static class EntryPoint
        {
            private static readonly Item s_item = new();
            private static readonly object s_number = 1;
            private static int Is(object one) => Of(one.GetType()) * 10 + (one.GetType() == typeof({{type}}) ? 1 : 2);
            private static int Of(System.Type type) => type == typeof({{type}}) ? 1 : 2;
            private static int Boxed<T>(T one) => Is(one);
            private static int Edit() => {{asked}};
            public static int Run(int value) => Edit() * 1000 + Is(s_number) + Is(s_item) + Of(typeof(string)) + Boxed(s_item);
        }
        """;
}
