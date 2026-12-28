// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Each edit is compiled from the last compile and its patch given to one running instance, which must then answer as a
// new start of the edited program does.
public sealed class HotReloadPatchTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadProgram";

    private const string Source = """
        using System;

        public static class EntryPoint
        {
            private static string s_first = "";

            private static string Name(int value) => "one";

            private static int Weight(string text)
            {
                var sum = 0;
                foreach (var character in text) sum = sum * 31 + character;
                return sum;
            }

            public static int Run(int value)
            {
                if (s_first.Length == 0) s_first = Name(value);
                return Weight(Name(value) + value) * 2 + (ReferenceEquals(Name(value), Name(value)) ? 1 : 0);
            }
        }
        """;

    // A new literal, one the program has, another new one, the first again, and halves of a surrogate pair.
    private static readonly string[] Literals =
    [
        """ => "one";""",
        """ => value > 2 ? "a literal no one had" : "nor this";""",
        """ => "";""",
        """ => "another one";""",
        """ => "a literal no one had";""",
        """ => "\uD83D" + "\uDE00\0x";""",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditsLiteralsReachTheRunningProgram(WasmTarget target) => Reloads(target, Literals);

    // The collector runs before every allocation, so it meets the literals a patch added at once.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditsLiteralsOutliveCollections(WasmTarget target) => ReloadsUnderGcStress(target, Literals);

    // A program whose other methods use what the edits of Edit then do, so that no edit needs anything new.
    private const string UsedSource = """
        using System;

        public static class EntryPoint
        {
            private static int s_count;

            private static int Twice(int value) => value * 2;

            private static void Bump(ref int value) => value += 5;

            private static int Sum(int[] values)
            {
                var sum = 0;
                foreach (var value in values) sum += value;
                return sum;
            }

            private static int Guarded(int[] values, int index)
            {
                try { return values[index]; }
                catch (IndexOutOfRangeException) { return -1; }
            }

            private static int Edit(int value) => value;

            public static int Run(int value)
            {
                s_count = value;
                var bumped = value;
                Bump(ref bumped);
                var values = new int[bumped];
                values[1] = Twice(value) + Guarded(values, 99);
                return Sum(values) * 1000 + Edit(value) * 10 + s_count + "a".PadRight(bumped).Length * 100000;
            }
        }
        """;

    // Calls, a static field, an argument's address, recursion.
    private static readonly string[] Uses =
    [
        " => value;",
        " => Twice(value) + 1;",
        " { s_count += Twice(value); return s_count; }",
        " { Bump(ref value); var other = value; Bump(ref other); return value * other; }",
        " => value > 50 ? value : Edit(Twice(value));",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayUseWhatTheProgramHas(WasmTarget target) => Reloads(target, Uses, UsedSource, "Edit(int value)");

    // Every allocation collects, so a caller that kept a root it did not publish around the edited method loses it.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditThatStartsToCollectKeepsItsCallersRoots(WasmTarget target) =>
        ReloadsUnderGcStress(target, Uses, UsedSource, "Edit(int value)");

    // Methods the program lacks: one, that one written again calling another, a local function, methods of the library that
    // nothing called, methods that call each other, one by reference that allocates, one whose caller alone is edited,
    // and none.
    private static readonly string[] Adds =
    [
        " => value;",
        " => Added(value) + 1;\n    private static int Added(int value) => value * 3;",
        " => Added(value) + 1;\n    private static int Added(int value) => Second(value) * 5;\n    private static int Second(int value) => value + s_count;",
        " { return Local(value) + Added(value); static int Local(int value) => value - 1; }\n    private static int Added(int value) => value * 7;",
        " => Math.Sign(value) + \"ab\".PadLeft(value + 2).Length;",
        " => Even(value) ? 2 : 3;\n    private static bool Even(int value) => value == 0 || Odd(value - 1);\n    private static bool Odd(int value) => value != 0 && Even(value - 1);",
        " { var kept = new int[4]; Grow(ref kept); return Sum(kept); }\n    private static void Grow(ref int[] values) { var grown = new int[values.Length + 1]; grown[4] = 6; values = grown; }",
        " { var kept = new int[4]; Grow(ref kept); Grow(ref kept); return Sum(kept) + kept.Length; }\n    private static void Grow(ref int[] values) { var grown = new int[values.Length + 1]; grown[4] = 6; values = grown; }",
        " => value + 2;",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayCallMethodsTheProgramLacks(WasmTarget target) => Reloads(target, Adds, UsedSource, "Edit(int value)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void MethodsAnEditAddsKeepTheirRoots(WasmTarget target) => ReloadsUnderGcStress(target, Adds, UsedSource, "Edit(int value)");

    // A method that nothing calls: changed beside an edit, changed alone, called with the code it got last, and changed again now that
    // it runs. Then it is taken away, comes back with other code, and is called with that.
    private static readonly string[] Uncalled =
    [
        " => value;\n    private static int Later(int value) => value * 2;",
        " => value + 1;\n    private static int Later(int value) => value * 3;",
        " => value + 1;\n    private static int Later(int value) => value * 5;",
        " => Later(value) + 1;\n    private static int Later(int value) => value * 5;",
        " => Later(value) + 1;\n    private static int Later(int value) => value * 7;",
        " => value + 4;",
        " => value + 5;\n    private static int Later(int value) => value * 11;",
        " => Later(value) + 6;\n    private static int Later(int value) => value * 13;",
    ];

    // One the running program never had a function for: added, taken away before its first call, and brought back by an undo.
    private static readonly string[] Undone =
    [
        " => value;\n    private static int Later(int value) => value * 2;",
        " => value + 1;",
        " => value + 1;\n    private static int Later(int value) => value * 2;",
        " => value + 2;",
        " => Later(value);\n    private static int Later(int value) => value * 2;",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, false)]
    public void AnEditMayChangeAMethodThatNothingCalls(WasmTarget target, bool stackTraces) =>
        Reloads(target, Uncalled, Starting(UsedSource, Uncalled), "Edit(int value)", stackTraces, unseen: 2);

    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, false)]
    public void AMethodThatNothingCalledMayComeBack(WasmTarget target, bool stackTraces) =>
        Reloads(target, Undone, Starting(UsedSource, Undone), "Edit(int value)", stackTraces, unseen: 2);

    // One edit adds the method, a whole compile does without it, and it comes back with other code. The project remembers its number, so
    // it comes back as a changed method. The type is what makes the compile between a whole one.
    private static readonly string[] Remembered =
    [
        " => value;",
        " => Later(value) + 1;\n    private static int Later(int value) => value * 2;",
        " => value + new Added().Number;\n    private sealed class Added { public int Number = 200; }",
        " => Later(value) + new Added().Number;\n    private static int Later(int value) => value * 3;\n    private sealed class Added { public int Number = 200; }",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AMethodThatAWholeCompileDidWithoutMayComeBack(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var compiles = CompileEdits(assets, target, Remembered, UsedSource, "Edit(int value)", stackTraces: false, fromLastCompile: false);

        Assert.Equal([true, false, true], compiles[1..].Select(static compile => compile.PatchedLastCompile));
        AssertPatchedAsFresh(assets, target, compiles, programs.Run(assets.Directory, target, compiles[0], [.. compiles[1..].Select(static compile => compile.Patch!)], 3));
    }

    private const string UncalledKindSource = """
        using System;
        using System.Threading.Tasks;

        public static class EntryPoint
        {
            private abstract class Shape { public virtual int Sides() => 1; public virtual int Corners() => 2; }

            private static readonly Shape s_shape = new Square();

            public static int Run(int value) => Edit(value) + s_shape.Sides();

            private static int Edit(int value) => value;
        }
        """;

    // An override whose base method nothing calls yet, a generic method, one with a lambda and one that awaits.
    private static string UncalledKinds(string edit, int added) => $$"""
         => {{edit}};
            private static T Pick<T>(T first, T last) => {{(added % 2 == 0 ? "first" : "last")}};
            private static int Total(int value) { Func<int, int> more = other => other + value + {{added}}; return more(1); }
            private static async Task<int> Load(int value) { await Task.Yield(); return value + {{added}}; }
            private static int Corners(Shape shape) => shape.Corners() + {{added}};
            private sealed class Square : Shape { public override int Sides() => 4; public override int Corners() => 100 * {{added}}; }
        """;

    private static readonly string[] ChangesUncalledKinds =
    [
        UncalledKinds("value", 1), UncalledKinds("value", 2), UncalledKinds("value + 1", 3), UncalledKinds("Pick(value, 7) + Corners(s_shape)", 3), UncalledKinds("Pick(value, 7) + Corners(s_shape)", 4),
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayChangeEveryKindOfMethodThatNothingCalls(WasmTarget target) =>
        Reloads(target, ChangesUncalledKinds, Starting(UncalledKindSource, ChangesUncalledKinds), "Edit(int value)", unseen: 1);

    // Methods that a caller could hold the answer of: text of a method and of a property, a number, what decides a branch, a struct, a
    // method that calls another such one, a reader of a constant, a property's getter and a lambda.
    private static string Answers(string title, int number, string shows, int left, int limit, int count, int step) => $$"""
         => Title().Length + Caption.Length * 3 + Number() + (Shows() ? 1000 : 2000) + Place().Left + Doubled() + Bound() + Count + Next(value);
            private static string Title() => "{{title}}";
            private static string Caption => "{{title}}, {{number}}";
            private static int Number() => {{number}};
            private static bool Shows() => {{shows}};
            private static Point Place() => new() { Left = {{left}} };
            private static int Doubled() => Number() * 2;
            private const int Limit = 40000;
            private static int Bound() => Limit + {{limit}};
            private static int Count => {{count}};
            private static int Next(int value) { Func<int, int> next = other => other + {{step}}; return next(value); }
            private struct Point { public int Left; }
        """;

    private static readonly string[] ChangesAnswers =
    [
        Answers("one", 10, "true", 100, 0, 5, 1), Answers("other", 10, "true", 100, 0, 5, 1), Answers("other", 20, "true", 100, 0, 5, 1),
        Answers("other", 20, "false", 100, 0, 5, 1), Answers("other", 20, "false", 300, 0, 5, 1), Answers("other", 20, "false", 300, 7, 5, 1),
        Answers("other", 20, "false", 300, 7, 9, 1), Answers("other", 20, "false", 300, 7, 9, 11), Answers("another one", 30, "true", 400, 8, 10, 12),
    ];

    // A caller calls the program's own method, whatever it answers, so the edit writes the method alone.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayChangeWhatAMethodAlwaysAnswers(WasmTarget target) =>
        Reloads(target, ChangesAnswers, Starting(UsedSource, ChangesAnswers), "Edit(int value)");

    private const string ExportedCallerSource = """
        public static class EntryPoint
        {
            private static int s_calls;

            public static int Run(int value) => (++s_calls + " " + Marker()).Length;

            private static string Marker() => "the first";
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayChangeTheTextThatAnExportedMethodShows(WasmTarget target) =>
        Reloads(target, [" => \"the first\";", " => \"the second\";", " => \"the second one\";"], ExportedCallerSource, "string Marker()", hasWorld: true);

    // The first is what an editor writes, and its caller has nothing to do after it.
    private static readonly string[] GivesCode =
    [
        """
         => Tried(value);
            private static int Tried(int value) { try { return Later(value) + 1; } catch (NotImplementedException) { return -1; } }
            private static int Later(int value) => throw new NotImplementedException();
        """,
        """
         => Tried(value);
            private static int Tried(int value) { try { return Later(value) + 1; } catch (NotImplementedException) { return -1; } }
            private static int Later(int value) => value * 2;
        """,
        """
         => Tried(value);
            private static int Tried(int value) { try { return Later(value) + 1; } catch (NotImplementedException) { return -1; } }
            private static int Later(int value) => value > 0 ? throw new NotImplementedException() : throw new InvalidOperationException();
        """,
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayGiveItsCodeToAMethodThatOnlyThrows(WasmTarget target) =>
        Reloads(target, GivesCode, Starting(UsedSource, GivesCode), "Edit(int value)");

    private const string ScannedSource = """
        using System;
        using System.Reflection;

        [Flags]
        public enum Options { One = 1 }

        public sealed class Reader<T>
        {
            private readonly Type _type = typeof(T);

            public bool Check() => _type.GetCustomAttribute<FlagsAttribute>(false) is not null;
        }

        public static class EntryPoint
        {
            private static int Edit(int value) => value;

            public static int Run(int value) => Edit(value) + (new Reader<Options>().Check() ? 1 : 2);
        }
        """;

    // To know what a read-only field of type Type holds, the compile reads all code of the assembly, so what it found may hang on the method
    // that nothing calls.
    [Fact]
    public void AnEditOfAMethodThatACallerWasCompiledWithTakesAWholeCompile()
    {
        using var assets = TestAssets.Create();

        var compiles = CompileEdits(assets, WasmTarget.Wasm32, Undone[..1].Append(Uncalled[1]).ToArray(), Starting(ScannedSource, Undone), "Edit(int value)",
            stackTraces: false, fromLastCompile: false);

        Assert.False(compiles[1].PatchedLastCompile);
    }

    // Instantiations the last full compile did not have, over a number and a reference: of a new method, of two that call each
    // other, one called by ref where a reference is live, and the first one again.
    private static readonly string[] Instantiates =
    [
        " => value;",
        " => Last(value, 4);\n    private static T Last<T>(T first, T last) => last;",
        " => Last(new int[value], new int[5]).Length + Last(1, value);\n    private static T Last<T>(T first, T last) => last;",
        " => Other(new int[value + 1], new int[6]).Length + Other(1, value);\n    private static T Last<T>(T first, T last) => last;\n    private static T Other<T>(T first, T last) => Last(last, first);",
        " { var kept = new int[value + 2]; var made = new int[3]; Swap(ref kept, ref made); return kept.Length * 10 + made.Length + Sum(new int[2]); }\n    private static void Swap<T>(ref T first, ref T last) => (first, last) = (last, first);",
        " => Last(value, 9);\n    private static T Last<T>(T first, T last) => last;",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayInstantiateMethods(WasmTarget target) => Reloads(target, Instantiates, UsedSource, "Edit(int value)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void InstantiationsAnEditAddsKeepTheirRoots(WasmTarget target) =>
        ReloadsUnderGcStress(target, Instantiates, UsedSource, "Edit(int value)");

    private const string GenericSource = """
        public static class EntryPoint
        {
            private sealed class Shelf<T>
            {
                private readonly T[] _items = new T[4];

                public int Put(T item, int at) { _items[at] = item; return at; }

                public T At(int index) => _items[index];
            }

            private static T[] Pair<T>(T first, T last) => new[] { first, last };

            public static int Run(int value)
            {
                var numbers = new Shelf<int>();
                var rows = new Shelf<int[]>();
                var put = numbers.Put(value, 1) + rows.Put(new int[value], 2) * 10;
                return put * 1000 + numbers.At(3) * 100 + (rows.At(3)?.Length ?? 9) * 10 + Pair(rows, rows).Length + Pair(value, value)[0];
            }
        }
        """;

    // A method of a generic type, for each type the program makes: it changes, calls a new method of its type, both change,
    // and it goes back.
    private static readonly string[] Shelves =
    [
        " { _items[at] = item; return at; }",
        " { _items[3] = item; return at + 1; }",
        " { Fill(at, item); return at + 2; }\n        private void Fill(int from, T item) { for (var index = from; index < _items.Length; index++) _items[index] = item; }",
        " { Fill(at, item); return at + 3; }\n        private void Fill(int from, T item) { var kept = new T[from + 3]; kept[from] = item; _items[3] = kept[from]; }",
        " { _items[at] = item; return at; }",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayChangeAMethodOfAGenericType(WasmTarget target) => Reloads(target, Shelves, GenericSource, "Put(T item, int at)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AMethodOfAGenericTypeKeepsItsRootsAfterAnEdit(WasmTarget target) =>
        ReloadsUnderGcStress(target, Shelves, GenericSource, "Put(T item, int at)");

    // Handlers the last full compile did not have: a method's first, another type's, two of one, one in a method of its own,
    // and a cleanup.
    private static readonly string[] Handles =
    [
        " => value;",
        " { try { return values[value + 40]; } catch (IndexOutOfRangeException) { return 7; } }",
        " { try { return values[value + 40] / (value - 3); } catch (DivideByZeroException) { return 1; } catch (IndexOutOfRangeException) { return 8; } }",
        " { try { return Thrown(value); } catch (InvalidOperationException) { return 9; } }\n    private static int Thrown(int value) { try { return value / (value - 3); } catch (DivideByZeroException) { throw new InvalidOperationException(); } }",
        " { try { value += values[value + 40]; } catch (IndexOutOfRangeException) { value++; } finally { value *= 2; } return value; }",
        " { try { return values[value + 40]; } catch (IndexOutOfRangeException) { return 10; } }",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayHandleExceptions(WasmTarget target) => Reloads(target, Handles, HandledSource, "Edit(int[] values, int value)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void HandlersAnEditAddsKeepTheirRoots(WasmTarget target) =>
        ReloadsUnderGcStress(target, Handles, HandledSource, "Edit(int[] values, int value)");

    private const string HandledSource = """
        using System;

        public static class EntryPoint
        {
            private static int Caught(int value)
            {
                try
                {
                    if (value > 5) throw new InvalidOperationException();
                    return 6 / value;
                }
                catch (DivideByZeroException) { return 2; }
                catch (IndexOutOfRangeException) { return 3; }
                catch (InvalidOperationException) { return 4; }
            }

            private static int Edit(int[] values, int value) => value;

            public static int Run(int value)
            {
                var values = new int[value];
                return Edit(values, value) * 1000 + Caught(0) + Caught(9) * 10 + values.Length;
            }
        }
        """;

    // Every method's stack trace says where it threw: the edited method, one above it and two below it, one of them generic.
    private const string TracedSource = """
        using System;

        public static class EntryPoint
        {
            // A trace names an instantiation by its token, 0x and eight digits, which a clean build may number otherwise.
            private static int Weight(string text)
            {
                var sum = 0;
                for (var index = 0; index < text.Length; index++)
                {
                    sum = sum * 31 + text[index];
                    if (text[index] == 'x') index += 8;
                }
                return sum;
            }

            private static int Above(int value)
            {
                if (value > 0) throw new InvalidOperationException();
                return value;
            }

            private static int Edit(int value) => value > 0 ? throw new InvalidOperationException() : value;

            private static int Below(int value)
            {
                value++;
                if (value > 0) throw new InvalidOperationException();
                return value;
            }

            private static T Below<T>(T value)
            {
                Below(3);
                return value;
            }

            private static int Trace(int method)
            {
                try { return method == 0 ? Above(1) : method == 1 ? Edit(1) : method == 2 ? Below(1) : Below<int>(1); }
                catch (InvalidOperationException error) { return Weight(error.StackTrace!); }
            }

            public static int Run(int value) => Trace(0) * 7 + Trace(1) * 5 + Trace(2) * 3 + Trace(3);
        }
        """;

    // A line added, two more, one of them hidden from the debugger, none but moved ones, lines removed, and all in one.
    private static readonly string[] Throws =
    [
        " => value > 0 ? throw new InvalidOperationException() : value;",
        "\n    {\n        if (value > 0) throw new InvalidOperationException();\n        return value;\n    }",
        "\n    {\n        value++;\n        if (value > 0)\n            throw new InvalidOperationException();\n#line hidden\n        value++;\n#line default\n        return value;\n    }",
        "\n\n    // Moved.\n    {\n        value++;\n        if (value > 0)\n            throw new InvalidOperationException();\n#line hidden\n        value++;\n#line default\n        return value;\n    }",
        "\n    {\n        if (value > 0) throw new InvalidOperationException();\n        return value;\n    }",
        " { value++; if (value > 0) throw new InvalidOperationException(); return value; }",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void StackTracesNameTheLinesAnEditMovedAndAdded(WasmTarget target) =>
        Reloads(target, Throws, TracedSource, "Edit(int value)", stackTraces: true);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void StackTracesAnEditMovedOutliveCollections(WasmTarget target) =>
        ReloadsUnderGcStress(target, Throws, TracedSource, "Edit(int value)", stackTraces: true);

    // A method that throws added below the edited one, then moved with it, then written again.
    private static readonly string[] AddedThrows =
    [
        " => value > 0 ? throw new InvalidOperationException() : value;",
        " => Added(value);\n    private static int Added(int value) => value > 0 ? throw new InvalidOperationException() : value;",
        "\n    {\n        value++;\n        return Added(value);\n    }\n    private static int Added(int value) => value > 0 ? throw new InvalidOperationException() : value;",
        " => Added(value);\n    private static int Added(int value)\n    {\n        value++;\n        if (value > 0) throw new InvalidOperationException();\n        return value;\n    }",
        " => Added(value) + Added(0) / 2;\n    private static T Added<T>(T value) where T : IComparable<T> => throw new InvalidOperationException();",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void StackTracesNameTheMethodsAnEditAdded(WasmTarget target) =>
        Reloads(target, AddedThrows, TracedSource, "Edit(int value)", stackTraces: true);

    // The last full compile allocates a Circle but gives none to the calls in Measure and Text, whose overrides no receiver
    // reaches then: Area, the generic Pick and object's ToString.
    private const string DispatchedSource = """
        using System;

        public abstract class Shape
        {
            public abstract int Area();
            public virtual T Pick<T>(T first, T second) => first;
        }

        public sealed class Square : Shape
        {
            public override int Area() => 9;
        }

        public sealed class Circle : Shape
        {
            public override int Area() => 28;
            public override T Pick<T>(T first, T second) => second;
            public override string ToString() => "circle";
        }

        public static class EntryPoint
        {
            private static Shape s_last = null!;

            private static int Measure(Shape shape) => shape.Area() * 10 + shape.Pick(1, 2);

            private static int Text(object value) => value.ToString()!.Length;

            private static int Edit(int value) => value;

            public static int Run(int value)
            {
                if (new Circle() is null) return 0;
                // The running program keeps what an earlier edit left here, and a new start has nothing.
                s_last = value > 1000 ? new Square() : null!;
                return Measure(new Square()) + Text(value) * 1000 + Edit(value) * 10000 + (s_last is null ? 0 : 1);
            }
        }
        """;

    private static readonly string[] Hands =
    [
        " => value;",
        " => Measure(new Circle());",
        " { s_last = new Circle(); return Text(s_last); }",
        " => Measure(value > 2 ? new Square() : new Circle()) + Text(new Circle());",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayHandAnObjectToCallsThatNeverSawItsType(WasmTarget target) =>
        Reloads(target, Hands, DispatchedSource, "Edit(int value)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ObjectsAnEditHandsOnOutliveCollections(WasmTarget target) =>
        ReloadsUnderGcStress(target, Hands, DispatchedSource, "Edit(int value)");

    // The last full compile calls Area alone through a Shape, and Corners only on a Square.
    private const string NewDispatchSource = """
        public interface INamed
        {
            string Name(string prefix);
        }

        public abstract class Shape : INamed
        {
            public abstract int Area();
            public virtual int Sides() => 1;
            public virtual int Corners() => 2;
            public virtual T Pick<T>(T first, T second) => first;
            public virtual string Name(string prefix) => prefix + "shape";
        }

        public sealed class Square : Shape
        {
            public override int Area() => 9;
            public override int Sides() => 4;
            public override int Corners() => 5;
        }

        public sealed class Circle : Shape
        {
            public override int Area() => 28;
            public override int Corners() => 6;
            public override T Pick<T>(T first, T second) => second;
            public override string Name(string prefix) => prefix + "circle";
        }

        public static class EntryPoint
        {
            private static Shape Make(int value) => value > 2 ? new Circle() : new Square();

            private static INamed Named(int value) => Make(value);

            private static int Edit(int value) => value;

            public static int Run(int value) => Make(value).Area() + Named(value).ToString()!.Length + new Square().Corners() + Edit(value) * 1000;
        }
        """;

    // Each body calls virtually what nothing did, or what was called only on some receivers, and keeps what earlier edits added.
    private static readonly string[] NewDispatches =
    [
        " => value;",
        " => Make(value).Sides() + Make(1).Sides() * 10;",
        " => Make(value).Corners() + Make(1).Corners() * 10;",
        " => Named(value).Name(\"a\").Length + Named(1).Name(\"b\").Length * 10;",
        " => Make(value).Pick(\"a\", \"bcd\").Length + Make(1).Pick(2, 3) * 10 + Make(1).Sides();",
        " => Make(value).Area() + Make(1).Corners();",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayCallVirtuallyWhatNothingDid(WasmTarget target) =>
        Reloads(target, NewDispatches, NewDispatchSource, "Edit(int value)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void VirtualCallsAnEditAddsKeepTheirRoots(WasmTarget target) =>
        ReloadsUnderGcStress(target, NewDispatches, NewDispatchSource, "Edit(int value)");

    // The program the last edit runs in may still have closures, of a type its source no longer has.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayTakeTheLastClosureAway(WasmTarget target)
    {
        string[] bodies = [" => value;", " { var more = value + 1; Func<int, int> add = x => x + more; return add(value); }", " => value + 9;"];
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();

        var compiles = bodies.Select(body => Compile(assets, memory, target, Edited(ClosureSource, "Edit(int value)", bodies, body))).ToArray();

        Assert.NotNull(compiles[1].Module.Patch);
        Assert.True(compiles[^1].Module.PatchedLastCompile, compiles[^1].Report);
        Assert.Equal([3, 7, 12], compiles.Select(compile => Execute(assets, target, compile.Module)));
    }

    // What an ordinary compile adds to the running program: closures, a lambda its class caches, the data of an array, types of the
    // library with and without a reference, a static field, a class behind an interface, a type the program has that gains one,
    // text it formats, exception filters where it had none and others in their place, and a class with a finalizer whose objects
    // are copied and held weakly; then an edit the last compile serves alone.
    private static readonly string[] Ordinary =
    [
        " => value;",
        " { var more = value + 1; Func<int, int> add = x => x + more; return add(value); }",
        " { Func<int, int> twice = x => x * 2; return twice(value) + 2; }",
        " { int[] values = [value, 4, 5, 6, 7]; return values[value] + 40; }",
        " => Math.Clamp(value, 50, 90);",
        " { var list = new List<int> { value, 8 }; list.Add(3); return list.Count * 100 + list[1]; }",
        " { var names = new Dictionary<string, int> { [\"one\"] = value }; names[\"two\"] = 60; return names[\"one\"] + names[\"two\"]; }",
        " { s_added += value; s_names ??= new string[value]; return s_added * 100 + s_names.Length; }\n    private static int s_added;\n    private static string[] s_names;",
        " { IShape shape = value > 2 ? new Square(value) : new Dot(); return shape.Area() + 500; }" + Shapes,
        " { object kept = s_kept.ToString(); return (kept is IEnumerable<char> ? 600 : 601) + $\"{value}, {kept}\".Length; }" + Shapes,
        " { try { return Thrown(value); } catch (InvalidOperationException error) when (error.Message.Length == value) { return 700; } }" + Thrown + Shapes,
        " { try { return Thrown(value); } catch (Exception error) when (error.Message.Length > value) { return 1; } catch (Exception error) when (error.Message == \"two\") { return 800; } }" + Thrown + Shapes,
        " => new Held(value).Copied().Side + 900;" + Last,
        " => value + 1000;" + Last,
    ];

    private const string Thrown = "\n    private static int Thrown(int value) => value > 2 ? throw new InvalidOperationException(\"two\") : value;";

    private const string Last = Shapes + "\n    private sealed class Held(int side) { private static int s_done; public int Side => side; public Held Copied() => new WeakReference<Held>(this).TryGetTarget(out var held) ? (Held)held.MemberwiseClone() : null; ~Held() => s_done++; }";

    // A program whose edit takes a class away starts again, so the edits after the one that adds these keep them.
    private const string Shapes = "\n    private interface IShape { int Area(); }\n    private sealed class Square(int side) : IShape { public int Area() => side * side; }\n    private sealed class Dot : IShape { public int Area() => 1; }";

    private const string OrdinarySource = """
        using System;
        using System.Collections.Generic;

        public static class EntryPoint
        {
            private sealed class Kept { public override string ToString() => "kept"; }

            private static readonly Kept s_kept = new();

            private static int Edit(int value) => value;

            public static int Run(int value) => Edit(value) * 10 + s_kept.ToString().Length;
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnOrdinaryEditReachesTheRunningProgram(WasmTarget target) =>
        Reloads(target, Ordinary, OrdinarySource, "Edit(int value)", fromLastCompile: false);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void WhatAnOrdinaryEditAddsOutlivesCollections(WasmTarget target) =>
        ReloadsUnderGcStress(target, Ordinary, OrdinarySource, "Edit(int value)", fromLastCompile: false);

    // Static fields without a value, each served from the last compile: numbers and references, of the class edited and of one
    // that has no static constructor, a struct of the program that holds a reference, one an earlier edit added and one it took away, a
    // constant, one of a thread, and one written through a reference.
    private static readonly string[] StaticFields =
    [
        " => value + Plain.Read();" + PlainClass(""),
        " { s_added = value; Plain.Total = 40; return Plain.Total + s_added + Limit; }\n    private static int s_added;\n    private const int Limit = 100;" + PlainClass("public static int Total;"),
        " { s_names = Names(value); Plain.Kept = Names(5); Names(9); return s_names[1].Length * 10 + Plain.Kept[2].Length + Plain.Read() + 200; }\n    private static string[] s_names;" +
            "\n    private static int s_added;\n    private const int Limit = 100;" + PlainClass("public static int Total; public static string[] Kept;"),
        " { s_added = value; Plain.Pair = (Names(value)[2], 7L); Names(8); return Plain.Pair.Text.Length + (int)Plain.Pair.Size + s_added + 300; }\n    private static int s_added;" +
            PlainClass("public static (string Text, long Size) Pair;") ,
        " { s_names = Names(6); Names(7); Write(ref Plain.Text); return s_names[2].Length * 10 + Plain.Text.Length + 400; }\n    private static string[] s_names;" +
            PlainClass("[ThreadStatic] public static string Text;"),
        " => value + Plain.Read() + 500;" + PlainClass("[ThreadStatic] public static string Text;"),
    ];

    private static string PlainClass(string fields) => $"\n    private static class Plain {{ {fields} public static int Read() {{ var pair = (Text: \"a\", Size: 1L); return pair.Text.Length * (int)pair.Size; }} }}" +
        "\n    private static string[] Names(int value) => [value.ToString(), value + \"ab\", value + \"abc\"];" +
        "\n    private static void Write(ref string text) { text = Names(4)[1]; Names(3); }";

    private static readonly string StaticFieldSource = OrdinarySource.Replace("Edit(int value) => value;", "Edit(int value)" + StaticFields[0], StringComparison.Ordinal);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheLastCompileServesAnEditThatAddsAStaticField(WasmTarget target) => Reloads(target, StaticFields, StaticFieldSource, "Edit(int value)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void WhatStaticFieldsAnEditAddsHoldOutlivesCollections(WasmTarget target) =>
        ReloadsUnderGcStress(target, StaticFields, StaticFieldSource, "Edit(int value)");

    // Lambdas that capture nothing, in a class that has one already, each served from the last compile: beside the ones the class
    // has, one whose delegate the program keeps and calls after the edit that takes the lambda away, one that takes a struct with
    // a reference, a method of the program's own made a delegate of for the first time, and several in one delegate.
    private static readonly string[] Lambdas =
    [
        " { Func<int, int> add = x => x + 1; Func<string, (int, string), string> join = (x, y) => x + y.Item2; add += x => x + 2;" +
            " return add(value) + join(\"a\", (1, \"bc\")).Length; }" + Scale(7),
        " { Func<int, int> add = x => x + 1, twice = x => x * 2; s_delegate = twice; return add(value) * 10 + twice(value) + 100; }" + Scale(7),
        " { Func<int, int> thrice = x => Names(x)[1].Length * 3; return (s_delegate == null ? value * 2 : s_delegate(value)) * 10 + thrice(value) + 200; }" + Scale(7),
        " { Func<string, (int, string), string> pair = (x, y) => { var names = Names(y.Item1); Names(7); return string.Concat(x, names[2], y.Item2); };" +
            " return pair(value.ToString(), (value, \"text\")).Length + 300; }" + Scale(7),
        " { s_delegate = s_scale.By; Func<int, int> all = x => x + 1; all += s_scale.By; all += x => Names(x)[2].Length; return all(value) * 10 + s_delegate(value) + 400; }" + Scale(7),
        " => (s_delegate == null ? value * 7 : s_delegate(value)) + 500;" + Scale(7),
    ];

    private static string Scale(int factor) => "\n    private sealed class Scale { public int By(int value) => value * " + factor + "; }";

    private static readonly string LambdaSource = OrdinarySource.Replace("Edit(int value) => value;", "Edit(int value)" + Lambdas[0] + """

            private static readonly Scale s_scale = new();
            private static Func<int, int> s_delegate;
            private static string[] Names(int value) => [value.ToString(), value + "ab", value + "abc"];
        """, StringComparison.Ordinal).Replace("Edit(value) * 10", "(Edit(value) + (value < 0 ? s_scale.By(1) + Names(1).Length : 0)) * 10", StringComparison.Ordinal);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheLastCompileServesAnEditThatAddsALambda(WasmTarget target) => Reloads(target, Lambdas, LambdaSource, "Edit(int value)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void WhatLambdasAnEditAddsMakeOutlivesCollections(WasmTarget target) =>
        ReloadsUnderGcStress(target, Lambdas, LambdaSource, "Edit(int value)");

    // Only a delegate an earlier edit made still reaches the method the last one changes, which adds a type, so that an ordinary
    // compile serves it.
    private static readonly string[] KeptTargets =
    [
        Lambdas[0],
        " { s_delegate = s_scale.By; return s_delegate(value) + 100; }" + Scale(7),
        " => (s_delegate == null ? value * 9 : s_delegate(value)) + new Added().Number;" + Scale(9) + "\n    private sealed class Added { public int Number = 200; }",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AMethodAnEarlierEditMadeADelegateOfIsEdited(WasmTarget target) => Reloads(target, KeptTargets,
        LambdaSource.Replace("s_scale.By(1) + ", "", StringComparison.Ordinal), "Edit(int value)", fromLastCompile: false);

    // One edit adds a lambda and the next takes it away, while the program still has its delegate. The type makes that a whole compile.
    private static readonly string[] LostLambda =
    [
        Lambdas[0],
        " { s_delegate = x => x * 9; return s_delegate(value) + 100; }" + Scale(7),
        " => (s_delegate == null ? value * 9 : s_delegate(value)) + new Added().Number;" + Scale(7) + "\n    private sealed class Added { public int Number = 200; }",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ALambdaAnEarlierEditAddedMayGo(WasmTarget target) => Reloads(target, LostLambda, LambdaSource, "Edit(int value)", fromLastCompile: false);

    private static readonly string[] ReturningLambda =
    [
        Lambdas[0],
        " { s_delegate = x => x * 9; return s_delegate(value) + 100; }" + Scale(7),
        " => (s_delegate == null ? value * 9 : s_delegate(value)) + 200;" + Scale(7),
        " { s_delegate = x => x * 11; return s_delegate(value) + 300; }" + Scale(7),
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ALambdaThatAnEditTookAwayMayComeBack(WasmTarget target) => Reloads(target, ReturningLambda, LambdaSource, "Edit(int value)");

    // Expressions of delegate types the program did not have. A compiled expression's delegate holds the table slot of the method
    // it calls, and the running program has that method in another place than a build of the edited source alone.
    private static readonly string[] Expressions =
    [
        " { Expression<Func<int, int>> add = x => x + 1; return add.Compile()(value); }",
        " { Expression<Func<int, long, long>> times = (x, y) => x * y; return (int)times.Compile()(value, 5L) + 100; }",
        " { Expression<Func<int, int>> add = x => x + 2; Expression<Func<long, long>> thrice = x => x * 3; return (int)thrice.Compile()(value) * 1000 + add.Compile()(value); }",
        " { Expression<Func<int, long, int, long>> all = (x, y, z) => x + y * z; return (int)all.Compile()(value, 7L, 9) + 2000; }",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayCompileAnExpressionOfANewType(WasmTarget target) => Reloads(target, Expressions, ExpressionSource, "Edit(int value)",
        fromLastCompile: false, hasWorld: true);

    private static readonly string ExpressionSource = OrdinarySource.Replace("using System;", "using System;\nusing System.Linq.Expressions;", StringComparison.Ordinal)
        .Replace("Edit(int value) => value;", "Edit(int value)" + Expressions[0], StringComparison.Ordinal);

    // Fields added to a class of which the program keeps an object: an array and a struct that holds a reference, set in the old
    // object and read from it and from new ones, and written through a reference that outlives its object.
    private static readonly string[] Grown =
    [
        Grows("=> s_item.First + value;", ""),
        Grows("{ s_item.Names = Names(value); return s_item.Names[2].Length + new Item().Names[1].Length * 10 + 100; }", NamesField),
        Grows("{ s_item.Part.Text = Names(value)[2]; Names(value); return s_item.Part.Text.Length + Write(ref new Item().Part) * 10 + 200; }", NamesField + PartField),
        Grows("{ s_item.Names ??= Names(value); s_item.Part.Size += 7; s_item.Part.Size %= 7; return s_item.Names[0].Length + (int)s_item.Part.Size + 300; }", PartField + NamesField),
    ];

    private const string NamesField = " public string[] Names = Names(5);";
    private const string PartField = " public (string Text, long Size) Part;";

    private static string Grows(string edit, string fields) => $" {edit}\n    private sealed class Item {{ public int First = 2;{fields} }}\n    private static readonly Item s_item = new();" +
        "\n    private static string[] Names(int value) => [value.ToString(), value + \"ab\", value + \"abc\"];" +
        "\n    private static int Write(ref (string Text, long Size) part) { part.Text = Names(6)[1]; Names(7); return part.Text.Length; }";

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void FieldsAnEditAddsToObjectsOutliveCollections(WasmTarget target) =>
        ReloadsUnderGcStress(target, Grown, OrdinarySource.Replace("Edit(int value) => value;", "Edit(int value)" + Grown[0], StringComparison.Ordinal), "Edit(int value)", fromLastCompile: false);

    // Edits after which the program no longer makes objects of a class with a finalizer, and then does again, and which make the
    // first object of a class that was only named, and name one whose Type object the program asked an instance for. One moves
    // the lines of the methods below it, whose new names lie where the next one's data goes.
    private static readonly string[] Returning =
    [
        " => value;" + Returns,
        " => new Held(value).Side + typeof(Named).Name.Length * 10;" + Returns,
        " => value + 200;" + Returns,
        "\n    {\n        Func<int, int> add = x => x + 300;\n        return add(value);\n    }" + Returns,
        " => new Held(value).Side + new Named(value).Side + 400;" + Returns,
        " { object held = new Held(value); return held.GetType() == typeof(Held) && s_kind.GetType() == typeof(Kind) ? 500 : 501; }" + Returns,
        " => $\"{value} {new Held(value).Side}\".Length + 600;" + Returns,
        " => value + 700;" + Returns,
        " => $\"{value} {new Held(value).Side}\".Length + 800;" + Returns,
    ];

    private const string Returns = "\n    private sealed class Held(int side) { private static int s_done; public int Side => side; ~Held() => s_done++; }\n    private sealed class Named(int side) { private readonly string _text = side.ToString(); public int Side => _text.Length; }";

    private const string ReturningSource = $$"""
        using System;

        public static class EntryPoint
        {
            private sealed class Kind;

            private static readonly object s_kind = new Kind();

            private static int Edit(int value) => value;{{Returns}}

            public static int Run(int value) => Edit(value) * 10 + s_kind.GetType().Name.Length;
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EveryBuildTakesTheEditsAfterIt(WasmTarget target) =>
        ReloadsUnderGcStress(target, Returning, ReturningSource, "Edit(int value)", stackTraces: true, fromLastCompile: false);

    // Edits after which the program no longer makes objects of a class that inherits its finalizer, and then does again.
    private static readonly string[] Inherited =
    [
        " => new Held(value).Side;" + Inherits,
        " => value + 100;" + Inherits,
        " { Func<int, int> add = x => x + 200; return add(value); }" + Inherits,
        " => new Held(value).Side + 300;" + Inherits,
    ];

    private const string Inherits = "\n    private class Watched { private static int s_done; ~Watched() => s_done++; }\n    private sealed class Held(int side) : Watched { public int Side => side; }";

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayDropTheLastObjectOfAClassThatInheritsItsFinalizer(WasmTarget target) =>
        ReloadsUnderGcStress(target, Inherited, ClosureSource.Replace("Edit(int value) => value;", "Edit(int value)" + Inherited[0], StringComparison.Ordinal), "Edit(int value)", fromLastCompile: false);

    // The running program made its only object before the first edit, which is the one that loses it. Nothing makes one any more.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnInheritedFinalizerRunsForAnObjectMadeBeforeTheEdit(WasmTarget target)
    {
        string[] bodies =
        [
            " { s_held = new Held(value + 4); return s_done; }",
            " { s_held = null; GC.Collect(); GC.WaitForPendingFinalizers(); return s_done + 100; }",
            " => s_done + 200;",
        ];
        const string Source = """
            using System;

            public static class EntryPoint
            {
                private static int s_done;
                private static Held s_held;

                private class Watched(int weight) { ~Watched() => s_done += weight; }
                private sealed class Held(int weight) : Watched(weight);

                private static int Edit(int value) { s_held = new Held(value + 4); return s_done; }

                public static int Run(int value) => Edit(value);
            }
            """;
        using var assets = TestAssets.Create();
        var compiles = CompileEdits(assets, target, bodies, Source, "Edit(int value)", stackTraces: false, fromLastCompile: false);

        Assert.Equal([0, 107, 207], programs.Run(assets.Directory, target, compiles[0],
            [.. compiles[1..].Select(compile => compile.Patch!)], 3));
    }

    // The app has an array of Told<Mode> and the library makes one. An assembly's own reference to its enum says how the enum is stored
    // and another's does not: the first compile meets the app's reference first and an edit the library's. The fields are where they were.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayMeetAnEqualTypeFromAnotherAssembly(WasmTarget target)
    {
        const string Library = """
            namespace Library;

            public enum Mode { Once, Always }

            public class Told<T>(T from, T to) { public T From { get; } = from; public T To { get; } = to; }

            public static class Teller
            {
                public static Told<Mode> Make(int value) => new(value > 0 ? Mode.Always : Mode.Once, Mode.Always);
            }
            """;
        const string Source = """
            using Library;

            public static class EntryPoint
            {
                private static int Edit(int value) => value;

                public static int Run(int value)
                {
                    var told = new Told<Mode>[1];
                    told[0] = Teller.Make(value);
                    return Edit(value) + (int)told[0].From * 10 + (int)told[0].To;
                }
            }
            """;
        string[] bodies =
        [
            " => value;",
            " => new Added(value).Sum();\n    private sealed class Added(int value) { public int Sum() => value + 100; }",
            " => new Added(value).Sum() + new Other().Sum();\n    private sealed class Added(int value) { public int Sum() => value + 100; }\n    private sealed class Other { public int Sum() => 100; }",
        ];
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("Library", Library);
        var memory = new UnitStoreMemory();
        var compiles = bodies.Select(body => CompileProgram(assets.CompileSourceWithPortablePdb(Program, Edited(Source, "Edit(int value)", bodies, body), references: library),
            assets, memory, target, references: [library])).ToArray();

        Assert.All(compiles[1..], compile => Assert.True(compile.Module.Patch is not null, compile.Report));
        Assert.Equal([1, 101, 201], programs.Run(assets.Directory, target, compiles[0].Module,
            [.. compiles[1..].Select(compile => compile.Module.Patch!)], 0));
    }

    private const string ClosureSource = """
        using System;

        public static class EntryPoint
        {
            private static int Edit(int value) => value;

            public static int Run(int value) => Edit(value);
        }
        """;

    // Calls into native code: with other arguments, twice, from a method nothing called native code in, and from none.
    private static readonly string[] Calls =
    [
        " => Absolute(-value);",
        " => Absolute(-value - 4) * 2;",
        " => Absolute(-value) + Absolute(value - 9);",
        " => Beside(value) + 1;\n    private static int Beside(int value) => Absolute(-7 * value);",
        " => value * 50;",
        " => Absolute(value - 80);",
    ];

    // The comparison native code calls back: the other order, one that allocates, and one that calls native code itself.
    private static readonly string[] CalledBack =
    [
        " => (*a).CompareTo(*b);",
        " => (*b).CompareTo(*a);",
        " { var pair = new[] { *a & 3, *b & 3 }; return pair[0] != pair[1] ? pair[0] - pair[1] : (*a).CompareTo(*b); }",
        " => Absolute(*a - 20) - Absolute(*b - 20);",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayChangeCallsIntoNativeCode(WasmTarget target) => ReloadsNative(target, Calls, "Edit(int value)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayChangeWhatNativeCodeCalls(WasmTarget target) => ReloadsNative(target, CalledBack, "Order(int* a, int* b)");

    // The C library's functions, which the native runtime the program is linked with has.
    private const string NativeSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public static unsafe class EntryPoint
        {
            [DllImport("libc", EntryPoint = "abs", CallingConvention = CallingConvention.Cdecl)]
            private static extern int Absolute(int value);

            [DllImport("libc", EntryPoint = "qsort", CallingConvention = CallingConvention.Cdecl)]
            private static extern void Sort(int* items, nuint count, nuint size, delegate* unmanaged[Cdecl]<int*, int*, int> order);

            [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
            private static int Order(int* a, int* b) => (*a).CompareTo(*b);

            private static int Edit(int value) => Absolute(-value);

            public static int Run(int value)
            {
                int[] items = [31, 4, 15, 9, 26, 5];
                fixed (int* first = items) Sort(first, (nuint)items.Length, sizeof(int), &Order);
                var hash = Edit(value);
                foreach (var item in items) hash = unchecked(hash * 31 + item);
                return hash;
            }
        }
        """;

    // The runtime reads the environment as it is readied, for native code that may ask for it.
    private const string EnvironmentSource = """
        using System.Runtime.InteropServices;

        public static class EntryPoint
        {
            [DllImport("libc", EntryPoint = "getenv", CallingConvention = CallingConvention.Cdecl)]
            private static extern nint Variable([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

            private static int Edit(int value) => value;

            public static int Run(int value) => Edit(value) * 10 + (Variable("NETWASM_NEVER_SET") == 0 ? 1 : 0);
        }
        """;

    // Counts what the handlers were told of. Each runs once an edit, one that fails is reported and keeps none from its turn, and
    // every type may have changed.
    private const string HandlerSource = """
        using System;
        using System.IO;
        using System.Reflection.Metadata;

        [assembly: MetadataUpdateHandler(typeof(Views))]
        [assembly: MetadataUpdateHandler(typeof(EntryPoint.Screen))]

        internal static class Views
        {
            internal static int Cleared;
            private static void ClearCache(Type[] types) => Cleared += types is null ? 1 : 1000;
            private static void UpdateApplication(Type[] types) => throw new NotSupportedException("no views");
        }

        public static class EntryPoint
        {
            internal static class Screen
            {
                internal static int Drawn;
                public static void UpdateApplication(Type[] types) => Drawn = Draw(3) + Views.Cleared * 100;
            }

            private static int Draw(int value) => value;

            private static readonly StringWriter s_errors = new();

            public static int Run(int value)
            {
                Console.SetError(s_errors);
                return Screen.Drawn + (s_errors.ToString().Contains("no views") ? 10000 : 0);
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheProgramsUpdateHandlersRunAfterEachEdit(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        string[] bodies = [" => value;", " => value * 2;", " => new int[value * 3].Length;"];
        var compiles = bodies.Select(body => CompileProgram(
            assets.CompileSourceWithPortablePdb(Program, Edited(HandlerSource, "Draw(int value)", bodies, body)), assets, memory, target, hasWorld: true)).ToArray();
        Assert.All(compiles[1..], compile => Assert.True(compile.Module.Patch is not null, compile.Report));

        Assert.Equal([0, 10106, 10209], programs.Run(assets.Directory, target, compiles[0].Module,
            [.. compiles[1..].Select(compile => compile.Module.Patch!)], 3));
    }

    // The program refers to a library only while its code uses it, as with a LINQ query. The build still passes the library
    // after its last use, as the running program holds its objects.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayBeTheFirstOrTheLastToUseALibrary(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSourceWithPortablePdb("Library", """
            using System.Collections.Generic;
            public static class Tally
            {
                private static readonly List<object> s_seen = new() { "first" };
                public static int Add<T>(T value) { s_seen.Add(value); return s_seen.Count * 100 + s_seen[^1].ToString().Length; }
            }
            """);
        var memory = new UnitStoreMemory();
        string[] bodies = [" => value;", " => Tally.Add(value * 1000);", " => Tally.Add(\"text\") + Tally.Add(value);",
            " => value + 1;", " => Tally.Add(value);"];
        var compiles = bodies.Select((body, edit) => CompileProgram(
            assets.CompileSourceWithPortablePdb(Program, Edited(OrdinarySource, "Edit(int value)", Ordinary, body), references: [library]),
            assets, memory, target, references: edit != 0 ? [library] : [])).ToArray();
        Assert.All(compiles[1..], compile => Assert.True(compile.Module.Patch is not null, compile.Report));

        var patched = programs.Run(assets.Directory, target, compiles[0].Module, [.. compiles[1..].Select(compile => compile.Module.Patch!)], 3);

        // The library's list stays from edit to edit, also while the program does not use the library.
        Assert.Equal([34, 2044, (304 + 401) * 10 + 4, 44, 5014], patched);
        Assert.Equal(patched[..2], compiles[..2].Select(compile => Execute(assets, target, compile.Module)));
    }

    // A second method that returns a string moves the first one's nullability annotation to the type.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayMoveNullabilityAnnotations(WasmTarget target) => Reloads(target,
        [
            " { return Text().Length; }",
            " { return Text().Length + Other().Length; } private static string Other() { return Text(); }",
            " { return Text().Length + 10; }",
        ], """
        #nullable enable
        public static class EntryPoint
        {
            private static string Text() { return "text"; }

            private static int Edit(int value) { return Text().Length; }

            public static int Run(int value) { return Edit(value); }
        }
        """, "Edit(int value)", fromLastCompile: false);

    // A program that runs gains no import, so a hot-reload build has from the start what the page's host supplies for these.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayBeTheFirstToUseTheHost(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        string[] bodies =
        [
            " => value;", " { Console.WriteLine($\"{value}\"); return value; }", " { Console.Error.WriteLine(\"text\"); return value; }",
            " => DateTime.UtcNow.Year;", " => (int)System.Diagnostics.Stopwatch.GetTimestamp();", " => Guid.NewGuid().GetHashCode();", " => Random.Shared.Next(value);",
        ];
        var compiles = bodies.Select(body => CompileProgram(
            assets.CompileSourceWithPortablePdb(Program, Edited(OrdinarySource, "Edit(int value)", Ordinary, body)), assets, memory, target, hasWorld: true)).ToArray();

        Assert.All(compiles[1..], compile => Assert.True(compile.Module.Patch is not null, compile.Report));
    }

    // The compiler writes an enum's and a plain struct's own methods in place, so the first of each changes the library's
    // functions that call them on any object.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayBeTheFirstToHaveAnEnumOrAStruct(WasmTarget target)
    {
        const string Color = "\n    private enum Color { Red, Blue = 5 }";
        const string Point = "\n    private struct Point { public int X; }";
        Reloads(target,
        [
            " => value;",
            " => (int)Color.Blue + Color.Red.ToString().Length;" + Color,
            " => System.Collections.Generic.Comparer<object>.Default.Compare(Color.Blue, Color.Red) + 20;" + Color,
            " => Convert.ToInt32((object)Color.Blue) + 30;" + Color,
            " => object.Equals(new Point { X = value }, new Point { X = 3 }) ? 40 : 41;" + Color + Point,
            " => string.Format(\"{0}{1}\", Color.Blue, new Size(value, 2)).Length + 50;" + Color + Point + "\n    private sealed record Size(int X, int Y);",
        ], OrdinarySource, "Edit(int value)", fromLastCompile: false);
    }

    private const string CastableSource = """
        using System;
        using System.Runtime.InteropServices;

        public interface IGreeter { int Greet(int value); }

        [DynamicInterfaceCastableImplementation]
        public interface IGreeterImplementation : IGreeter { int IGreeter.Greet(int value) => value + 30; }

        public sealed class Proxy : IDynamicInterfaceCastable
        {
            public bool IsInterfaceImplemented(RuntimeTypeHandle interfaceType, bool throwIfNotImplemented) => interfaceType.Equals(typeof(IGreeter).TypeHandle);
            public RuntimeTypeHandle GetInterfaceImplementation(RuntimeTypeHandle interfaceType) => typeof(IGreeterImplementation).TypeHandle;
        }

        public sealed class Real : IGreeter { public int Greet(int value) => value + 10; }

        public static class EntryPoint
        {
            private static readonly object s_proxy = new Proxy();
            private static readonly object s_real = new Real();
            private static readonly IGreeter[] s_greeters = [(IGreeter)s_real, (IGreeter)s_proxy];
            private static readonly Func<int, int> s_greet = s_greeters[1].Greet;

            private static int Edit(int value) => value;

            public static int Run(int value) => Edit(value) * 100 + s_greeters[0].Greet(value) + (s_proxy is IGreeter ? s_greet(value) : 0);
        }
        """;

    // The arguments are computed after the object is allocated, so a collection may come before the library's constructor starts.
    // Every other caller gives it an object no collection has seen, which a collector with generations need not be told of.
    [Theory]
    [InlineData(null)]
    [InlineData("NetWasmGen")]
    public void AnEditMayBeTheFirstToGiveALibraryConstructorAnOlderObject(string? collector)
    {
        const string before = """
            using System;
            public static class EntryPoint
            {
                private static string Told(int value) => new string('a', value);
                private static Exception Make(int value) => new ArgumentException(Told(value));
                public static int Run(int value) => Make(value).Message.Length;
            }
            """;
        var after = before.Replace("=> new ArgumentException(Told(value));", "=> new Failure(value);", StringComparison.Ordinal) +
            "\npublic sealed class Failure(int value) : ArgumentException(new string('b', value) + value) { }";
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var named = RuntimeCollector.All.FirstOrDefault(one => one.Name == collector);

        CompileProgram(assets.CompileSourceWithPortablePdb(Program, before), assets, memory, WasmTarget.Wasm32, collector: named);
        var (edit, report) = CompileProgram(assets.CompileSourceWithPortablePdb(Program, after), assets, memory, WasmTarget.Wasm32, collector: named);

        Assert.True(edit.Patch is not null, report);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayUseObjectsThroughAnInterface(WasmTarget target) => Reloads(target,
        [
            " => value;",
            " => ((IGreeter)s_proxy).Greet(value);",
            " => s_proxy is IGreeter ? 4 : 5;",
            " { object[] greeters = s_greeters; greeters[1] = s_proxy; return s_greeters[1] is null ? 6 : 7; }",
            " => s_greeters[value & 1].Greet(value) + 8;",
            " { Func<int, int> greet = s_greeters[1].Greet; return greet(value) + 9; }",
            " => value + 1;",
        ], CastableSource, "Edit(int value)", fromLastCompile: false);

    // Asks what only a run-time path would answer, which nothing runs, so that the program has the methods an edit calls.
    private const string ReflectingSource = """
        using System;
        using System.Runtime.CompilerServices;

        [AttributeUsage(AttributeTargets.Class)]
        public sealed class MarkAttribute : Attribute;

        [Mark]
        public sealed class Marked { public int First; }

        public sealed class Bare;

        public static class EntryPoint
        {
            private static readonly object[] s_items = [new Marked(), new Bare()];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static T Same<T>(T value) => value;

            private static bool Unanswered(Type type, string name) => Attribute.IsDefined(type, Same(typeof(MarkAttribute))) || type.GetField(name) is not null;

            private static int Edit(int value) => value;

            public static int Run(int value) => Edit(value) * 10 + (value < 0 && Unanswered(s_items[0].GetType(), Same("First")) ? 1 : 0);
        }
        """;

    // The compiler answers an edited method's questions from the types of the whole program, as every method's.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayAskForAttributesAndMembers(WasmTarget target) => Reloads(target,
        [
            " => value;",
            " => Attribute.IsDefined(s_items[value & 1].GetType(), typeof(MarkAttribute)) ? 4 : 5;",
            " => Attribute.IsDefined(s_items[value & 2 >> 1].GetType(), typeof(MarkAttribute)) ? 6 : 7;",
            " => typeof(Marked).GetField(\"First\") is null ? 8 : 9;",
            " => value + 1;",
        ], ReflectingSource, "Edit(int value)", fromLastCompile: false);

    private const string InitializedSource = """
        public static class EntryPoint
        {
            private static readonly int[] s_first = [5];

            private static int Edit(int value) => s_first[0];

            public static int Run(int value) => Edit(value);
        }
        """;

    // As desktop .NET: a type is initialized once, so a field an edit adds to one that already was keeps its default value.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AFieldAddedToAnInitializedTypeKeepsItsDefault(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var compiles = CompileEdits(assets, target,
        [
            " => s_first[0];",
            " => s_first[0] + (s_added is null ? 100 : s_added[0]);\n    private static readonly int[] s_added = [42];",
        ], InitializedSource, "Edit(int value)", stackTraces: false, fromLastCompile: false);

        Assert.Equal([5, 105], programs.Run(assets.Directory, target, compiles[0], [compiles[1].Patch!], 3));
        Assert.Equal(47, Execute(assets, target, compiles[1]));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AProgramThatStartsFromALoadPatchCallsItsHostOnlyOnceTheHostHasItsMemory(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var whole = CompileProgram(assets.CompileSourceWithCompilerAndPdb(Program, EnvironmentSource, allowUnsafe: true), assets, memory, target).Module;
        var edited = CompileProgram(assets.CompileSourceWithCompilerAndPdb(Program,
            EnvironmentSource.Replace("=> value;", "=> value + 4;", StringComparison.Ordinal), allowUnsafe: true), assets, memory, target,
            wholeModule: whole.HotReloadBuild!.Id).Module;
        // A type that an edit adds is registered as the program starts. So its load patch has an initializer of its own, and its
        // patch comes to a program that has run the one before.
        var added = CompileProgram(assets.CompileSourceWithCompilerAndPdb(Program,
            EnvironmentSource.Replace("=> value;", "=> new Added(value).Total;\n    private sealed class Added(int value) { public int Total => value + 5; }", StringComparison.Ordinal), allowUnsafe: true),
            assets, memory, target, wholeModule: whole.HotReloadBuild!.Id).Module;

        Assert.Equal(31, Assert.Single(programs.Run(assets.Directory, target, whole, [], 3)));
        Assert.Equal([71, 81], programs.Run(assets.Directory, target, whole, [added.Patch!], 3, newer: edited));
        Assert.Equal(81, Assert.Single(programs.Run(assets.Directory, target, whole, [], 3, newer: added)));
    }

    // Only a linked program has native code, so a new start is one too.
    private void ReloadsNative(WasmTarget target, string[] bodies, string edited)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var compiles = bodies.Select(body => CompileProgram(assets.CompileSourceWithCompilerAndPdb(Program, Edited(NativeSource, edited, bodies, body),
            allowUnsafe: true), assets, memory, target)).ToArray();
        Assert.All(compiles[1..], compile => Assert.True(compile.Module.Patch is not null, compile.Report));

        var patched = programs.Run(assets.Directory, target, compiles[0].Module, [.. compiles[1..].Select(compile => compile.Module.Patch!)], 3);

        Assert.Equal(compiles.Select(compile => programs.Run(assets.Directory, target, compile.Module, [], 3)[0]), patched);
        Assert.Equal(patched.Length, patched.Distinct().Count());
    }

    private void Reloads(WasmTarget target, string[] bodies, string source = Source, string edited = "", bool stackTraces = false,
        bool fromLastCompile = true, bool hasWorld = false, params int[] unseen)
    {
        using var assets = TestAssets.Create();
        var compiles = CompileEdits(assets, target, bodies, source, edited, stackTraces, fromLastCompile, hasWorld);

        AssertPatchedAsFresh(assets, target, compiles, ExecutePatchedWithStandardWasiNode(compiles[0].ApplicationModule,
            [.. compiles[1..].Select(compile => compile.Patch!)], assets.Directory, 3, target, compiles[0].StaticDataEnd,
            compiles[0].MethodSymbols?.Bytes), unseen);
        // The same from nothing but the edited source.
        var last = Compile(assets, new UnitStoreMemory(), target, Edited(source, edited, bodies, bodies[^1]), stackTraces, hasWorld).Module;
        Assert.False(last.PatchedLastCompile);
        Assert.Equal(Execute(assets, target, last), Execute(assets, target, compiles[^1]));
    }

    private void ReloadsUnderGcStress(WasmTarget target, string[] bodies, string source = Source, string edited = "",
        bool stackTraces = false, bool fromLastCompile = true)
    {
        using var assets = TestAssets.Create();
        var compiles = CompileEdits(assets, target, bodies, source, edited, stackTraces, fromLastCompile);

        var fresh = ExecuteFresh(assets, target, compiles);
        // A page may open on any of the builds, and takes the edits after it.
        for (var opened = 0; opened < compiles.Length; opened++)
        {
            Assert.Equal(fresh[opened..], programs.Run(assets.Directory, target, compiles[opened],
                [.. compiles[(opened + 1)..].Select(compile => compile.Patch!)], 3));
        }
        // As the development server serves them: the whole module made last, with the load patch of the build.
        var whole = compiles[0];
        for (var opened = 0; opened < compiles.Length; opened++)
        {
            if (compiles[opened].LoadPatch is null)
            {
                whole = compiles[opened];
                continue;
            }
            AssertBringsTheStaticData(whole, compiles[opened]);
            Assert.Equal(fresh[opened..], programs.Run(assets.Directory, target, whole,
                [.. compiles[(opened + 1)..].Select(compile => compile.Patch!)], 3, newer: compiles[opened]));
        }
    }

    // Whatever the program reads of it, before any of its code runs.
    private static void AssertBringsTheStaticData(ModuleCompilationResult whole, ModuleCompilationResult newer)
    {
        var images = StaticImageReaderFactory.Create();
        var size = newer.PatchLedger!.EndAddress;
        var started = images.Read(whole.ApplicationModule, size);
        var brought = images.Read(newer.LoadPatch!.Module, size);
        foreach (var range in newer.BaseChanges!.Data) brought.AsSpan(range.Address, range.Length).CopyTo(started.AsSpan(range.Address));
        Assert.Equal(images.Read(newer.ApplicationModule, size), started);
    }

    private static void AssertPatchedAsFresh(TestAssets assets, WasmTarget target, ModuleCompilationResult[] compiles, int[] patched,
        params int[] unseen) => Assert.Equal(ExecuteFresh(assets, target, compiles, unseen), patched);

    // What each build returns as it starts, every edit another value, except those that change only what nothing calls.
    private static int[] ExecuteFresh(TestAssets assets, WasmTarget target, ModuleCompilationResult[] compiles, params int[] unseen)
    {
        var fresh = compiles.Select(compile => Execute(assets, target, compile)).ToArray();
        Assert.Equal(unseen, Enumerable.Range(1, fresh.Length - 1).Where(edit => fresh[edit] == fresh[edit - 1]));
        return fresh;
    }

    private static int Execute(TestAssets assets, WasmTarget target, ModuleCompilationResult compile) => ExecuteWithStandardWasiNode(
        compile.ApplicationModule, assets.Directory, 3, target, compile.StaticDataEnd, ImmutableDictionary<string, string>.Empty, null,
        compile.MethodSymbols?.Bytes);

    // A source whose edited method only returns its argument, with the first of the bodies in its place.
    private static string Starting(string source, string[] bodies) =>
        source.Replace("Edit(int value) => value;", "Edit(int value)" + bodies[0], StringComparison.Ordinal);

    private static string Edited(string source, string edited, string[] bodies, string body) =>
        source.Replace(edited + bodies[0], edited + body, StringComparison.Ordinal);

    // The program with each body in turn after the edited method's name, every compile after the first served from the one
    // before it, unless edits may need an ordinary compile, whose program takes the running one's place.
    private ModuleCompilationResult[] CompileEdits(TestAssets assets, WasmTarget target, string[] bodies, string source, string edited,
        bool stackTraces, bool fromLastCompile, bool hasWorld = false)
    {
        var memory = new UnitStoreMemory();
        // The fourth build is one that something asked for whole.
        string? whole = null;
        var compiles = bodies.Select((body, number) =>
        {
            var compile = Compile(assets, memory, target, Edited(source, edited, bodies, body), stackTraces, hasWorld, number == 3 ? null : whole);
            if (compile.Module.LoadPatch is null) whole = compile.Module.HotReloadBuild!.Id;
            return compile;
        }).ToArray();
        Assert.All(compiles[1..], compile => Assert.True(compile.Module.PatchedLastCompile || !fromLastCompile, compile.Report));
        Assert.All(compiles[1..], compile => Assert.True(compile.Module.Patch is not null, compile.Report));
        return [.. compiles.Select(compile => Whole(compile.Module))];
    }

    // The module as a build without a base makes it, for a program that starts from it.
    private static ModuleCompilationResult Whole(ModuleCompilationResult compile) => compile.LoadPatch is null ? compile : compile with
    {
        ApplicationModule = HotReloadBuildWriterFactory.Create().Write(FunctionSlotWriterFactory.Create().Write(
            new(compile.ApplicationModule, compile.SlottedFunctions, PatchReserve.HotReload.Functions)), compile.HotReloadBuild! with { From = null }),
    };

    private (ModuleCompilationResult Module, string Report) Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source,
        bool stackTraces = false, bool hasWorld = false, string? wholeModule = null) =>
        CompileProgram(assets.CompileSourceWithPortablePdb(Program, source), assets, memory, target, stackTraces, hasWorld, wholeModule: wholeModule);

    private (ModuleCompilationResult Module, string Report) CompileProgram(string assembly, TestAssets assets, UnitStoreMemory memory,
        WasmTarget target, bool stackTraces = false, bool hasWorld = false, string[]? references = null, string? wholeModule = null,
        RuntimeCollector? collector = null)
    {
        var options = new CompilerOptions(assembly, [assets.CoreLib, .. references ?? []], "EntryPoint", "Run",
            hasWorld ? [new RequestedExport("run", "EntryPoint", "Run")] : [], Target: target,
            Optimization: FinalWasmOptimization.O0, EmitStackTrace: stackTraces,
            WitPath: hasWorld ? Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0") : null,
            WitWorld: hasWorld ? "netwasm:platform/platform@1.0.0" : null, UseJavaScriptExportBoundary: hasWorld)
        {
            HotReloadAssemblies = [Program],
            HotReloadBase = wholeModule,
            Collector = collector ?? programs.Collector,
            IntermediateOutputPath = Program,
            CompiledUnits = true,
        };
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        var module = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
        return (module, memory.InputReport(Program) ?? "");
    }
}
