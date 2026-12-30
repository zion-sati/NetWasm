// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Tests.Units;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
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
    // it comes back as a changed method. The boxed struct is what makes the compile between a whole one.
    private const string BoxedStruct = "\n    private struct Added { public int Number; }\n    private static object Boxed(object value) => value;";

    private static readonly string[] Remembered =
    [
        " => value;",
        " => Later(value) + 1;\n    private static int Later(int value) => value * 2;",
        " => value + ((Added)Boxed(new Added { Number = 200 })).Number;" + BoxedStruct,
        " => Later(value) + ((Added)Boxed(new Added { Number = 200 })).Number;\n    private static int Later(int value) => value * 3;" + BoxedStruct,
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AMethodThatAWholeCompileDidWithoutMayComeBack(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var compiles = CompileEdits(assets, target, Remembered, UsedSource, "Edit(int value)", stackTraces: false, fromLastCompile: false, served: [true, false, true]);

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

    // An edit that boxes a struct it adds takes a whole compile. Its module holds the build ID that names the lines as the running program
    // has it, and over it as it is now.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditAfterAWholeCompileIsServedFromIt(WasmTarget target)
    {
        const string First = "\n    private struct First { public int Size; }", Second = "\n    private struct Second { public int Size; }";
        using var assets = TestAssets.Create();

        var compiles = CompileEdits(assets, target, [Throws[0], Boxes("First") + First, Throws[2] + First, Boxes("Second") + First + Second, Throws[2] + First + Second],
            TracedSource, "Edit(int value)", stackTraces: true, fromLastCompile: false, hasWorld: true);
        Assert.True(compiles[0].ApplicationModule.AsSpan().IndexOf(compiles[0].MethodSymbols!.Bytes.AsSpan(8, SymbolSidecarWriter.BuildIdLength * sizeof(char))) > 0);

        Assert.Equal([false, false, true, false, true], compiles.Select(static compile => compile.PatchedLastCompile));
        AssertPatchedAsFresh(assets, target, compiles, ExecutePatchedWithStandardWasiNode(compiles[0].ApplicationModule,
            [.. compiles[1..].Select(static compile => compile.Patch!)], assets.Directory, 3, target, compiles[0].StaticDataEnd, compiles[0].MethodSymbols?.Bytes), []);

        static string Boxes(string type) => $"\n    {{\n        if (value > 0) throw new InvalidOperationException();\n        return value < -9 ? ((object)new {type}()).GetHashCode() : value;\n    }}";
    }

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

    // Classes and structs that derive from nothing and implement nothing, each served from the last compile: objects with references
    // that the program keeps, a struct, the class of a lambda that captures, a static field of an added type, a method of one
    // that a later edit changes, and one that a later edit takes away while its object lives on.
    private static readonly string[] AddedTypes =
    [
        " => value + (s_object == null ? 0 : 1);",
        " { var added = new Added(value); Names(7); s_object = added; return added.Sum() + 100; }" + Added(1),
        " { var pair = new Pair { Text = Names(value)[2], Number = value }; Names(7); return pair.Text.Length * 10 + pair.Number +" +
            " ((Added)s_object ?? new Added(value)).Sum() + 200; }" + Added(1) + PairStruct,
        " { var names = Names(value); Func<int, int> length = x => names[x].Length + value; Names(7); s_delegate = length;" +
            " return length(2) * 10 + ((Added)s_object ?? new Added(value)).Sum() + 300; }" + Added(2) + PairStruct,
        " { s_holder ??= new Holder { Pair = new Pair { Text = Names(value)[1] } }; s_holder.Pair.Number++; Names(7);" +
            " return s_holder.Pair.Text.Length * 10 + (s_delegate == null ? 0 : s_delegate(1) * 0) + (s_object is Added ? 1 : 1) + 400; }" + Added(2) + PairStruct +
            "\n    private sealed class Holder { public Pair Pair; public Holder Next; }\n    private static Holder s_holder;",
        " => value + (s_object == null ? 500 : 500);" + Added(2) + PairStruct +
            "\n    private sealed class Holder { public Pair Pair; public Holder Next; }\n    private static Holder s_holder;",
    ];

    private const string PairStruct = "\n    private struct Pair { public string Text; public int Number; }";

    private static string Added(int times) => "\n    private sealed class Added(int value) { private readonly string[] _names = Names(value); private long _count;" +
        $" public string First => _names[0]; public int Sum() {{ _count = {times}; return _names[2].Length * (int)_count; }} }}";

    private static readonly string AddedTypeSource = OrdinarySource.Replace("Edit(int value) => value;", "Edit(int value)" + AddedTypes[0] + """

            private static object s_object;
            private static Func<int, int> s_delegate;
            private static string[] Names(int value) => [value.ToString(), value + "ab", value + "abc"];
        """, StringComparison.Ordinal).Replace("Edit(value) * 10", "(Edit(value) + (value < 0 ? Names(1).Length + (s_delegate = x => x)(1) : 0)) * 10", StringComparison.Ordinal);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheLastCompileServesAnEditThatAddsAPlainType(WasmTarget target) => Reloads(target, AddedTypes, AddedTypeSource, "Edit(int value)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ObjectsOfTypesAnEditAddsOutliveCollections(WasmTarget target) =>
        ReloadsUnderGcStress(target, AddedTypes, AddedTypeSource, "Edit(int value)");

    // Types that derive, override and implement, met by code that the program had: a virtual call, an interface call, a delegate made
    // of a virtual method, tests and casts, a list that it walks through an interface with variance, and ToString. `Exact` and
    // `Sealed` call what no added type can answer.
    private const string RelationSource = """
        using System;
        using System.Collections;
        using System.Collections.Generic;

        public interface IShape { int Sides { get; } }
        public class Shape : IShape, IComparable<Shape>
        {
            public virtual int Area(int by) => by;
            public virtual int Sides => 1;
            public int CompareTo(Shape other) => Sides - other.Sides;
            public override string ToString() => "shape";
        }
        public class Square : Shape { public override int Area(int by) => by * by; public override int Sides => 4; }
        public sealed class Circle : Shape { public override int Area(int by) => by * 3; }
        public interface IMaker<in TFrom, out TTo> { TTo Make(TFrom from); }
        public sealed class Namer : IMaker<object, string> { public string Make(object from) => from.ToString(); }

        public static class EntryPoint
        {
            private static readonly List<Shape> s_shapes = [new Shape(), new Square()];
            private static readonly List<Square> s_squares = [new(), new()];

            private static int Areas(int by) { var total = 0; foreach (var shape in s_shapes) total += shape.Area(by); return total; }
            private static int Sides(object item) => item is IShape shape ? shape.Sides : 0;
            private static int Bound(Shape shape, int by) { Func<int, int> area = shape.Area; return area(by); }
            private static int Count(object items) { var count = 0; if (items is IEnumerable<object> all) foreach (var item in all) count += item.ToString().Length; return count; }
            private static int Walk(IEnumerable<Square> squares) { var sides = 0; foreach (var square in squares) sides += square.Sides; return sides; }
            private static int Order(object order) => order is IComparer<Square> squares ? squares.Compare(new Square(), new Square()) : 0;
            private static int Made(object maker) => (maker is IMaker<Square, object> squares ? squares.Make(new Square()).ToString().Length : 0) +
                (maker is IMaker<int, object> numbers ? numbers.Make(5).ToString().Length * 100 : 0);
            private static int Exact(int by) => new Square().Area(by);
            private static int Sealed(Circle circle, int by) => circle.Area(by);
            private static string[] Names(int value) => [value.ToString(), value + "ab", value + "abc"];

            // The list is what an edit left of it.
            private static void Show(Shape shape) { while (s_shapes.Count > 2) s_shapes.RemoveAt(2); s_shapes.Add(shape); }

            // What the edits call, and the first program too.
            private static int Shown(int value) { Show(s_shapes[0]); return Names(value).Length; }

            private static int Edit(int value) => value;

            public static int Run(int value) => (value < 0 ? Shown(value) : Edit(value)) * 10_000 + Areas(value) * 100 + Sides(s_shapes[^1]) * 10 + Bound(s_shapes[0], value) +
                Count(new Shape[] { new() }) + Count(s_squares) + Walk(s_squares) + Order(Comparer<Shape>.Default) + Made(new Namer()) + Exact(value) + Sealed(new Circle(), value);
        }
        """;

    private const string Triangle = "\n    private class Triangle : Shape { private readonly string[] _names = Names(3); public override int Area(int by) => by + _names[2].Length; public override int Sides => 3; }";
    private const string Marker = "\n    private sealed class Marker : IShape { public int Sides => 7; }\n    private struct Dot : IShape { public int At; public int Sides => At; }";
    private const string Items = "\n    private sealed class Items : IEnumerable<Square>, IComparer<Shape> { public string Text; public int Compare(Shape one, Shape other) => one.Sides + other.Sides;" +
        " public IEnumerator<Square> GetEnumerator() => ((IEnumerable<Square>)s_squares).GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => GetEnumerator(); }";
    private const string Corner = "\n    private sealed class Corner : Triangle { public override int Area(int by) => base.Area(by) * 2; public override string ToString() => \"a corner\"; }";

    // The program has neither instantiation. One converts by both parameters, and a value type to none.
    private const string Makers = "\n    private sealed class Teller : IMaker<Shape, string> { public string Make(Shape from) => \"makes \" + from; }" +
        "\n    private sealed class Counter : IMaker<Shape, int> { public int Make(Shape from) => from.Sides; }";

    private static readonly string[] Relations =
    [
        " => value;",
        " { Show(new Triangle()); Names(7); return 1; }" + Triangle,
        " { Show(new Triangle()); return Sides(new Marker()) * 10 + new Dot { At = value }.Sides; }" + Triangle + Marker,
        " { Show(s_shapes[1]); var items = new Items { Text = Names(value)[1] }; Names(7); return Count(items) * 10 + Order(items) + items.Text.Length; }" + Triangle + Marker + Items,
        " { Show(new Corner()); Names(7); return Bound(s_shapes[^1], value) * 100 + Count(new[] { s_shapes[^1] }); }" + Triangle + Marker + Items + Corner,
        " { Show(s_shapes[0]); return s_shapes.Count; }" + Triangle + Marker + Items + Corner,
        " { Show(s_shapes[0]); Names(7); return Made(new Teller()) * 10 + Made(new Counter()); }" + Triangle + Marker + Items + Corner + Makers,
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheLastCompileServesAnEditThatAddsATypeWithRelations(WasmTarget target) =>
        Reloads(target, Relations, RelationSource, "Edit(int value)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ObjectsOfTypesWithRelationsOutliveCollections(WasmTarget target) =>
        ReloadsUnderGcStress(target, Relations, RelationSource, "Edit(int value)");

    // Every reason a method has for cases in its code: calls of a virtual and an interface method, one that a type of the core library
    // answers without a method of its own, so that no function shares its cases, delegates made of both, and the lists of
    // objects made without a constructor, of static constructors and of structs with marshalling.
    private const string CaseSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public interface IShape { int Sides(); }
        public class Shape : IShape { public virtual int Area() => 1; public virtual int Sides() => 2; public virtual int Uncalled() => 3; public override string ToString() => "shape"; }
        public class Square : Shape { public override int Area() => 4; public override int Sides() => 4; public override int Uncalled() => 5; }
        public struct Wire { public int Left; }
        public static class Early { public static int Made = EntryPoint.Seen.ToString().Length; }

        public static class EntryPoint
        {
            public static int Seen;
            private static Shape[] s_shapes = [new Shape(), new Square()];

            private static int Called() { var total = 0; foreach (var shape in s_shapes) total += shape.Area(); return total; }
            private static int Asked(IShape shape) => shape.Sides();
            private static int Text(object item) => item.ToString().Length + item.GetHashCode() * 0;
            private static int Compared(IComparable item) => item.CompareTo(null);
            private static int Bound(Shape shape) { Func<int> area = shape.Area; return area(); }
            private static int BoundAsked(IShape shape) { Func<int> sides = shape.Sides; return sides(); }
            private static object Blank(Type type) => RuntimeHelpers.GetUninitializedObject(type);
            private static void Start(Type type) => RuntimeHelpers.RunClassConstructor(type.TypeHandle);
            private static int Size(object item) => Marshal.SizeOf(item);

            private static int Also(int value) => value;

            private static int Edit(int value) => value;

            public static int Run(int value)
            {
                Start(typeof(Early));
                return Edit(value) * 1000 + Also(value) + Called() + Asked(s_shapes[1]) + Text(s_shapes[0]) + Compared(DayOfWeek.Friday) + Bound(s_shapes[1]) + BoundAsked(s_shapes[0]) +
                    ((Shape)Blank(typeof(Square))).Area() + Size(new Wire()) + Early.Made;
            }
        }
        """;

    // The same reasons in methods that an earlier edit adds, which the fast compile of that edit has to note.
    private const string LaterCases = """
         => CalledLater() + AskedLater(s_shapes[1]) + TextLater(s_shapes[0]) + ComparedLater(DayOfWeek.Friday) + BoundLater(s_shapes[1]) + ((Shape)BlankLater(typeof(Square))).Area() + SizeLater(new Wire());
            private static int CalledLater() { var total = 0; foreach (var shape in s_shapes) total += shape.Area() * 2; return total; }
            private static int AskedLater(IShape shape) => shape.Sides() * 2;
            private static int TextLater(object item) => item.ToString().Length * 2;
            private static int ComparedLater(IComparable item) => item.CompareTo(null) * 2;
            private static int BoundLater(Shape shape) { Func<int> area = shape.Area; return area() * 2; }
            private static object BlankLater(Type type) => RuntimeHelpers.GetUninitializedObject(type);
            private static int SizeLater(object item) => Marshal.SizeOf(item) * 2;
        """;

    // An earlier edit that adds a class of its own, which answers the same calls as the next one's.
    private const string EarlierClass = """
         { s_shapes = [new Earlier(), new Square()]; return Called() + Asked(s_shapes[0]); }
            private class Earlier : Shape { public override int Area() => 5; public sealed override int Sides() => 6; public override string ToString() => "earlier"; }
        """;

    // What the whole compile writes and the edit may leave: a delegate's function calls a target that it has no case for through the
    // function's index, and the cases for a struct are for its objects, which only an edit compiled whole can make.
    private static readonly string[] ToObjects = ["RuntimeHelpers::", "SharedObjectDispatch::", "StructureMarshallingData::", "virtual-dispatch:primitive:object::"];

    // Where the code of the two differs: an edit registers its Type objects itself, and each compile has its own place for a text or a
    // static constructor's state that the edit adds, which the methods of the added class and those that start it name.
    private static readonly string[] OwnPlaces = ["runtime.register-added-type-objects", "EntryPoint+Added::"];
    private static readonly string[] StartsAdded = ["[HotReloadProgram]EntryPoint::", "RuntimeHelpers::"];

    // Each compile numbers the functions that the edit brings in its own order. Where they are the program's own methods too, not only the
    // added class's, their code, the shared one and their caller's differ in those numbers alone: there the two runs tell a missing case.
    private static readonly string[] NumbersNew = ["[HotReloadProgram]EntryPoint::", "[HotReloadProgram]Shape::", "[HotReloadProgram]Square::"];

    public static TheoryData<string, string> AddsCases { get; } = new()
    {
        { "a class that overrides", " { s_shapes = [new Added(), new Square()]; return 1; } private class Added : Shape { public override int Area() => 7; }" },
        { "a class that overrides the interface's method", " { s_shapes = [new Added(), new Square()]; return 1; } private class Added : Shape { public override int Sides() => 7; }" },
        { "a class that inherits all", " { s_shapes = [new Added(), new Square()]; return 1; } private class Added : Square { }" },
        { "a class and the first call of a method", " { s_shapes = [new Added(), new Square(), new Shape()]; var total = 0; foreach (var shape in s_shapes) total = total * 10 + shape.Uncalled(); return total; } private class Added : Shape { public override int Uncalled() => 7; }" },
        { "a class that seals", " { s_shapes = [new Added(), new Square()]; return 1; } private class Added : Shape { public sealed override int Area() => 7; }" },
        { "a class that hides", " { s_shapes = [new Added(), new Hidden()]; return new Added().Area() + new Hidden().Area(); } private class Added : Square { public new virtual int Area() => 7; public new int Sides() => 8; } private class Hidden : Added { public override int Area() => 9; }" },
        { "a class that implements", " => Asked(new Added()); private class Added : IShape { public int Sides() => 7; }" },
        { "a class with its own text", " => Text(new Added()); private class Added { public override string ToString() => \"added\"; }" },
        { "a class that compares itself", " => Compared(new Added()); private class Added : IComparable { public int CompareTo(object other) => 7; }" },
        { "a class with a static constructor", " => new Added().Own + Added.Made; private class Added { public int Own; public static int Made; static Added() { Made = Seen + 8; } }" },
        { "a struct", " => new Added { Left = value }.Left; private struct Added { public int Left; }" },
    };

    // What the reasons leave out, the comparison finds: a method that the whole compile writes again for the edit and the fast one does not. What
    // both write is the same code.
    [Theory]
    [MemberData(nameof(AddsCases))]
    public void AnEditWritesEveryMethodThatAWholeCompileWrites(string name, string body)
    {
        using var assets = TestAssets.Create();
        foreach (var also in new[] { " => value;", LaterCases, EarlierClass })
        {
            var (fast, whole) = (Edited(also, false), Edited(also, true));

            Assert.True(fast.Edit.Module.PatchedLastCompile, $"{name}: {fast.Edit.Report}");
            Assert.False(whole.Edit.Module.PatchedLastCompile);
            string[] left = [.. whole.Edit.Module.PatchContent!.Functions.Except(fast.Edit.Module.PatchContent!.Functions).Select(index => $"{index} {whole.Functions.GetValueOrDefault(index)}")
                .Where(function => !function.Contains("delegate-invoke:", StringComparison.Ordinal) &&
                    !(name == "a struct" && ToObjects.Any(cases => function.Contains(cases, StringComparison.Ordinal))))];
            Assert.True(left.Length == 0, $"{name}: {string.Join("; ", left)}\n{whole.Edit.Report}");
            var (fastCode, wholeCode) = (Code(fast.Edit.Module), Code(whole.Edit.Module));
            string[] other = [.. whole.Edit.Module.PatchContent!.Functions.Intersect(fast.Edit.Module.PatchContent!.Functions)
                .Where(index => !fastCode(index).SequenceEqual(wholeCode(index))).Select(index => $"{index} {whole.Functions.GetValueOrDefault(index)}")
                .Where(function => !OwnPlaces.Any(place => function.Contains(place, StringComparison.Ordinal)) &&
                    !(name == "a class with a static constructor" && StartsAdded.Any(place => function.Contains(place, StringComparison.Ordinal))) &&
                    !(name == "a class and the first call of a method" && NumbersNew.Any(place => function.Contains(place, StringComparison.Ordinal))))];
            Assert.True(other.Length == 0, $"{name}, other code: {string.Join("; ", other)}");
            Assert.Equal(programs.Run(assets.Directory, WasmTarget.Wasm32, whole.Running, [whole.First, whole.Edit.Module.Patch!], 3),
                programs.Run(assets.Directory, WasmTarget.Wasm32, fast.Running, [fast.First, fast.Edit.Module.Patch!], 3));
        }

        static Func<int, byte[]> Code(ModuleCompilationResult compile)
        {
            var bodies = WasmIndexOperandModuleTests.CodeSectionBodies(compile.ApplicationModule);
            var imported = WasmFunctionSizes.Imports(compile.ApplicationModule);
            return index => bodies[index - imported];
        }

        (ModuleCompilationResult Running, byte[] First, (ModuleCompilationResult Module, string Report) Edit, Dictionary<int, string> Functions) Edited(string also, bool wholly)
        {
            var memory = new UnitStoreMemory();
            var numbers = wholly ? new TakenProgramNumbers() : null;
            var running = Compiled(" => value;", " => value;").Module;
            var first = Compiled(also, " => value + 1;");
            Assert.True(first.Module.PatchedLastCompile, $"{name}: {first.Report}");
            var edit = Compiled(also, body, numbers);
            return (running, first.Module.Patch!, edit, numbers?.Compiles[^1].Numbers.Functions.ToDictionary(static function => function.Value, static function => function.Key) ?? []);

            (ModuleCompilationResult Module, string Report) Compiled(string added, string edited, TakenProgramNumbers? whole = null) =>
                CompileProgram(assets.CompileSourceWithPortablePdb(Program, CaseSource.Replace("Also(int value) => value;", "Also(int value)" + added, StringComparison.Ordinal)
                    .Replace("Edit(int value) => value;", "Edit(int value)" + edited, StringComparison.Ordinal)), assets, memory, WasmTarget.Wasm32, whole: whole);
        }
    }

    // The second edit is the first to test for this instantiation, which the type of the first edit converts to by variance alone. The
    // object is the first edit's. The third is served from the whole compile that the second took.
    private static readonly string[] LaterInterfaces =
    [
        " => value;",
        " { s_kept = new Items { Text = Names(value)[1] }; return Order(s_kept); }" + Kept + Items,
        " { s_kept ??= new Items(); var sides = 0; if (s_kept is IEnumerable<IShape> shapes) foreach (var shape in shapes) sides += shape.Sides; return sides * 10; }" + Kept + Items,
        " { s_kept ??= new Items(); Show(new Corner()); return Sides(s_kept) + Count(s_kept) * 10; }" + Kept + Items + Triangle + Corner,
    ];

    private const string Kept = "\n    private static object s_kept;";

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAddedTypeConvertsToAnInterfaceThatALaterEditBrings(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var compiles = CompileEdits(assets, target, LaterInterfaces, RelationSource, "Edit(int value)", stackTraces: false, fromLastCompile: false, served: [true, false, true]);

        AssertPatchedAsFresh(assets, target, compiles, programs.Run(assets.Directory, target, compiles[0], [.. compiles[1..].Select(static compile => compile.Patch!)], 3));
    }

    // What code that was there asks of an object: whether it is of an interface that was there, by `is`, a cast, `using`, a store into an
    // array, a list and a filter. The two objects are from before any edit.
    private const string AskingSource = """
        using System;
        using System.Collections.Generic;

        public interface IMeasured { int Size(); }
        public class Measured : IMeasured, IDisposable { public int Size() => 3; public void Dispose() => EntryPoint.Disposed++; }
        public class Plain { public override string ToString() => "plain"; }
        public class Failure : Exception, IMeasured { public int Size() => 6; }

        public static class EntryPoint
        {
            public static int Disposed;
            private static readonly object s_plain = new Plain(), s_measured = new Measured();
            private static readonly IDisposable[] s_array = new IDisposable[1];
            private static readonly object[] s_objects = new IDisposable[1];
            private static readonly List<IDisposable> s_list = [];

            private static int Asked(object item)
            {
                var (sum, before) = (item is IDisposable ? 1 : 0, Disposed);
                if (item is IMeasured) sum += ((IMeasured)item).Size() * 10;
                using (item as IDisposable) sum += 100;
                return sum + (Disposed - before) * 1000;
            }

            private static int Stored(object item)
            {
                var before = Disposed;
                s_objects[0] = item;
                s_array[0] = (IDisposable)item;
                s_list.Clear();
                s_list.Add(s_array[0]);
                foreach (var stored in s_array) stored.Dispose();
                foreach (var stored in s_list) stored.Dispose();
                return Disposed - before;
            }

            private static int Constrained<T>(T item) where T : IMeasured => item.Size();
            private static int Caught(Exception error) { try { throw error; } catch (Exception caught) when (caught is IMeasured) { return ((IMeasured)caught).Size(); } catch (Exception) { return 0; } }
            private static bool Has<T>(object item) => item is T;
            private static int Cast<T>(object item) { try { return (T)item is null ? 1 : 2; } catch (InvalidCastException) { return 3; } }
            private static int Named<T>(object item) => typeof(T).Name.Length + (item.GetType() == typeof(T) ? 50 : 0);
            private static int Passed<T>(object item) => (Has<T>(item) ? 5 : 6) * 100 + Cast<T>(item) * 10 + Named<T>(item);
            private static int All(IMeasured item, Exception error) => Asked(item) + Stored(item) * 10_000 + Constrained<IMeasured>(item) * 100_000 + Caught(error) * 1_000_000;

            private static int Edit(int value) => value;

            public static int Run(int value) => Edit(value) + (value < 0 ? All((IMeasured)s_measured, new Failure()) + Asked(s_plain) + Passed<IMeasured>(s_plain) : 0);
        }
        """;

    // Calls through an interface that an edit adds need no number of it: they ask what type the object is of. What the interface extends, the
    // object converts to at once. The third edit is the first to ask whether an object is of the interface: one of the first edit's, one of
    // the same edit's and two from before. The fourth is served from that whole compile, and so is the last,
    // which brings an instantiation of a method that was there.
    private static readonly string[] AddedInterfaces =
    [
        " => value;",
        " { s_kept = new First(); INew made = value % 2 == 0 ? new First() : new Second(); return All(made, new Broken()) + Asked(s_kept) + made.Size(); }" + News,
        " { INew made = value % 2 == 0 ? new Second() : new First(); return All(made, new Broken()) + Doubled(made); }" + News + Doubled,
        " { s_kept ??= new First(); return AskedAll() + 10_000; }" + News + Doubled + Third,
        " { s_kept ??= new First(); return AskedAll() + 20_000; }" + News + Doubled + Third,
        " { s_kept ??= new First(); return AskedAll() + Constrained((INew)s_kept) * 10_000; }" + News + Doubled + Third,
    ];

    private const string News = "\n    private static object s_kept;\n    private interface INew : IDisposable, IMeasured { int Twice() => Size() * 2; }" +
        "\n    private sealed class First : INew { public int Size() => 5; public void Dispose() => Disposed++; }" +
        "\n    private sealed class Second : INew { public int Size() => 1; public int Twice() => 9; public void Dispose() => Disposed += 2; }" +
        "\n    private sealed class Broken : Exception, INew { public int Size() => 7; public void Dispose() { } }";

    private const string Doubled = "\n    private static int Doubled(INew made) => made.Twice();";
    private const string Third = "\n    private sealed class Third : INew { public int Size() => 8; public void Dispose() { } }" +
        "\n    private static int AskedAll() => One(s_kept) + One(new Third()) * 100 + One(s_plain) * 1000 + One(s_measured) * 1000;\n    private static int One(object item) => item is INew made ? Doubled(made) : 0;";

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAddedInterfaceIsCalledBeforeAnythingAsksForIt(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var compiles = CompileEdits(assets, target, AddedInterfaces, AskingSource, "Edit(int value)", stackTraces: false, fromLastCompile: false,
            served: [true, true, true, true, true]);

        AssertPatchedAsFresh(assets, target, compiles, programs.Run(assets.Directory, target, compiles[0], [.. compiles[1..].Select(static compile => compile.Patch!)], 3));
    }

    // The edit's own code only says which instantiation it calls. The methods that this brings ask, also one that another only passes its
    // type argument to. The first object is of the edit before, the second of the first program and the third of this edit.
    [Theory]
    [InlineData(WasmTarget.Wasm32, "(Has<INew>(item) ? 5 : 6)", true)]
    [InlineData(WasmTarget.Wasm32, "Cast<INew>(item)", true)]
    [InlineData(WasmTarget.Wasm32, "Named<INew>(item)", false)]
    [InlineData(WasmTarget.Wasm32, "Passed<INew>(item)", false)]
    [InlineData(WasmTarget.Wasm64, "(Has<INew>(item) ? 5 : 6)", true)]
    [InlineData(WasmTarget.Wasm64, "Cast<INew>(item)", true)]
    [InlineData(WasmTarget.Wasm64, "Named<INew>(item)", false)]
    [InlineData(WasmTarget.Wasm64, "Passed<INew>(item)", false)]
    public void AnExistingGenericMethodAsksAboutAnAddedInterface(WasmTarget target, string ask, bool served)
    {
        using var assets = TestAssets.Create();
        var asks = "\n    private static int Ask(object item) => " + ask + ";";
        string[] bodies =
        [
            " => value;",
            " { s_kept = new First(); return Asked(s_kept); }" + News,
            " { s_kept ??= new First(); return Ask(s_kept) + Ask(s_measured) * 1000 + Ask(new Second()) * 1_000_000; }" + News + asks,
        ];
        var compiles = CompileEdits(assets, target, bodies, AskingSource, "Edit(int value)", stackTraces: false, fromLastCompile: false, served: [true, served],
            reason: "compares a Type with typeof");

        AssertPatchedAsFresh(assets, target, compiles, programs.Run(assets.Directory, target, compiles[0], [.. compiles[1..].Select(static compile => compile.Patch!)], 3));
    }

    // Objects of the class are there, and their type's entry would have to change.
    [Fact]
    public void AClassThatGetsAnAddedInterfaceStartsTheApplicationAgain()
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        Compile(assets, memory, WasmTarget.Wasm32, AskingSource);

        var edit = Compile(assets, memory, WasmTarget.Wasm32, AskingSource.Replace("class Measured : IMeasured, IDisposable", "interface INew { } public class Measured : IMeasured, IDisposable, INew", StringComparison.Ordinal));

        Assert.Equal((false, null), (edit.Module.PatchedLastCompile, edit.Module.Patch));
        Assert.StartsWith(Program + " changed a type or member it had", edit.Module.RestartReason, StringComparison.Ordinal);
    }

    // The first edit only tests for the type. The second makes an object of it, which kept code calls.
    private static readonly string[] NamedBeforeMade =
    [
        " => value;",
        " { Names(value); return s_shapes[0] is Triangle ? 1 : 2; }" + Triangle,
        " { Show(new Triangle()); Names(value); return Sides(s_shapes[^1]); }" + Triangle,
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAddedTypeThatIsNamedFirstAnswersOnceItIsMade(WasmTarget target) => Reloads(target, NamedBeforeMade, RelationSource, "Edit(int value)");

    // A type an edit added is like any other once it is there: an override that a later edit gives it would not answer for its objects.
    [Fact]
    public void AnOverrideThatALaterEditGivesAnAddedTypeStartsTheApplicationAgain()
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        string[] bodies =
        [
            " => value;",
            " { Names(value); return s_shapes[0] is Late ? 1 : 4; }" + Late(""),
            " { Show(new Late()); return Sides(s_shapes[^1]) + 20; }" + Late(""),
            " => Sides(s_shapes[^1]) + 30;" + Late(" public override int Sides => 6;"),
        ];

        var compiles = bodies.Select(body => Compile(assets, memory, WasmTarget.Wasm32, Edited(RelationSource, "Edit(int value)", bodies, body))).ToArray();

        Assert.All(compiles[1..3], static compile => Assert.True(compile.Module.PatchedLastCompile, compile.Report));
        Assert.Null(compiles[3].Module.Patch);
        Assert.StartsWith(Program + " changed a type or member it had", compiles[3].Module.RestartReason, StringComparison.Ordinal);
    }

    private static string Late(string added) => "\n    private sealed class Late : Shape {" + added + " }";

    // Equality and hash codes have a case for each struct that an object can be of, and call the methods of its fields. The code that
    // makes the object is the edited method's, or a generic method's or type's that it gives the struct.
    [Theory]
    [InlineData(" { object boxed = new Added { At = value }; return Sides(boxed); }", "a struct that an edit added")]
    [InlineData(" => Sides(new Added { At = value });", "a struct that an edit added")]
    [InlineData(" { Added? maybe = new Added { At = value }; return Sides(maybe); }", "a struct that an edit added")]
    [InlineData(" => typeof(Added).Name.Length;", "a struct that an edit added")]
    [InlineData(" => new Added { At = value }.GetType().Name.Length;", "a struct that an edit added")]
    [InlineData(" => new Added { At = value }.ToString().Length;", "a struct that an edit added")]
    [InlineData(" => new Added { At = value }.GetHashCode() == new Added { At = value }.GetHashCode() ? 1 : 2;", "a struct that an edit added")]
    [InlineData(" => new Added { At = value }.Equals(new Added { At = value }) ? 1 : 2;", "a struct that an edit added")]
    [InlineData(" => Sides(Boxed(new Added { At = value }));\n    private static object Boxed<T>(T value) => value;", "a struct that an edit added")]
    [InlineData(" => $\"{new Added { At = value }}\".Length;", "a struct that an edit added")]
    [InlineData(" => new List<Added> { new Added { At = value } }.Contains(new Added { At = value }) ? 1 : 2;", "is new and has static fields or a static constructor")]
    [InlineData(" => new Dictionary<Added, int> { [new Added { At = value }] = 5 }[new Added { At = value }];", "is new and has static fields or a static constructor")]
    [InlineData(" => Mark.Second.ToString().Length;\n    private enum Mark { First, Second }", "Mark is new and is an enum")]
    public void AnEditThatCanMakeAnObjectOfAnAddedStructIsCompiledWhole(string body, string reason)
    {
        using var assets = TestAssets.Create();
        string[] bodies = [" => value + 50;", body + "\n    private struct Added : IShape { public int At; public int Sides => At; }"];
        var memory = new UnitStoreMemory();
        var source = Starting(RelationSource, bodies);
        var first = Compile(assets, memory, WasmTarget.Wasm32, source);
        var edit = Compile(assets, memory, WasmTarget.Wasm32, Edited(source, "Edit(int value)", bodies, bodies[1]));

        Assert.False(edit.Module.PatchedLastCompile);
        Assert.True(edit.Report.Contains(reason, StringComparison.Ordinal), edit.Report);
        AssertPatchedAsFresh(assets, WasmTarget.Wasm32, [Whole(first.Module), Whole(edit.Module)],
            programs.Run(assets.Directory, WasmTarget.Wasm32, Whole(first.Module), [edit.Module.Patch!], 3));
    }

    // The method that asks has a case for each type that carries the attribute, and the edit doesn't write it.
    [Theory]
    [InlineData("[Mark] private class Added { }", false)]
    [InlineData("[LaterMark] private class Added { }", false)]
    [InlineData("private class Added : Marked { }", false)]
    [InlineData("private class Added { [Mark] public int Number => 1; }", false)]
    [InlineData("[Other] private class Added { }", true)]
    [InlineData("private class Added { }", true)]
    public void AnAddedTypeWithAnAttributeTheProgramAsksForIsCompiledWhole(string added, bool served)
    {
        using var assets = TestAssets.Create();
        string[] bodies = [" => Asks(new Plain()) + value;", " => Asks(new Added()) + value * 2;\n    " + added];
        var source = $$"""
            using System;
            public static class EntryPoint
            {
                private class MarkAttribute : Attribute { }
                private sealed class LaterMarkAttribute : MarkAttribute { }
                private sealed class OtherAttribute : Attribute { }
                [Mark] private class Marked { }
                private class Plain { }
                private static readonly object s_marked = new Marked();
                private static int Asks(object item) => item.GetType().IsDefined(typeof(MarkAttribute), true) ? 100 : 200;
                private static int Edit(int value){{bodies[0]}}
                public static int Run(int value) => Edit(value) * 1000 + Asks(s_marked);
            }
            """;
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var memory = new UnitStoreMemory();
            var first = Compile(assets, memory, target, source);
            var edit = Compile(assets, memory, target, Edited(source, "Edit(int value)", bodies, bodies[1]));

            Assert.True(served == edit.Module.PatchedLastCompile, edit.Report);
            if (!served) Assert.Contains("MarkAttribute, which the program asks its types for", edit.Report, StringComparison.Ordinal);
            AssertClean(assets, target, edit.Module, Edited(source, "Edit(int value)", bodies, bodies[1]));
            AssertPatchedAsFresh(assets, target, [Whole(first.Module), Whole(edit.Module)],
                programs.Run(assets.Directory, target, Whole(first.Module), [edit.Module.Patch!], 3));
        }
    }

    // The edit between is compiled whole from what the last compile kept, and the next one still finds what the program asks for.
    [Fact]
    public void AnAttributeTheProgramAsksForIsKnownAfterAWholeCompile()
    {
        using var assets = TestAssets.Create();
        string[] bodies =
        [
            " => Asks(new Plain()) + value;",
            " { object boxed = new Small { At = value }; return Asks(boxed) + value * 2; }\n    private struct Small { public int At; }",
            " { object boxed = new Small { At = value }; return Asks(boxed) + Asks(new Added()); }\n    private struct Small { public int At; }\n    [Mark] private class Added { }",
        ];
        var source = $$"""
            using System;
            public static class EntryPoint
            {
                private sealed class MarkAttribute : Attribute { }
                private class Plain { }
                private static int Asks(object item) => item.GetType().IsDefined(typeof(MarkAttribute), true) ? 100 : 200;
                private static int Edit(int value){{bodies[0]}}
                public static int Run(int value) => Edit(value);
            }
            """;
        var memory = new UnitStoreMemory();

        var compiles = bodies.Select(body => Compile(assets, memory, WasmTarget.Wasm32, Edited(source, "Edit(int value)", bodies, body))).ToArray();

        Assert.All(compiles[1..], static compile => Assert.False(compile.Module.PatchedLastCompile, compile.Report));
        Assert.Contains("MarkAttribute, which the program asks its types for", compiles[2].Report, StringComparison.Ordinal);
        AssertPatchedAsFresh(assets, WasmTarget.Wasm32, [.. compiles.Select(static compile => Whole(compile.Module))],
            programs.Run(assets.Directory, WasmTarget.Wasm32, Whole(compiles[0].Module), [.. compiles[1..].Select(static compile => compile.Module.Patch!)], 3));
    }

    // The first edit brings the query, which no plans of the last whole compile's program have.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAttributeThatAnEditAsksForIsKnownToTheNext(WasmTarget target)
    {
        const string Later = "\n    private static int Later(object item) => item.GetType().IsDefined(typeof(MarkAttribute), true) ? 100 : 200;";
        using var assets = TestAssets.Create();
        string[] bodies =
        [
            " => value;",
            " => Later(new Plain()) + value * 2;" + Later,
            " => Later(new Plain()) + Later(new Added()) * 3 + value;" + Later + "\n    [Mark] private class Added { }",
        ];
        var source = $$"""
            using System;
            public static class EntryPoint
            {
                private sealed class MarkAttribute : Attribute { }
                [Mark] private class Marked { }
                private class Plain { }
                private static readonly object s_marked = new Marked();
                private static int Edit(int value){{bodies[0]}}
                public static int Run(int value) => Edit(value) + (s_marked is Plain ? 1 : 0) + (new Plain() is null ? 1 : 0);
            }
            """;
        var memory = new UnitStoreMemory();

        var compiles = bodies.Select(body => Compile(assets, memory, target, Edited(source, "Edit(int value)", bodies, body))).ToArray();

        Assert.False(compiles[2].Module.PatchedLastCompile, compiles[2].Report);
        Assert.All(compiles.Zip(bodies), pair => AssertClean(assets, target, pair.First.Module, Edited(source, "Edit(int value)", bodies, pair.Second)));
        AssertPatchedAsFresh(assets, target, [.. compiles.Select(static compile => Whole(compile.Module))],
            programs.Run(assets.Directory, target, Whole(compiles[0].Module), [.. compiles[1..].Select(static compile => compile.Module.Patch!)], 3));
    }

    // The edit adds the only override that answers a virtual call that only the base type's method did.
    private static string Overrides(string edit, string added = "") => $$"""
        {{added}}
        public class Base { public virtual int Number() => 1; }
        public sealed class Closed : Base { public override int Number() => 2; }
        public static class EntryPoint
        {
            private static Base s_base = new();
            private static readonly Closed s_closed = new();
            private static int Open() => s_base.Number();
            private static int Exact() => new Base().Number();
            private static int Sealed() => s_closed.Number();
            private static int Edit(int value) => {{edit}};
            public static int Run(int value) => Edit(value) * 1000 + Open() * 100 + Exact() * 10 + Sealed();
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAddedOverrideAnswersOnlyTheCallsThatReachIt(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var after = Overrides("(s_base = new Added()).Number()", "public class Added : Base { public override int Number() => 5; }");

        var running = Compile(assets, memory, target, Overrides("value"));
        var edit = Compile(assets, memory, target, after);

        Assert.True(edit.Module.PatchedLastCompile, edit.Report);
        Assert.Equal([3112, 5512], programs.Run(assets.Directory, target, running.Module, [edit.Module.Patch!], 3));
    }

    // The program's own code compares objects by their fields, also those of a struct that an edit adds, which the edit boxes.
    private static readonly string[] BoxedStructs =
    [
        " => value;",
        " { object one = new Pair { Text = Names(value)[2], Number = value }, same = new Pair { Text = Names(value)[2], Number = value }, other = new Pair { Number = value };" +
            " return (Same(one, same) ? 1 : 2) + (Same(one, other) ? 10 : 20) + one.ToString().Length * 100; }" + PairStruct,
        " { object one = new Pair { Text = Names(value)[1], Number = value }, same = new Pair { Text = Names(value)[1], Number = value };" +
            " return (Same(one, same) ? 3 : 4) + 1000; }" + PairStruct,
    ];

    private static readonly string BoxedStructSource = OrdinarySource.Replace("Edit(int value) => value;", "Edit(int value)" + BoxedStructs[0] + """

            private static bool Same(object one, object other) => one.Equals(other) && one.GetHashCode() == other.GetHashCode();
            private static string[] Names(int value) => [value.ToString(), value + "ab", value + "abc"];
        """, StringComparison.Ordinal).Replace("Edit(value) * 10", "(Edit(value) + (value < 0 && Same(Names(1)[0], Names(2)[0]) ? 1 : 0)) * 10", StringComparison.Ordinal);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAddedStructComparesLikeOneOfTheProgram(WasmTarget target) =>
        Reloads(target, BoxedStructs, BoxedStructSource, "Edit(int value)", fromLastCompile: false);

    // The code of RunClassConstructor lists the static constructors it can run, which an edit's own joins.
    private static readonly string[] RequestedStaticConstructors =
    [
        " => value;",
        " { Request(typeof(Counted)); return s_counted + 100; }\n    private static class Counted { static Counted() { s_counted += 5; } }",
        " => value + 200;\n    private static class Counted { static Counted() { s_counted += 5; } }",
    ];

    private static readonly string RequestedConstructorSource = OrdinarySource.Replace("Edit(int value) => value;", "Edit(int value)" + RequestedStaticConstructors[0] + """

            private static int s_counted, s_had;
            private static class Had { static Had() { s_had++; } }
            private static void Request(Type type) => System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle);
            private static int Requested() { Request(typeof(Had)); return s_had; }
        """, StringComparison.Ordinal).Replace("Edit(value) * 10", "(Edit(value) + Requested()) * 10", StringComparison.Ordinal);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAddedStaticConstructorRunsWhenAsked(WasmTarget target) =>
        Reloads(target, RequestedStaticConstructors, RequestedConstructorSource, "Edit(int value)", fromLastCompile: false);

    // The first edit only reads a static field of the class, which needs no number for it. Whoever has its Type can run its constructor.
    private const string Held = "\n    private static class Held { public static int Value = 1; static Held() { s_counted += 5; } }";

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAddedStaticConstructorRunsWhenALaterEditAsks(WasmTarget target) => Reloads(target,
        [RequestedStaticConstructors[0], " => value < 0 ? Held.Value : value + 1;" + Held, " { Request(typeof(Held)); return s_counted + 100; }" + Held], RequestedConstructorSource, "Edit(int value)");

    // An ordinary compile between two that the last one serves takes the numbers and layouts of the types over.
    private static readonly string[] AddedAroundAnOrdinaryCompile =
    [
        AddedTypes[0],
        AddedTypes[1],
        " { using var more = new More(); return ((Added)s_object ?? new Added(value)).Sum() + more.Number + 200; }" + Added(1) + MoreClass,
        " { var pair = new Pair { Text = Names(value)[2], Number = value }; using var more = new More();" +
            " return pair.Text.Length + ((Added)s_object ?? new Added(value)).Sum() + more.Number + 300; }" + Added(3) + PairStruct + MoreClass,
    ];

    private const string MoreClass = "\n    private sealed class More : IDisposable { public int Number = 4; public void Dispose() { Number = 0; } }";

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnOrdinaryCompileKeepsTheTypesEditsAdded(WasmTarget target) =>
        ReloadsUnderGcStress(target, AddedAroundAnOrdinaryCompile, AddedTypeSource, "Edit(int value)", fromLastCompile: false);

    // The first lambda of a class, whose class makes itself in a static constructor, one that throws, and one a method call runs.
    // NetWasm throws what the constructor threw, where desktop wraps it.
    private static readonly string[] AddedStaticConstructors =
    [
        " => value + (s_delegate == null ? 0 : 1);",
        " { Func<int, int> twice = x => x * 2; Names(7); return twice(value) + 100; }",
        " { s_delegate = x => x * 3 + Names(x)[1].Length; Names(7); return s_delegate(value) + Counted.Next() + 200; }" + Counted,
        " { var thrown = 0; for (var time = 0; time < 2; time++) { try { thrown += Failing.Number; } catch (InvalidOperationException failure)" +
            " { thrown += failure.Message.Length; } } return thrown + Counted.Next() * 0 + 300; }" + Counted + Failing,
        " => (s_delegate == null ? value * 3 + 3 : s_delegate(value)) + 400;" + Counted + Failing,
    ];

    private const string Counted = "\n    private static class Counted { private static int s_next; private static readonly string[] s_names; static Counted() { s_names = Names(3); s_next = 7; }" +
        " public static int Next() => s_names[2].Length + s_next; }";

    private const string Failing = "\n    private static class Failing { public static int Number; static Failing() { Number = 5; throw new InvalidOperationException(\"four\"); } }";

    private static readonly string StaticConstructorSource = OrdinarySource.Replace("Edit(int value) => value;", "Edit(int value)" + AddedStaticConstructors[0] + """

            private static Func<int, int> s_delegate;
            private static string[] Names(int value) => [value.ToString(), value + "ab", value + "abc"];
            private static int Same(int value) => value;
            private static int Thrown()
            {
                try { throw new InvalidOperationException("one"); }
                catch (TypeInitializationException failure) { return failure.InnerException.Message.Length; }
                catch (InvalidOperationException failure) { return failure.Message.Length; }
            }
        """, StringComparison.Ordinal).Replace("Edit(value) * 10", "(Edit(value) + (value < 0 ? Names(1).Length + Thrown() + (s_delegate = Same)(1) : 0)) * 10", StringComparison.Ordinal);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheLastCompileServesAnEditThatAddsAStaticConstructor(WasmTarget target) =>
        Reloads(target, AddedStaticConstructors, StaticConstructorSource, "Edit(int value)");

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void WhatStaticConstructorsAnEditAddsMakeOutlivesCollections(WasmTarget target) =>
        ReloadsUnderGcStress(target, AddedStaticConstructors, StaticConstructorSource, "Edit(int value)");

    // Only a whole compile decides a comparison with typeof that is in the edit, so a method of the program compares.
    // The runtime and typeof name the same object for an added type, whichever asks first, and through an ordinary compile, which
    // gives every type its object. The last edit names a type it never makes.
    private static readonly string[] NamesAddedTypes =
    [
        AddedTypes[0],
        " { s_object = new Added(value); return Same(s_object.GetType(), typeof(Added)) ? 100 : 101; }" + Added(1),
        " { s_type ??= s_object?.GetType() ?? typeof(Added); object box = new Pair(); return (Same(s_type, typeof(Added)) ? 200 : 201) + (Same(box.GetType(), typeof(Pair)) ? 0 : 2) +" +
            " (Same(typeof(Added), typeof(Pair)) ? 4 : 0) + (box is Pair ? 0 : 8); }" + Added(1) + PairStruct,
        " { using var more = new More(); object other = more; return (s_type == null || Same(s_type, typeof(Added)) ? 300 : 301) + (Same(other.GetType(), typeof(More)) ? 0 : 2) + more.Number; }" +
            Added(1) + PairStruct + MoreClass,
        " { var type = typeof(Unmade); object other = new Pair(); return (Same(type, other.GetType()) ? 401 : 400) + (s_type == null || Same(s_type, typeof(Added)) ? 0 : 2); }" +
            Added(1) + PairStruct + MoreClass + "\n    private sealed class Unmade { public int Number; }",
    ];

    private static readonly string NamedTypeSource = AddedTypeSource.Replace("private static object s_object;",
        "private static object s_object;\n    private static Type s_type;\n    private static bool Same(Type first, Type second) => first == second;", StringComparison.Ordinal);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAddedTypeHasOneTypeObject(WasmTarget target) =>
        ReloadsUnderGcStress(target, NamesAddedTypes, NamedTypeSource, "Edit(int value)", fromLastCompile: false);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheLastCompileServesAnEditThatNamesATypeItAdds(WasmTarget target) =>
        Reloads(target, [NamesAddedTypes[0], NamesAddedTypes[1],
            " { s_object ??= new Added(value); return (Same(s_object.GetType(), typeof(Added)) ? 200 : 201) + (Same(typeof(Added), typeof(More)) ? 4 : 0); }" + Added(1) + MoreClass], NamedTypeSource, "Edit(int value)");

    // Only a delegate an earlier edit made still reaches the method the last one changes, which boxes a struct it adds, so
    // that an ordinary compile serves it.
    private static readonly string[] KeptTargets =
    [
        Lambdas[0],
        " { s_delegate = s_scale.By; return s_delegate(value) + 100; }" + Scale(7),
        " => (s_delegate == null ? value * 9 : s_delegate(value)) + ((Added)Boxed(new Added { Number = 200 })).Number;" + Scale(9) + BoxedStruct,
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
        bool stackTraces, bool fromLastCompile, bool hasWorld = false, bool[]? served = null, string reason = "")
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
        if (served is not null) Assert.All(compiles[1..].Zip(served), static pair => Assert.True(pair.First.Module.PatchedLastCompile == pair.Second, pair.First.Report));
        Assert.All(compiles[1..].Where(static compile => !compile.Module.PatchedLastCompile), compile => Assert.Contains(reason, compile.Report, StringComparison.Ordinal));
        Assert.All(compiles[1..], compile => Assert.True(compile.Module.Patch is not null, compile.Report));
        Assert.All(compiles.Zip(bodies), pair => AssertClean(assets, target, pair.First.Module, Edited(source, edited, bodies, pair.Second), stackTraces, hasWorld));
        return [.. compiles.Select(compile => Whole(compile.Module))];
    }

    // A served build that starts gives what the last compile's facts say, which are the running program's too. Only a compile that
    // knows no other build tells what the source says.
    private void AssertClean(TestAssets assets, WasmTarget target, ModuleCompilationResult served, string source, bool stackTraces = false, bool hasWorld = false)
    {
        if (!served.PatchedLastCompile) return;
        var clean = Compile(assets, new(), target, source, stackTraces, hasWorld).Module;
        Assert.False(clean.PatchedLastCompile);
        Assert.Equal(Execute(assets, target, Whole(clean)), Execute(assets, target, Whole(served)));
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
        RuntimeCollector? collector = null, TakenProgramNumbers? whole = null)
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
        var parts = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory);
        if (whole is not null) parts.Replace(ServiceDescriptor.Singleton<IEarlyCutoffPreconditions>(new WholeCompiles())).Replace(ServiceDescriptor.Singleton<IProgramNumbersReader>(whole));
        using var services = parts.BuildServiceProvider();
        var module = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
        return (module, memory.InputReport(Program) ?? "");
    }

    private sealed class WholeCompiles : IEarlyCutoffPreconditions
    {
        public string Unmet(CompilationInputObservation observation) => "the test compares with a whole compile";
    }
}
