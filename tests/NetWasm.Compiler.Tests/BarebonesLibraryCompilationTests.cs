// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Xml.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.Barebones.Exceptions;
using NetWasm.Compiler.Tests.BarebonesPrograms;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.BarebonesLibraryProgram;

namespace NetWasm.Compiler.Tests;

// What the System library of a barebones program has beside what C# itself needs. Its results are those of desktop .NET.
public sealed class BarebonesLibraryCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O2, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Os, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void ProgramsReturnWhatTheyReturnOnDesktop(FinalWasmOptimization optimization, WasmTarget target)
    {
        AssertSame(nameof(BarebonesTuples), BarebonesTuples.Run, Inputs(BarebonesTuples.Count, 9), optimization, target);
        AssertSame(nameof(BarebonesTexts), BarebonesTexts.Run, Inputs(BarebonesTexts.Count), optimization, target);
        AssertSame(nameof(BarebonesRecords), BarebonesRecords.Run, Inputs(BarebonesRecords.Count), optimization, target);
        AssertSame(nameof(BarebonesSpans), BarebonesSpans.Run, Inputs(BarebonesSpans.Count), optimization, target);
        AssertSame(nameof(BarebonesOrder), BarebonesOrder.Run, Inputs(BarebonesOrder.Count), optimization, target);
        AssertSame(nameof(BarebonesNumbers), BarebonesNumbers.Run, Inputs(BarebonesNumbers.Count), optimization, target);
        AssertSame(nameof(BarebonesCollections), BarebonesCollections.Run, Inputs(BarebonesCollections.Count), optimization, target);
        AssertSame(nameof(BarebonesBuiltText), BarebonesBuiltText.Run, Inputs(BarebonesBuiltText.Count), optimization, target);
    }

    // Two literals with the same text are one object, so this compares one with a copy.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TextsAreComparedByTheirCharacters(FinalWasmOptimization optimization)
    {
        const string Source = """
            public static unsafe class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int change)
                {
                    string text = "characters";
                    long* copy = stackalloc long[8];
                    void* from = *(void**)&text;
                    for (int i = 0; i < 4 + 4 + 2 * 10; i++) ((byte*)copy)[i] = ((byte*)from)[i];
                    ((char*)copy)[4 + 9] = (char)change;
                    string other = *(string*)&copy;
                    return (text == other ? 1 : 0) + (text != other ? 10 : 0) + ((object)text == other ? 100 : 0);
                }
            }
            """;
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();

        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesCopy", Source, library), [library], optimization);

        Assert.Equal("1", BarebonesModule.Run(compiled, assets.Directory, 's'));
        Assert.Equal("10", BarebonesModule.Run(compiled, assets.Directory, 't'));
    }

    // The program's own static data may follow a record's type, as Next<Row>.Value does. The type is still no object of another class.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ARecordsTypeIsOfNoClassWhateverFollowsIt(WasmTarget target)
    {
        const string Source = """
            public record Row(int Id) { public System.Type Type => EqualityContract; }
            public static class Next<T> { public static byte Value; }
            public static unsafe class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input)
                {
                    Next<Row>.Value = (byte)input;
                    var type = new Row(input).Type;
                    return **(int**)&type + (type == new Row(2).Type ? 1 : 0);
                }
            }
            """;
        using var assets = TestAssets.Create();

        // Static data is in the order of the assemblies' names.
        var compiled = Compile(assets, "ZBarebonesRecordType", Source, FinalWasmOptimization.O0, target);

        Assert.Equal(["1"], BarebonesModule.Call(compiled, assets.Directory, ["run", 1]).Results);
    }

    // What C# writes for a record and the program does not call is no error, and what it calls is one.
    [Theory]
    [InlineData("new Row(input).ToString() == null ? 1 : 0", "text made at run time")]
    [InlineData("(new Row(input) with { Id = 2 }).Id", "`with` on the record class Row")]
    [InlineData("new Named(new Plain { Value = input }) == new Named(default) ? 1 : 0", "boxing Plain")]
    [InlineData("((Color)input).Equals(Color.Red) ? 1 : 0", "boxing Color (to compare values of an enum, use ==)")]
    [InlineData("new Plain().GetHashCode()", "unless it implements IEquatable<Plain>")]
    [InlineData("new Shape().ToString() == null ? 1 : 0", "text made at run time")]
    [InlineData("typeof(Row) == null ? 1 : 0", "typeof")]
    [InlineData("System.Collections.Generic.EqualityComparer<int>.Default == null ? 1 : 0", "a comparer object")]
    public void WhatARecordCannotDoIsAnErrorWhereTheProgramAsksForIt(string expression, string message)
    {
        var source = $$"""
            public record Row(int Id);
            public struct Plain { public int Value; }
            public enum Color { Red }
            public record struct Named(Plain Plain);
            public class Shape;
            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) => {{expression}};
            }
            """;
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var program = assets.CompileSourceWithoutCoreLib("BarebonesRow", source, library);

        var failure = Assert.Throws<CompilerException>(() => BarebonesModule.Compile(program, [library], FinalWasmOptimization.O3));

        Assert.Equal(DiagnosticCode.BarebonesConstruct, failure.Diagnostic.Code);
        Assert.Contains(message, failure.Diagnostic.Message, StringComparison.Ordinal);
    }

    // The hash of the value it holds, an enum's too, and 0 without one.
    [Fact]
    public void ANullableValueHashesAsOnDesktop()
    {
        const string Source = """
            public enum Color : long { Red }
            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "number")]
                public static int Number(int input) => (input == 0 ? null : (int?)input).GetHashCode();

                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "color")]
                public static int Named(int input) => (input == 0 ? null : (Color?)((long)input << 32 | 5)).GetHashCode();
            }
            """;
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();

        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesNullableHash", Source, library), [library], FinalWasmOptimization.Oz);

        Assert.Equal([$"{((int?)7).GetHashCode()}", "0", $"{((long?)(7L << 32 | 5)).GetHashCode()}", "0"],
            BarebonesModule.Call(compiled, assets.Directory, ["number", 7], ["number", 0], ["color", 7], ["color", 0]).Results);
    }

    // A type that grows with each call has no last instance. The first ones are compiled, and the call past them throws.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ACallThatGrowsItsTypeWithoutEndThrowsWhereItIsCut(FinalWasmOptimization optimization)
    {
        const string Source = """
            public struct Wrapped<T> { public T Value; }
            public static class Exports
            {
                private static int Depth<T>(T value, int left) => left == 0 ? 0 : 1 + Depth(new Wrapped<T> { Value = value }, left - 1);

                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input)
                {
                    try { return Depth(1, input); }
                    catch (System.Exception error) { return error.Message.Length > 0 ? -1 : -2; }
                }
            }
            """;
        using var assets = TestAssets.Create();

        var compiled = Compile(assets, "BarebonesGrowth", Source, optimization);

        Assert.Equal(["2", "-1"], BarebonesModule.Call(compiled, assets.Directory, ["run", 2], ["run", 50]).Results);
    }

    // Where .NET throws, the program stops, and asks for no support of exceptions and no memory for it.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AFailedCheckOfASpanStopsTheProgram(FinalWasmOptimization optimization)
    {
        const string Source = """
            using System;
            using System.Runtime.InteropServices;
            public static class Exports
            {
                private static readonly int[] s_values = [1, 2, 3, 4];
                [UnmanagedCallersOnly(EntryPoint = "index")] public static int Index(int at) => s_values.AsSpan()[at];
                [UnmanagedCallersOnly(EntryPoint = "slice")] public static int Slice(int at) => s_values.AsSpan().Slice(at).Length;
                [UnmanagedCallersOnly(EntryPoint = "part")] public static int Part(int at) => s_values.AsSpan(at, 2).Length;
                [UnmanagedCallersOnly(EntryPoint = "range")] public static int Range(int at) => s_values.AsSpan()[at..3].Length;
                [UnmanagedCallersOnly(EntryPoint = "end")] public static int End(int at) => s_values.AsSpan()[new Index(at, fromEnd: true)];
                [UnmanagedCallersOnly(EntryPoint = "copy")]
                public static int Copy(int length) { Span<int> small = stackalloc int[2]; s_values.AsSpan(0, length).CopyTo(small); return small[0]; }
            }
            """;
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesChecks", Source, optimization);

        var results = BarebonesModule.Call(compiled, assets.Directory,
            ["index", 3], ["index", 4], ["index", -1], ["slice", 4], ["slice", 5], ["part", 2], ["part", 3], ["range", 3], ["range", 4],
            ["end", 4], ["end", 5], ["end", -1], ["copy", 2], ["copy", 3]).Results;

        Assert.Equal(["4", "trap", "trap", "0", "trap", "2", "trap", "0", "trap", "1", "trap", "trap", "1", "trap"], results);
        const byte Tags = 13;
        Assert.DoesNotContain(Tags, BarebonesModule.Sections(compiled.ApplicationModule));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TheTypeOfANullStopsTheProgramAndAMaybeNullIsOfNone(FinalWasmOptimization optimization)
    {
        const string Source = """
            using System.Runtime.InteropServices;
            public sealed class Shape { }
            public static class Exports
            {
                private static Shape Of(int there) => there == 0 ? null : new Shape();
                [UnmanagedCallersOnly(EntryPoint = "is")] public static int Is(int there) => Of(there).GetType() == typeof(Shape) ? 1 : 0;
                [UnmanagedCallersOnly(EntryPoint = "isNot")] public static int IsNot(int there) => Of(there).GetType() != typeof(Shape) ? 1 : 0;
                [UnmanagedCallersOnly(EntryPoint = "maybeIs")] public static int MaybeIs(int there) => Of(there)?.GetType() == typeof(Shape) ? 1 : 0;
                [UnmanagedCallersOnly(EntryPoint = "maybeIsNot")] public static int MaybeIsNot(int there) => Of(there)?.GetType() != typeof(Shape) ? 1 : 0;
            }
            """;
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesMaybeTypes", Source, optimization);

        var results = BarebonesModule.Call(compiled, assets.Directory,
            ["is", 1], ["is", 0], ["isNot", 1], ["isNot", 0], ["maybeIs", 1], ["maybeIs", 0], ["maybeIsNot", 1], ["maybeIsNot", 0]).Results;

        Assert.Equal(["1", "trap", "0", "trap", "1", "0", "0", "1"], results);
    }

    // A failed check of the library is one that no program catches.
    [Fact]
    public void EveryThrowOfTheLibraryStopsTheProgram()
    {
        using var assets = TestAssets.Create();
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        using var lease = services.GetRequiredService<IMetadataCompilationLoader>().Load(assets.CompileBarebonesLibrary(), []);
        var bodies = MetadataCompilationTestActors.MethodBodies(lease.Snapshot);
        var stopper = new LibraryThrowStopper(new BranchTargetFinder());

        var throwing = lease.Snapshot.Methods.Where(static method => method.HasBody)
            .Select(method => stopper.Rewrite(bodies.ReadMethodBody(method)))
            .Where(static body => body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Throw)).ToArray();

        Assert.NotEmpty(throwing);
        Assert.DoesNotContain(throwing, static body =>
            body.Instructions.Any(static instruction => instruction is { Operation: CilOperation.Throw, Operand: not CilOperand.NeverRuns }));
    }

    // C# puts the values of a span in the method's own memory, and would otherwise make an array that no one deletes.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TheValuesOfASpanAreNotAnArray(FinalWasmOptimization optimization)
    {
        const string Source = """
            using System;
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;
            [InlineArray(4)] public struct Four { private int _first; }
            public static class Exports
            {
                [DllImport("counting")] private static extern int count();
                private static int Sum(params ReadOnlySpan<int> values) { int sum = 0; foreach (int value in values) sum += value; return sum; }
                [UnmanagedCallersOnly(EntryPoint = "expression")]
                public static int Expression(int input) { Span<int> values = [input, 2, input]; values[1] += input; return Sum(values) * 10 + count(); }
                [UnmanagedCallersOnly(EntryPoint = "arguments")] public static int Arguments(int input) => Sum(input, 5, input) * 10 + count();
                [UnmanagedCallersOnly(EntryPoint = "texts")]
                public static int Texts(int input) { ReadOnlySpan<string> texts = ["a", "bcd"]; return texts[input].Length * 10 + count(); }
                [UnmanagedCallersOnly(EntryPoint = "own")]
                public static int Own(int input) { Four four = default; four[input] = 7; ((Span<int>)four)[3] += 2; return Sum(four) * 10 + count(); }
            }
            """;
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesSpanValues", Source, optimization);

        var results = BarebonesModule.Call(compiled, assets.Directory,
            ["expression", 3], ["arguments", 3], ["texts", 1], ["own", 0], ["own", 3], ["own", 4]).Results;

        Assert.Equal(["110", "110", "30", "90", "90", "trap"], results);
    }

    // An array of a derived class is not an array of its base that the program may write to.
    [Fact]
    public void ASpanOfAnArrayOfADerivedClassStops()
    {
        const string Source = """
            using System;
            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int derived)
                {
                    object[] array = derived == 0 ? new object[3] : new string[3];
                    return new Span<object>(array).Length;
                }
            }
            """;
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesVariance", Source, FinalWasmOptimization.O3);

        Assert.Equal("3", BarebonesModule.Run(compiled, assets.Directory, 0));
        Assert.Equal("trap", BarebonesModule.Run(compiled, assets.Directory, 1));
    }

    [Theory]
    [InlineData("s_text.AsSpan().ToString().Length", "write new string(span)")]
    [InlineData("s_text.AsSpan().ToArray().Length", "create it with new, and copy the span into it")]
    [InlineData("s_text.GetType() == null ? 1 : 0", "GetType()")]
    [InlineData("((object)s_text).GetType() == ((object)\"b\").GetType() ? 1 : 0", "GetType()")]
    public void WhatASpanCannotDoIsAnErrorThatNamesTheOtherWay(string expression, string message)
    {
        var source = $$"""
            using System;
            public static class Exports
            {
                private static readonly string s_text = "a";
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) => {{expression}};
            }
            """;
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var program = assets.CompileSourceWithoutCoreLib("BarebonesSpanErrors", source, library);

        var failure = Assert.Throws<CompilerException>(() => BarebonesModule.Compile(program, [library], FinalWasmOptimization.O3));

        Assert.Equal(DiagnosticCode.BarebonesConstruct, failure.Diagnostic.Code);
        Assert.Contains(message, failure.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("new Span<Plain>(new Plain[input]).Sort()", "implement IComparable<T>, or give the call a comparer")]
    [InlineData("Array.Sort(new string[input])", "implement IComparable<T>, or give the call a comparer")]
    [InlineData("new Span<int>(new int[input]).Sort(System.Collections.Generic.Comparer<int>.Default)", "a comparer object")]
    public void WhatHasNoOrderIsAnErrorWhereTheProgramSortsIt(string statement, string message)
    {
        var source = $$"""
            using System;
            public struct Plain { public int Value; }
            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static void Run(int input) => {{statement}};
            }
            """;
        using var assets = TestAssets.Create();

        var failure = Assert.Throws<CompilerException>(() => Compile(assets, "BarebonesUnordered", source, FinalWasmOptimization.O3));

        Assert.Equal(DiagnosticCode.BarebonesConstruct, failure.Diagnostic.Code);
        Assert.Contains(message, failure.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("text.TryWrite($\"{(System.DayOfWeek)input}\", out _)", "write an enum as a number")]
    [InlineData("text.TryWrite($\"{new Plain { Value = input }}\", out _)", "the other types part by part")]
    [InlineData("System.Text.Unicode.Utf8.TryWrite(new Span<byte>(new byte[9]), $\"{new Plain()}\", out _)", "the other types part by part")]
    public void WhatHasNoTextIsAnErrorWhereTheProgramWritesIt(string expression, string message)
    {
        var source = $$"""
            using System;
            namespace System { public enum DayOfWeek { Sunday } }
            public struct Plain { public int Value; }
            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) { Span<char> text = stackalloc char[9]; return {{expression}} ? 1 : 0; }
            }
            """;
        using var assets = TestAssets.Create();

        var failure = Assert.Throws<CompilerException>(() => Compile(assets, "BarebonesUnwritten", source, FinalWasmOptimization.O3));

        Assert.Equal(DiagnosticCode.BarebonesConstruct, failure.Diagnostic.Code);
        Assert.Contains(message, failure.Diagnostic.Message, StringComparison.Ordinal);
    }

    // .NET throws in each of these.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void WhatIsNotANumberOrAFormatStopsTheProgram(FinalWasmOptimization optimization)
    {
        const string Source = """
            using System;
            using System.Runtime.InteropServices;
            public static class Exports
            {
                private static readonly string[] s_texts = ["12", "x", "", "D3", "C2", "0.0", "Z"];
                [UnmanagedCallersOnly(EntryPoint = "integer")] public static int Integer(int at) => int.Parse(s_texts[at]);
                [UnmanagedCallersOnly(EntryPoint = "floating")] public static int Floating(int at) => (int)double.Parse(s_texts[at]);
                [UnmanagedCallersOnly(EntryPoint = "format")]
                public static int Format(int at) { Span<char> text = stackalloc char[20]; return 7.TryFormat(text, out int written, s_texts[at]) ? written : -1; }
                [UnmanagedCallersOnly(EntryPoint = "fixed")]
                public static int Fixed(int at) { Span<char> text = stackalloc char[20]; return 7.5.TryFormat(text, out int written, s_texts[at]) ? written : -1; }
                [UnmanagedCallersOnly(EntryPoint = "random")]
                public static int Drawn(int below) { var random = new Random(1); int value = random.Next(below); NetWasm.Memory.Delete(random); return value; }
            }
            """;
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesNumberChecks", Source, optimization);

        var results = BarebonesModule.Call(compiled, assets.Directory,
            ["integer", 0], ["integer", 1], ["integer", 2], ["floating", 0], ["floating", 1], ["floating", 2],
            ["format", 2], ["format", 3], ["format", 4], ["format", 5], ["fixed", 2], ["fixed", 4], ["fixed", 6],
            ["random", 100], ["random", 0], ["random", -1]).Results;

        Assert.Equal(["12", "trap", "trap", "12", "trap", "trap", "1", "3", "trap", "trap", "3", "trap", "trap", "24", "0", "trap"], results);
    }

    // An empty one too, where .NET returns the one empty string.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AStringMadeFromASpanIsTheProgramsToDelete(FinalWasmOptimization optimization)
    {
        const string Source = """
            using System;
            using System.Runtime.InteropServices;
            using NetWasm;
            public static class Exports
            {
                [DllImport("counting")] private static extern int count();
                [UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int length)
                {
                    string text = new string("characters".AsSpan(0, length));
                    int result = count() * 100 + text.Length * 1000 + (length > 1 ? text[1] - 'a' : 0);
                    text.Delete();
                    return result * 10 + count();
                }
            }
            """;
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesNewText", Source, optimization);

        Assert.Equal(["31070", "1000", "101070", "trap"],
            BarebonesModule.CallTogether(compiled, assets.Directory, ["run", 3], ["run", 0], ["run", 10], ["run", 11]).Results);
    }

    // A record, a tuple and what C# writes for them cost nothing that the program does not ask for.
    [Theory]
    [InlineData("public sealed record Row(int Id);", "public sealed class Row(int id) { public int Id { get; } = id; }",
        "Row row = new Row(input); return row.Id;")]
    [InlineData("public record struct Row(int Id, int Next);", "public struct Row(int id, int next) { public int Id { get; set; } = id; public int Next { get; set; } = next; }",
        "Row row = new Row(input, 2); return row.Id * row.Next;")]
    [InlineData("public static class Row { public static (int Low, int High) Of(int value) => (value - 1, value + 1); }",
        "public struct Two(int low, int high) { public int Low = low, High = high; } public static class Row { public static Two Of(int value) => new Two(value - 1, value + 1); }",
        "var row = Row.Of(input); return row.Low * row.High;")]
    public void WhatTheProgramDoesNotUseAddsNothing(string brief, string plain, string body)
    {
        using var assets = TestAssets.Create();
        byte[] Module(string declaration) => Compile(assets, "BarebonesPlain", declaration + $$"""

            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) { {{body}} }
            }
            """, FinalWasmOptimization.Oz).ApplicationModule;

        Assert.Equal(Module(plain), Module(brief));
    }

    // CompileBarebonesLibrary compiles them here, as every test's core library does there.
    [Fact]
    public void TheSharedFilesAreTheCoreLibrarysOwn()
    {
        using var assets = TestAssets.Create();
        var sources = Path.Combine(assets.Root, "src");
        var shared = XDocument.Load(Path.Combine(sources, "NetWasm.Barebones", "NetWasm.Barebones.csproj")).Descendants("Compile")
            .Select(static file => file.Attribute("Include")!.Value.Split('/'))
            .Where(static file => file[^1] != "TrapRuntime.cs").ToArray(); // Only a barebones program calls it.
        var coreLibrary = XDocument.Load(Path.Combine(sources, "NetWasm.CoreLib", "NetWasm.CoreLib.csproj")).Descendants("Compile")
            .Select(static file => file.Attribute("Include")?.Value).ToHashSet();

        Assert.NotEmpty(shared);
        Assert.All(shared, file =>
        {
            Assert.Equal(["..", "NetWasm.CoreLib"], file[..2]);
            Assert.Contains(string.Join('/', file[2..]), coreLibrary);
        });
    }
}
