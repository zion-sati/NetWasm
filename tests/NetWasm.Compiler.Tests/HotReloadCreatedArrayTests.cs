// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests;

// The program makes an array of the Type it is given, and an edit names a value type that no code named, or one it adds, by itself or as an argument.
// Only a full compile gives the program the array.
public sealed class HotReloadCreatedArrayTests(HotReloadProgramRunner programs)
{
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadCreatedArrays");

    private const string Vectors = "private static int Vector(Type element) { var made = Array.CreateInstance(element, 3); return made.Length * 10 + made.Rank; }";
    private const string Tables = "private static int Table(Type element) => Array.CreateInstance(element, 2, 3).Length;";
    private const string Bounds = "private static int Bounded(Type element) => Array.CreateInstance(element, new[] { 2, 3 }, new[] { 1, 1 }).Length;";

    public static TheoryData<WasmTarget, string, string> Named { get; } = Rows(
        // The program has Own only in a field, so the edit is the first to make an array or an object of it.
        ("Vector(typeof(Own))", "last, last"),
        // An argument of a type that the edit names comes with that type.
        ("Vector(Argument(typeof(IHas<Own>)))", "last, last"),
        ("Vector(Argument(typeof(Box<Own>)))", "last, last"),
        ("Table(Argument(typeof(IHas<Own>)))", "last, last"),
        ("Bounded(Argument(typeof(IHas<Own>)))", "last, last"),
        // The program names Kept, so it has both kinds of array.
        ("Vector(Argument(typeof(IHas<Kept>)))", "last, last"),
        ("Table(Argument(typeof(IHas<Kept>)))", "last, last"),
        // A program that makes no array by Type needs none.
        ("Argument(typeof(IHas<Own>)).Name.Length", "last, last"),
        ("ArrayOf(Argument(typeof(IHas<Own>)))", "last, last"),
        ("Resized<Own>()", "last, last"),
        ("Copied<Own>()", "last, last"),
        ("Activated<Own?>()", "last, last"),
        ("Under(Argument(typeof(IHas<Own?>)))", "last, last"));

    [Theory]
    [MemberData(nameof(Named))]
    public void AnEditMayNameTheElementsOfAnArray(WasmTarget target, string made, string served) =>
        _edits.Follow(target, made, served, [.. new[] { "0", made, $"100 + ({made})" }.Select(Program(made))]);

    public static TheoryData<WasmTarget, string, string> Added { get; } = Rows(
        ("Vector(typeof(New))", "last, last"),
        ("Table(typeof(New))", "last, last"),
        ("Vector(Argument(typeof(IHas<New>)))", "last, last"),
        ("Vector(((object)new New()).GetType())", "last, last"),
        ("ArrayOf(typeof(New))", "last, last"),
        ("Resized<New>()", "last, last"),
        ("Copied<New>()", "last, last"),
        ("Activated<New>()", "last, last"),
        ("Activated<New?>()", "last, last"),
        ("Under(typeof(New?))", "last, last"));

    [Theory]
    [MemberData(nameof(Added))]
    public void AnEditMayAddTheElementsOfAnArray(WasmTarget target, string made, string served) =>
        _edits.Follow(target, made, served, [Program(made)("0"), .. new[] { made, $"100 + ({made})" }.Select(Program(made)).Select(static edit => $"{edit}\npublic struct New {{ public int X; }}")]);

    // The program has what the edit calls, and uses it with a type of its own.
    private static readonly (string Name, string Declaration, string Known)[] s_uses =
    [
        ("Vector", Vectors, "Vector(typeof(long)) + Vector(Argument(typeof(IHas<long>)))"),
        ("Table", Tables, "Table(typeof(long)) + Table(Argument(typeof(IHas<long>)))"),
        ("Bounded", Bounds, "Bounded(typeof(long)) + Bounded(Argument(typeof(IHas<long>)))"),
        ("ArrayOf", "private static int ArrayOf(Type element) => element.MakeArrayType().GetElementType() == element ? 5 : 6;", "ArrayOf(typeof(long)) + ArrayOf(typeof(string))"),
        ("Resized", "private static int Resized<T>() { var items = new T[2]; Array.Resize(ref items, 5); return items.Length; }", "Resized<long>()"),
        ("Copied", "private static int Copied<T>() { var items = new List<T> { default(T), default(T) }; return items.ToArray().Length; }", "Copied<long>()"),
        ("Activated", "private static int Activated<T>() => Activator.CreateInstance<T>() is null ? 7 : 8;", "Activated<long>() + Activated<long?>()"),
        ("Under", "private static int Under(Type type) => Nullable.GetUnderlyingType(type) is { } under ? under.Name.Length : 9;", "Under(typeof(long)) + Under(typeof(long?))"),
    ];

    private static Func<string, string> Program(string asked)
    {
        var uses = s_uses.Where(use => asked.Contains($"{use.Name}(", StringComparison.Ordinal) || asked.Contains($"{use.Name}<", StringComparison.Ordinal)).ToArray();
        return made => $$"""
            using System;
            using System.Collections.Generic;
            public struct Own { public int X; }
            public struct Kept { public int X; }
            // An object of a struct, which gives the calls of Equals and GetHashCode a place for the comparison of one.
            public struct Seen { public int X; }
            public interface IHas<T> { }
            public class Box<T> { public T Value; }
            public static class EntryPoint
            {
                // No code names the type itself.
                private static Own s_own;
                {{string.Join("\n    ", uses.Select(static use => use.Declaration))}}
                private static Type Argument(Type type) => type.GetGenericArguments()[0];
                private static int Edit(int value) => {{made}};
                public static int Run(int value)
                {
                    s_own.X = value;
                    var kept = new Kept[value];
                    return Edit(value) * 1000 + (((object)new Seen { X = value }).Equals(new Seen { X = value }) ? 0 : 1) + kept.Length + s_own.X + Argument(typeof(IHas<long>)).Name.Length + {{string.Join(" + ", uses.Select(static use => use.Known).Prepend("0"))}};
                }
            }
            """;
    }

    private static TheoryData<WasmTarget, string, string> Rows(params (string Made, string Served)[] rows)
    {
        var data = new TheoryData<WasmTarget, string, string>();
        foreach (var (made, served) in rows)
        {
            data.Add(WasmTarget.Wasm32, made, served);
            data.Add(WasmTarget.Wasm64, made, served);
        }
        return data;
    }
}
