// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests;

// The program compares the Type of an object with one that it makes objects of and with one that it never makes, whose code it has left out.
public sealed class HotReloadComparedTypeTests(HotReloadProgramRunner programs)
{
    private const string Added = "public sealed class Added { public int Side = 3; public override bool Equals(object other) => other is Added added && added.Side == Side; public override int GetHashCode() => 8; }";
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadComparedTypes");

    // The method that compares calls Equals too, which the added class answers, so the edit writes it again.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AMethodOfTheProgramGetsACaseForAnAddedClass(WasmTarget target) =>
        _edits.Follow(target, "a case", "last, last", Source("", "Alike(new Known(), new Known())"), Source(Added, "Alike(new Added(), new Added()) * 100 + Alike(new Added { Side = value + 1 }, new Added())"),
            Source(Added, "Alike(new Added(), new Known()) * 1000 + Alike(new Known(), new Known())"));

    // The code of an edit that compares a type for the first time asks for the type, which a program that never makes it doesn't have.
    [Theory]
    [InlineData("(item.GetType() == typeof(Known) ? 5 : 6) * 10 + (item.GetType() == typeof(Never) ? Never.Twice(value) : 7)", "last, last")]
    [InlineData("(item.GetType() == typeof(Known) ? (item.GetType() == typeof(Never) ? Never.Twice(value) : 4) : 7)", "last, last")]
    [InlineData("(item.GetType() == typeof(Added) ? 5 : 6) * 10 + (new Added().GetType() == typeof(Added) ? 7 : 8)", "last, last")]
    [InlineData("item.GetType() == typeof(Unnamed) ? 5 : 6", "last, last")]
    public void AnEditCompares(string compares, string served)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, compares, served, Source(Added, "Alike(item, item)"), Source(Added, compares), Source(Added, $"100 + ({compares})"));
        }
    }

    // The code behind the comparison is gone, so the first object of the type needs a full compile.
    [Fact]
    public void TheFirstObjectOfATypeThatWasLeftOutIsCompiledWhole() =>
        _edits.Follow(WasmTarget.Wasm32, "the first object", "last, whole", Source("", "Alike(item, item)"), Source("", "Alike(item, new Known()) * 10"), Source("", "Alike(new Never(), new Never()) * 100"));

    private static string Source(string types, string asked) => $$"""
        {{types}}
        public struct Seen { public int Side; }
        public sealed class Known { public int Side = 2; }
        public sealed class Unnamed { }
        public sealed class Never { public static int Twice(int value) => value * 2; }
        public static class EntryPoint
        {
            private static int Alike(object one, object other)
            {
                if (one.GetType() == typeof(Known)) return ((Known)one).Side + (one.Equals(other) ? 30 : 40);
                if (one.GetType() == typeof(Never)) return Never.Twice(41);
                return one.Equals(other) ? 5 : 6;
            }
            private static int Edit(int value, object item) => {{asked}};
            public static int Run(int value) => Edit(value, new Known()) + Alike(new Seen { Side = value }, new Seen { Side = value });
        }
        """;
}
