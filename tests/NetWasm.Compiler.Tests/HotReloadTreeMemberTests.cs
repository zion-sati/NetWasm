// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The code that runs a virtual member for a compiled expression tree lists the types that answer it, so an edit that adds one is compiled whole.
// The page keeps its state all the same. An edit of anything else is served as ever.
public sealed class HotReloadTreeMemberTests(HotReloadProgramRunner programs)
{
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadTreeMembers");

    [Theory]
    [InlineData("a string", "Text(\"other\")", "last", 5)]
    [InlineData("a class with the interface's method", "Shaped(new AddedShape())", "whole", 7)]
    [InlineData("a class with an override", "Text(new AddedText())", "whole", 8)]
    [InlineData("a class without one", "Text(new AddedPlain())", "whole", 10)]
    [InlineData("a struct with an override", "Text(new AddedValue())", "whole", 9)]
    [InlineData("the first object of a class that the program has", "Shaped(new Unmade())", "whole", 4)]
    public void EachAnswers(string name, string edited, string served, int expected)
    {
        var added = name.Contains("the program has", StringComparison.Ordinal) || served == "last" ? "" : Added;
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            Assert.Equal([3, expected], _edits.Follow(target, name, served, Source("", "Shaped(new Shape())", "One"), Source(added, edited, "One")));
    }

    // The list has the enum already.
    [Fact]
    public void AMemberAddedToAnEnumIsServed()
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            Assert.Equal([3, 6], _edits.Follow(target, "a member", "last", Source("", "Text(Known.One)", "One"), Source("", "Text(Known.Second)", "One, Second")));
    }

    private const string Added = """
        public sealed class AddedShape : IShape { public int Area() => 7; }
        public sealed class AddedText { public override string ToString() => "8letters"; }
        public sealed class AddedPlain { public int Value; }
        public struct AddedValue { public override string ToString() => "9 letters"; }
        """;

    private static string Source(string added, string edited, string members) => $$"""
        using System;
        using System.Linq.Expressions;

        public enum Known { {{members}} }
        public interface IShape { int Area(); }
        public sealed class Shape : IShape { public int Area() => 3; }
        public sealed class Unmade : IShape { public int Area() => 4; }
        {{added}}
        public static class EntryPoint
        {
            private static readonly Expression<Func<IShape, int>> Area = shape => shape.Area();
            private static readonly Expression<Func<object, string>> Written = item => item.ToString()!;
            private static int Shaped(IShape shape) => Area.Compile()(shape);
            private static int Text(object item) => Written.Compile()(item).Length;
            private static int Edit(int value) => {{edited}};
            public static int Run(int value) => Edit(value) + (value > 1000 ? Text(Known.One) + Text(typeof(Unmade)) + Shaped(new Shape()) : 0);
        }
        """;
}
