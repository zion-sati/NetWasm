// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests;

// Each instantiation of a generic type has static fields and a static constructor of its own. The program has those of int.
public sealed class HotReloadInstantiationStateTests(HotReloadProgramRunner programs)
{
    private const string Types = "public sealed class Item { public int Side = 6; } public struct Pair { public int First; public string Name; }";

    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadInstantiationState");

    public static TheoryData<WasmTarget, string, string> Asked { get; } = Rows(
        ("", "Keep<string>.Set(Text(value)).Length + Keep<int>.Set(value)"),
        (Types, "Keep<Item>.Set(new Item { Side = value }).Side"),
        (Types, "Keep<Pair>.Set(new Pair { First = value, Name = Text(value) }).Name.Length * 10 + Keep<Pair>.Last.First"),
        ("", "Started<string>.Name.Length + Started<long>.Name.Length * 100"),
        (Types, "Started<Item>.Name.Length * 100 + Started<Item>.Same(new Item())"),
        (Types + "public static class Own<T> { public static int Count = 5; public static T Last; public static readonly string Name = typeof(T).Name; }",
            "Own<int>.Count++ - Own<int>.Count-- + Own<Item>.Name.Length + (Own<string>.Last is null ? 100 : 0)"),
        (Types, "EqualityComparer<Item>.Default.Equals(new Item(), new Item()) ? 1 : 2"));

    [Theory]
    [MemberData(nameof(Asked))]
    public void IsServedFromTheLastCompile(WasmTarget target, string types, string asked) =>
        _edits.Follow(target, asked, "last, last", Source("", "0"), Source(types, asked), Source(types, $"1000 + ({asked})"));

    // The static constructor has run for the edit before, and does not run again.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void IsThatOfTheEditBefore(WasmTarget target) =>
        _edits.Follow(target, "over edits", "last, last, last, last", Source("", "0"), Source("", "Started<string>.Name.Length"), Source("", "Started<string>.Name.Length * 2"),
            Source("", "Started<string>.Name.Length + Started<long>.Name.Length"), Source("", "0"));

    // The program has no array of the edit's type.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AListOfAnAddedTypeIsCompiledWhole(WasmTarget target)
    {
        const string Asked = "new List<Item> { new Item { Side = value }, new Item() }[1].Side";

        _edits.Follow(target, "a list", "whole, last", Source("", "0"), Source(Types, Asked), Source(Types, "1000 + " + Asked));
    }

    private static TheoryData<WasmTarget, string, string> Rows(params (string Types, string Asked)[] edits)
    {
        var rows = new TheoryData<WasmTarget, string, string>();
        foreach (var (types, asked) in edits)
        {
            rows.Add(WasmTarget.Wasm32, types, asked);
            rows.Add(WasmTarget.Wasm64, types, asked);
        }

        return rows;
    }

    private static string Source(string types, string asked) => $$"""
        using System;
        using System.Collections.Generic;
        {{types}}
        public static class Keep<T> { public static int Sets; public static T Last; public static T Set(T value) { Last = value; Sets++; GC.Collect(); EntryPoint.Text(7); return Last; } }
        public static class Started<T>
        {
            public static readonly string Name = EntryPoint.Text(typeof(T).Name.Length);
            private static readonly T s_first;
            static Started() { s_first = default; EntryPoint.Starts++; }
            public static int Same(T value) => EqualityComparer<T>.Default.Equals(s_first, value) ? 1 : 2;
        }
        public sealed class Known { public int Side = 2; }
        // An object of a struct, which gives the calls of Equals and GetHashCode a place for the comparison of one.
        public struct Seen { public int Side; }
        public static class EntryPoint
        {
            public static int Starts;
            public static string Text(int count) => new string('x', count);
            // What the program has of the types that an edit asks for.
            private static int Of<T>() where T : notnull => typeof(T).Name.Length + (EqualityComparer<T>.Default.Equals(default, default) ? 1 : 2);
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) * 10 + Keep<int>.Set(value) + Started<int>.Name.Length + Started<int>.Same(1) + new List<int> { value }[0] + Of<string>() + Of<long>() + Of<Known>() + (((object)new Seen { Side = value }).Equals(new Seen { Side = value }) ? 0 : 1) + (Edit(0) is 0 ? 0 : Starts);
        }
        """;
}
