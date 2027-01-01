// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests;

// The program asks about types that it makes nothing of, and an edit makes the first of one. What a compile answered for as long as
// nothing makes the type then needs an answer again. The program compares a Type with Unmade and Box<Known>, and does all else with Never.
public sealed class HotReloadUnmadeTypeTests(HotReloadProgramRunner programs)
{
    // What a program asks, each with the question of an object or a Type that the program has. It holds only those that a version of it
    // names: a search of its types, which some of the library's methods make, keeps every comparison.
    private static readonly ImmutableArray<Question> s_questions =
    [
        new("Is", "private static int Is(object one) => one.GetType() == typeof(Unmade) ? 4 : one.GetType() == typeof(Box<Known>) ? 5 : 6;",
            "Is(s_known)"),
        new("Of", "private static int Of(System.Type type) => type == typeof(Unmade) ? 1 : type == typeof(Box<Known>) ? 2 : 3;",
            "Of(typeof(Known))"),
        new("Kind", "private static int Kind<T>(T one) => typeof(T) == typeof(Unmade) ? 1 : one.GetType() == typeof(T) ? 2 : 3;",
            "Kind(s_known)"),
        new("Test", "private static int Test(object one) => (one is Never ? 1 : 2) + (one as Never)?.Side ?? 20;",
            "Test(s_known)"),
        new("Cast", "private static int Cast(object one) { try { return ((Never)one).Side; } catch (System.InvalidCastException) { return 1; } }",
            "Cast(s_known)"),
        new("Switch", "private static int Switch(object one) => one switch { Derived => 1, Never { Side: 7 } => 2, INever => 3, Known known => known.Side + 10, _ => 5 };",
            "Switch(s_known)"),
        new("Call", "private static int Call(object one) => one is INever never ? never.Sides() : 1;",
            "Call(s_known)"),
        new("Store", "private static int Store(object one) { object[] all = new Known[1]; try { all[0] = one; return 1; } catch (System.ArrayTypeMismatchException) { return 2; } }",
            "Store(s_known)"),
        new("Catch", "private static int Catch(object one) { try { if (one is System.Exception thrown) throw thrown; return 1; } catch (NeverThrown) { return 2; } catch (System.Exception) { return 3; } }",
            "Catch(s_known) + Catch(new System.InvalidOperationException())"),
        new("Above", "private static int Above(object one) => Above(one.GetType()) + (one is Middle ? 10 : 20) + (one is IAsked ? 100 : 200); private static int Above(System.Type type) => type.BaseType == typeof(Middle) ? 1 : type.BaseType == typeof(Known) ? 2 : 3;",
            "Above(new Early())"),
        new("First", "private static int First(object one) => one.GetType().GetInterfaces()[0] == typeof(IAsked) ? 1 : one.GetType().GetInterfaces()[0] == typeof(INever) ? 2 : 3;",
            "First(new Early())"),
        new("Argument", "private static int Argument(object one) { var all = one.GetType().GetInterfaces(); return all[all.Length - 1].GetGenericArguments()[0] == typeof(Part) ? 1 : 2; }",
            "Argument(new Early())"),
        new("Found", "private static int Found(System.Type type) => type is null ? 9 : type == typeof(Middle) ? 1 : type == typeof(Holder<Known>) ? 2 : 3; private static bool Holds(object one) => one is Holder<Known>;",
            "Found(typeof(Known)) + (Holds(s_known) ? 1 : 0)"),
        new("Held", "private static int Held(object one) => one is null || one.GetType() == typeof(Unmade) || one is Later ? 4 : 5;",
            "Held(s_known)"),
        new("HeldBelow", "private static int HeldBelow(object one) => one is null || one.GetType().BaseType == typeof(Middle) || one is Unmade ? 4 : 5;",
            "HeldBelow(s_known)"),
        new("Culture", "private static string Culture() => System.Globalization.CultureInfo.InvariantCulture.GetType().Name;",
            "Culture().Length"),
    ];

    private sealed record Question(string Name, string Declaration, string Known);

    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadUnmadeTypes");

    public static TheoryData<WasmTarget, string> Asked { get; } = Rows(
        "Is(new Unmade())",
        "Is(new Box<Known>())",
        "Is(new Box<Unmade>())",
        "Of(typeof(Unmade)) * 10 + Of(typeof(Box<Known>))");

    // These ask by the number of the type or by its methods, which a compile keeps, and Kind compares with a type of its own instantiation. The
    // first object of the type gets what an added type's does.
    public static TheoryData<WasmTarget, string> Kept { get; } = Rows(
        "Kind(new Unmade())",
        "Call(new Never())",
        "Call(new Derived())",
        "Store(new Never())",
        "Test(new Never())",
        "Cast(new Never())",
        "Switch(new Never())",
        "Catch(new NeverThrown())");

    [Theory]
    [MemberData(nameof(Kept))]
    public void HasItsAnswerWhereNoneWasLeftOut(WasmTarget target, string asked) =>
        Follow(target, asked, "last, last", "0", asked, $"100 + ({asked})");

    // The last compile serves none of them: it left out comparisons with the Type of a type that nothing made, and nothing says where.
    [Theory]
    [MemberData(nameof(Asked))]
    public void IsAskedAboutOnceAnEditMakesOne(WasmTarget target, string asked) =>
        Follow(target, asked, "whole, last", "0", asked, $"100 + ({asked})");

    // Nothing makes a Middle or an IAsked, and the program tests for both, so they have numbers. A class that an edit adds gives their
    // Type objects.
    [Theory]
    [InlineData(WasmTarget.Wasm32, "Above(new Later())")]
    [InlineData(WasmTarget.Wasm64, "Above(new Later())")]
    [InlineData(WasmTarget.Wasm32, "Above(typeof(Later))")]
    [InlineData(WasmTarget.Wasm64, "Above(typeof(Later))")]
    [InlineData(WasmTarget.Wasm32, "First(new Later())")]
    [InlineData(WasmTarget.Wasm64, "First(new Later())")]
    [InlineData(WasmTarget.Wasm32, "Argument(new Taker())")]
    [InlineData(WasmTarget.Wasm64, "Argument(new Taker())")]
    public void IsGivenByAnotherTypeThatAnEditMakes(WasmTarget target, string asked) =>
        Follow(target, asked, "whole, last", "0", asked, $"100 + ({asked})");

    // The first search of the program's types gives any of them.
    [Theory]
    [InlineData(WasmTarget.Wasm32, "Found(System.Type.GetType(\"Middle\"))")]
    [InlineData(WasmTarget.Wasm64, "Found(System.Type.GetType(\"Middle\"))")]
    [InlineData(WasmTarget.Wasm32, "Found(typeof(Holder<>).MakeGenericType(typeof(Known)))")]
    [InlineData(WasmTarget.Wasm64, "Found(typeof(Holder<>).MakeGenericType(typeof(Known)))")]
    public void IsGivenByASearchThatAnEditMakes(WasmTarget target, string asked) =>
        Follow(target, asked, "whole, last", "Culture().Length * 0", $"{asked} + Culture().Length * 0", $"100 + ({asked})");

    // The page may still hold the object, so what the program answered while it made one stays right.
    [Theory]
    [InlineData(WasmTarget.Wasm32, "Is(new Unmade())")]
    [InlineData(WasmTarget.Wasm64, "Is(new Unmade())")]
    [InlineData(WasmTarget.Wasm32, "Switch(new Never())")]
    [InlineData(WasmTarget.Wasm64, "Switch(new Never())")]
    public void MayLoseTheOnlyCodeThatMakesOne(WasmTarget target, string asked) =>
        Follow(target, asked, "last, last", asked, "0", asked);

    // A whole compile of a program that no longer makes one answers for the object that the page still holds. A new start holds none. The first
    // Box<Known> takes a whole compile, as above.
    [Theory]
    [InlineData(WasmTarget.Wasm32, "Held(s_one ??= new Unmade())")]
    [InlineData(WasmTarget.Wasm64, "Held(s_one ??= new Unmade())")]
    [InlineData(WasmTarget.Wasm32, "HeldBelow(s_one ??= new Later())")]
    [InlineData(WasmTarget.Wasm64, "HeldBelow(s_one ??= new Later())")]
    public void IsStillHeldAfterItsMakerIsGone(WasmTarget target, string made) =>
        Follow(target, made, "whole, whole, last", "0", made, "Held(s_one) + HeldBelow(s_one) + Is(new Box<Known>())",
            "Held(s_one) + HeldBelow(s_one) + 1");

    private static TheoryData<WasmTarget, string> Rows(params string[] rows)
    {
        var data = new TheoryData<WasmTarget, string>();
        foreach (var asked in rows)
        {
            data.Add(WasmTarget.Wasm32, asked);
            data.Add(WasmTarget.Wasm64, asked);
        }

        return data;
    }

    private void Follow(WasmTarget target, string asked, string served, params string[] edits)
    {
        var program = Program([.. s_questions.Where(question => edits.Any(edit => Regex.IsMatch(edit, $@"\b{question.Name}\(")))]);
        _edits.Follow(target, asked, served, [.. edits.Select(program)]);
    }

    private static Func<string, string> Program(Question[] questions) => asked => $$"""
        public class Known { public int Side = 2; }
        public class Box<T> { public T Value; }
        public sealed class Unmade { }
        public interface INever { int Sides(); }
        public class Never : INever { public int Side = 7; public virtual int Sides() => Side; }
        public sealed class Derived : Never { public override int Sides() => 8; }
        public sealed class NeverThrown : System.Exception { }
        public interface IAsked { }
        public class Middle { }
        public sealed class Taker : IOf<Part> { }
        public sealed class Later : Middle, IAsked { }
        public interface IOf<T> { }
        public sealed class Part { }
        public sealed class Holder<T> { }
        public sealed class Early : Known, INever, IOf<Known> { public int Sides() => 1; }
        public static class EntryPoint
        {
            private static readonly object s_known = new Known();
            private static object s_one;
            {{string.Join("\n    ", questions.Select(static question => question.Declaration))}}
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) * 1000 + {{string.Join(" + ", questions.Select(static question => question.Known))}} + (new Box<string>().Value is null ? 1 : 0);
        }
        """;
}
