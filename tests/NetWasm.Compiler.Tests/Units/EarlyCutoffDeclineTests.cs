// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json.Nodes;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Tests.Symbols;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// The early cutoff patches the last compile's module only when it can prove the result is
// the full compile's; each premise it cannot prove declines it, and the compile then runs
// in full. Either way the module is the one a plain compile gives.
public sealed class EarlyCutoffDeclineTests
{
    private const string Plain = """
        public static class EntryPoint
        {
            public static int Run(int input) => Twice(input) + 1;

            private static int Twice(int value) => value * 2;
        }
        """;

    // Check allocates and throws on every path, so it collects only on its way out and Run publishes nothing around the
    // call; the edit lets it return after allocating, with the same allocation, names and throw.
    private const string ThrowsOnly = """
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                Check(input);
                return input + 1;
            }

            private static void Check(int value)
            {
                var failure = new System.ArgumentException("large");
                if (value > 50) throw failure;
                throw failure;
            }
        }
        """;

    // Kind holds back its equal arm until the program can make string's Type object, which only the whole program tells.
    private const string Compares = """
        public static class EntryPoint
        {
            public static int Run(int input) => Kind(input > 5 ? typeof(int) : typeof(long)) + input;

            // A named type (typeof of a primitive is never held back) and an arm that calls, so the comparison keeps
            // its branch (a conditional of two numbers becomes a select).
            private static int Kind(System.Type type) => type == typeof(Marker) ? Named() : 2;

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int Named() => 1;
        }

        public sealed class Marker;
        """;

    private const string Filtered = """
        public static class EntryPoint
        {
            public static int Run(int input) => Filtered(input);

            private static int Filtered(int input)
            {
                try
                {
                    return input > 50 ? throw new System.ArgumentException("large") : input + 1;
                }
                catch (System.ArgumentException) when (input > 60)
                {
                    return -1;
                }
            }
        }
        """;

    private const string Guarded = """
        public static class EntryPoint
        {
            public static int Run(int input) => Guarded(input);

            private static int Guarded(int input)
            {
                try
                {
                    return checked(input * 1000);
                }
                catch (System.OverflowException)
                {
                    return -1;
                }
            }
        }
        """;

    // Two guarded regions side by side; the edit nests the second in the first, which keeps
    // what the method adds (the same regions and catch types) but not its exception groups.
    private const string Siblings = """
        public static class EntryPoint
        {
            public static int Run(int input) => Guarded(input);

            private static int Guarded(int input)
            {
                var total = 0;
                try { total += checked(input * 1000); } catch (System.OverflowException) { total -= 1; }
                try { total += checked(input * 2000); } catch (System.OverflowException) { total -= 2; }
                return total;
            }
        }
        """;

    private const string Nested = """
        public static class EntryPoint
        {
            public static int Run(int input) => Guarded(input);

            private static int Guarded(int input)
            {
                var total = 0;
                try
                {
                    total += checked(input * 1000);
                    try { total += checked(input * 2000); } catch (System.OverflowException) { total -= 2; }
                }
                catch (System.OverflowException) { total -= 1; }
                return total;
            }
        }
        """;

    private const string References = """
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                int first = input, second = input;
                Touch(ref first, ref second);
                return first + second + Loop(ref first, input & 3);
            }

            private static void Touch(ref int first, ref int second)
            {
                first = 7;
            }

            private static int Loop(ref int value, int count) => count > 0 ? Loop(ref value, count - 1) : value + 1;
        }
        """;

    private const string Generic = """
        public static class EntryPoint
        {
            public static int Run(int input) => Echo(input, input) + Echo("text", input).Length;

            private static T Echo<T>(T value, int count)
            {
                if (count > 1) return value;
                return value;
            }
        }
        """;

    private const string Sites = """
        public interface IShape { int Area(); }
        public sealed class Square(int side) : IShape { public int Area() => side * side; }

        public static class EntryPoint
        {
            public static int Run(int input) => Measure(new Square(input), input);

            private static int Measure(IShape shape, object value) => (value is int ? 1 : 0) + shape.Area();
        }
        """;

    private const string Unboxed = """
        public struct Marker { public int Value; }

        public static class EntryPoint
        {
            public static int Run(int input) => Measure(new Marker { Value = input }, input);

            private static int Measure(object value, int input) => (value is Marker ? 1 : 0) + Unboxes(value, input);

            private static int Unboxes(object value, int input) => ((Marker)value).Value + input;
        }
        """;

    private static readonly string UnboxedAlone = Unboxed.Replace("value is Marker ? 1 : 0", "value is null ? 1 : 0", StringComparison.Ordinal);

    // Virtual calls, dispatched by receiver flow: each field holds one allocated shape, and each call's targets are the
    // shapes that reach it.
    private const string Dispatched = """
        public abstract class Shape { public abstract int Area(); }
        public sealed class Square : Shape { public override int Area() => 4; }
        public sealed class Circle : Shape { public override int Area() => 3; }
        public static class EntryPoint
        {
            private static Shape First = null!;
            private static Shape Second = null!;

            public static int Run(int input)
            {
                Fill();
                return Measure(input) * 10 + First.Area();
            }

            private static void Fill()
            {
                First = new Square();
                Second = new Circle();
            }

            private static int Measure(int input)
            {
                var scaled = input;
                return Second.Area() + scaled + 1;
            }
        }
        """;

    // A generic virtual call, dispatched by receiver flow.
    // Every kind of site receiver flow answers in one method: an interface call and a virtual call on locals, a generic
    // virtual call, a delegate stored in a field and invoked, a type test and a cast.
    private const string Mixed = """
        using System;
        public interface IShape { int Area(); }
        public abstract class Shape : IShape { public abstract int Area(); public abstract T Echo<T>(T value); }
        public sealed class Square : Shape { public override int Area() => 4; public override T Echo<T>(T value) => value; }
        public sealed class Circle : Shape { public override int Area() => 3; public override T Echo<T>(T value) => value; }
        public static class EntryPoint
        {
            private static Shape First = null!;
            private static IShape Second = null!;
            private static Func<int, int> Twice = null!;

            public static int Run(int input)
            {
                First = new Square();
                Second = new Circle();
                Twice = value => value * 2;
                return Measure(input);
            }

            private static int Measure(int input)
            {
                var offset = input;
                Shape shape = First;
                IShape other = Second;
                var total = shape.Area();
                total += other.Area();
                total += shape.Echo(offset);
                total += Twice(offset);
                total += other is Square ? 100 : 0;
                total += ((Shape)other).Area();
                return total;
            }
        }
        """;

    // A virtual call on a value only null reaches (nothing the program allocates implements it) and GetType() of a value
    // the program allocates one type for.
    private const string Reduced = """
        public abstract class Shape { public abstract int Area(); }
        public sealed class Square : Shape { public override int Area() => 4; }
        public abstract class Unused { public abstract int Size(); }
        public static class EntryPoint
        {
            private static Shape First = null!;
            private static System.Type Expected = null!;

            public static int Run(int input)
            {
                First = new Square();
                Expected = typeof(Square);
                return Measure(input, null);
            }

            private static int Measure(int input, Unused? never)
            {
                var offset = input;
                var total = First.Area() + offset;
                if (input > 1000) total += never!.Size();
                total += First.GetType() == Expected ? 1 : 0;
                return total;
            }
        }
        """;

    private const string Flowed = """
        public abstract class Shape { public abstract T Echo<T>(T value); }
        public sealed class Square : Shape { public override T Echo<T>(T value) => value; }
        public static class EntryPoint
        {
            private static readonly Shape Value = new Square();
            public static int Run(int input) => Value.Echo(input) + 1;
        }
        """;

    // A field whose only store puts back its default: Run's load of it folds to 0.
    private const string DefaultStore = """
        public static class EntryPoint
        {
            public static int Flag;

            public static int Run(int input)
            {
                Reset();
                return Flag != 0 ? input * 2 : input + 1;
            }

            private static void Reset() { Flag = 0; }
        }
        """;

    // A field of a generic type nothing writes: every load of it folds to its default. Its owner has a static
    // constructor, so a folded load still takes the field's address to run it, and a method names the field the same
    // way whether it reads it folded or writes it.
    private const string GenericCounter = """
        public static class Holder<T>
        {
            public static int Seen;
            public static int Count;
            static Holder() => Seen = 1;
        }
        public static class EntryPoint
        {
            public static int Run(int input) => Read() + Touch(input) + Holder<int>.Seen;

            private static int Read() => Holder<int>.Count;

            private static int Touch(int value) => value + Holder<int>.Count;
        }
        """;

    // A field of a generic type nothing writes, read by the method the edit changes. Its owner has a static
    // constructor, so the folded load still takes the field's address to run it: the method names the field the same
    // way folded or not, and only the fields the last compile left unwritten tell the edit apart.
    private const string FoldedRead = """
        public static class Holder<T>
        {
            public static int Seen;
            public static int Count;
            static Holder() => Seen = 1;
        }
        public static class EntryPoint
        {
            public static int Run(int input) => Scaled(input) + Holder<int>.Seen;

            private static int Scaled(int value) => value * 2 + Holder<int>.Count;
        }
        """;

    // An instance field nothing writes, read through a receiver other than this: a full compile reads it as its
    // default. With written, a store gives it a value, so nothing folds.
    private static string ReceiverRead(bool written) => $$"""
        public sealed class Box { public int Count; public int Seen; }
        public static class EntryPoint
        {
            private static Box Value = null!;

            public static int Run(int input)
            {
                Value = new Box();
                Value.Seen = input;
                {{(written ? "Value.Count = input + 4;" : "")}}
                return Scaled(input) + Value.Seen;
            }

            private static int Scaled(int value) => value * 2 + Value.Count;
        }
        """;

    // The same field of two instantiations, written only in Box<string>: a full compile reads Box<int>'s as its default.
    // With written, Box<int>'s is written too.
    private static string InstantiationRead(bool written) => $$"""
        public sealed class Box<T> { public int Count; }
        public static class EntryPoint
        {
            private static Box<int> Numbers = null!;
            private static Box<string> Names = null!;

            public static int Run(int input)
            {
                Numbers = new Box<int>();
                Names = new Box<string>();
                Names.Count = input;
                {{(written ? "Numbers.Count = input + 4;" : "")}}
                return Scaled(input) + Names.Count;
            }

            private static int Scaled(int value) => value * 2 + Numbers.Count;
        }
        """;

    // InstantiationRead's program with Scaled first, so its read names Box<int>.Count before Run does whichever
    // instantiation Run writes: moving the write keeps every token.
    private static string WriteMoved(bool moved) => $$"""
        public sealed class Box<T> { public int Count; }
        public static class EntryPoint
        {
            private static Box<int> Numbers = null!;
            private static Box<string> Names = null!;

            private static int Scaled(int value) => value * 2 + Numbers.Count;

            public static int Run(int input)
            {
                Numbers = new Box<int>();
                Names = new Box<string>();
                {{(moved ? "Numbers" : "Names")}}.Count = input;
                return Scaled(input) + Names.Count;
            }
        }
        """;

    // A struct's field nothing names in a store: a struct is written whole, so no read of it folds.
    private const string StructRead = """
        public struct Pair { public int Count; public int Seen; }
        public static class EntryPoint
        {
            private static Pair Value;

            public static int Run(int input)
            {
                Value = new Pair { Seen = input };
                return Scaled(input) + Value.Seen;
            }

            private static int Scaled(int value) => value * 2 + Value.Count;
        }
        """;

    public static TheoryData<string, string, string, string> Declines => new()
    {
        // The method unboxed the struct already, so it adds nothing to the program, but no kept answer says what to compare with.
        { "tests for a type nothing tested for", UnboxedAlone, UnboxedAlone.Replace("+ input;", "+ (value is Marker ? input : 1);", StringComparison.Ordinal),
            "No unit of the last compile asked TypeTestRuns" },
        // The edit writes the field the last compile folded every load of; a generic type's field is named without its
        // operation, so only the fields it writes tell the edit apart.
        { "store", GenericCounter, GenericCounter.Replace("private static int Touch(int value) => value + Holder<int>.Count;",
            "private static int Touch(int value) { Holder<int>.Count = value; return value + 1; }", StringComparison.Ordinal),
            "changed what it adds to the program" },
        // A store of the field's default writes nothing, so the last compile folded every load of Flag; the edit stores
        // a 1 there, which writes it.
        { "default store", DefaultStore, DefaultStore.Replace("Flag = 0;", "Flag = 1;", StringComparison.Ordinal),
            "changed what it adds to the program" },
        // The edited method, analyzed alone, keeps a load a full compile folds.
        { "folded read", FoldedRead, FoldedRead.Replace("value * 2", "value * 3", StringComparison.Ordinal),
            "Count, which nothing wrote in the last compile" },
        // The same allocated shapes into the same fields, swapped: the methods name what they named, but what flows
        // where, and so the targets of the calls on those fields, changed.
        { "flow", Dispatched, Dispatched.Replace("First = new Square();\n        Second = new Circle();",
            "First = new Circle();\n        Second = new Square();", StringComparison.Ordinal),
            "changed what it adds to the program" },
        // Another call on the same field: the same methods and fields named, one more call the flow follows.
        { "added call", Dispatched, Dispatched.Replace("return Second.Area() + scaled + 1;",
            "return Second.Area() + scaled + Second.Area();", StringComparison.Ordinal),
            "changed what it adds to the program" },
        // The edit lets a method that collected only on its way to throwing return after collecting: its callers' kept
        // code would publish nothing around the call.
        { "returns after collecting", ThrowsOnly, ThrowsOnly.Replace("        if (value > 50) throw failure;\n        throw failure;",
            "        if (value > 50) throw failure;", StringComparison.Ordinal), "changed what it adds to the program" },
        // The edit no longer calls a method it called.
        { "contribution", Plain, Plain.Replace("Twice(input) + 1", "input + 1", StringComparison.Ordinal),
            $"{Run} changed what it adds to the program" },
        { "filter", Filtered, Filtered.Replace("input + 1", "input + 2", StringComparison.Ordinal), "has an exception filter" },
        { "type switch", Compares, Compares.Replace("? Named() : 2", "? Named() : 3", StringComparison.Ordinal),
            "[UnitCutoff]EntryPoint::0x06000002 compares a Type with typeof, which only a full compile decides" },
        { "groups", Siblings, Nested, "changed its exception groups" },
        // The same writes, to the other argument.
        { "effects", References, References.Replace("        first = 7;", "        second = 7;", StringComparison.Ordinal),
            "changed its by-ref effects" },
        { "cycle", References, References.Replace("value + 1", "value + 2", StringComparison.Ordinal),
            "reads its by-ref effects back through a call cycle" },
        { "generic", Generic, Generic.Replace("count > 1", "count > 2", StringComparison.Ordinal),
            "has no instance of its own to analyze alone" },
        // The edited method, analyzed alone, keeps a load of an instance field a full compile reads as its default:
        // through a receiver other than this, and in the one instantiation of the field nothing writes.
        { "folded receiver read", ReceiverRead(false), ReceiverRead(false).Replace("value * 2", "value * 3", StringComparison.Ordinal),
            "Count, which nothing wrote in the last compile" },
        { "folded instantiation read", InstantiationRead(false),
            InstantiationRead(false).Replace("value * 2", "value * 3", StringComparison.Ordinal),
            "Count, which nothing wrote in the last compile" },
        // A write moved to the instantiation an unedited method reads, which the last compile folded there.
        { "write moved to the folded instantiation", WriteMoved(false), WriteMoved(true),
            "[UnitCutoff]EntryPoint::0x06000003 changed what it adds to the program" },
    };

    // The same edits where nothing folds the read: the field is written, in the instantiation read, or a struct's.
    public static TheoryData<string, string, string> FieldReadsServed => new()
    {
        { "written receiver read", ReceiverRead(true), ReceiverRead(true).Replace("value * 2", "value * 3", StringComparison.Ordinal) },
        { "written instantiation read", InstantiationRead(true),
            InstantiationRead(true).Replace("value * 2", "value * 3", StringComparison.Ordinal) },
        { "struct read", StructRead, StructRead.Replace("value * 2", "value * 3", StringComparison.Ordinal) },
    };

    // A lock statement, whose entries a program that cannot observe them does not record. Held, first so the edit keeps
    // the tokens, names Monitor's Enter and Exit in exits held all the same.
    private const string Locked = """
        public sealed class Held
        {
            public int Count;

            public void Add(int value)
            {
                System.Threading.Monitor.Enter(this);
                Count += value;
                System.Threading.Monitor.Exit(this);
                lock (this) { Count++; }
            }
        }

        public static class EntryPoint
        {
            private static readonly object Gate = new();

            public static int Run(int input)
            {
                var total = 0;
                lock (Gate) { total += input; }
                return total + Twice(input);
            }

            private static int Twice(int value)
            {
                var held = new Held();
                held.Add(value);
                return held.Count * 2;
            }
        }
        """;

    // The edit exits the monitor once more than it entered it: the last compile folded the record of entries away, and
    // the edit names Monitor.Exit, which only an exit nothing proves held calls.
    [Fact]
    public void ALockEditedIntoAnExitTooManyIsDeclined()
    {
        using var assets = TestAssets.Create();
        var plain = NetWasmCompiler.Compile(new CompilerOptions(assets.CompileOptimizedSource("UnitCutoffBase", Locked),
            [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0));
        Assert.DoesNotContain(plain.Program.Methods.Values, body => body.Method.DeclaringType.ToString()
            .Contains("System.Threading.Monitor+LockState", StringComparison.Ordinal));

        var report = Compile(assets, Locked, Locked.Replace("lock (Gate) { total += input; }",
            "System.Threading.Monitor.Enter(Gate); total += input; System.Threading.Monitor.Exit(Gate); " +
            "System.Threading.Monitor.Exit(Gate);", StringComparison.Ordinal), _ => { });

        Assert.True(report.Contains("early cutoff: declined ([UnitCutoff]EntryPoint::0x06000003 changed what it adds to the program)",
            StringComparison.Ordinal), report);
    }

    // MethodImplOptions.Synchronized is in the method's metadata row, not its IL, so an edit that only marks a method
    // synchronized changes the assembly's shape and is compiled in full.
    [Fact]
    public void MarkingAMethodSynchronizedIsDeclined()
    {
        using var assets = TestAssets.Create();

        var report = Compile(assets, Locked, Locked.Replace("private static int Twice",
            "[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.Synchronized)] " +
            "private static int Twice", StringComparison.Ordinal), _ => { });

        Assert.True(report.Contains("early cutoff: declined (an assembly was added, removed or changed shape)",
            StringComparison.Ordinal), report);
    }

    [Fact]
    public void AnEditInsideALockIsServed()
    {
        using var assets = TestAssets.Create();

        var report = Compile(assets, Locked, Locked.Replace("total += input;", "total += input * 3;", StringComparison.Ordinal),
            _ => { });

        Assert.True(report.Contains("early cutoff: patched 1 of the last compile's functions", StringComparison.Ordinal), report);
    }

    // With the unwritten-field folds off, a compile's plans record no writes, and the settings are not the ones the
    // cutoff proves its method-local analysis for, so the next compile is a full one.
    [Fact]
    public void WithTheFoldsOffThePlansRecordNoWritesAndTheCutoffDeclines()
    {
        using var assets = TestAssets.Create();
        var overrides = new NetWasm.Compiler.ComponentModel.Optimization.WasmOptimizationOverrides(
            UnwrittenStaticFieldFolding: NetWasm.Compiler.ComponentModel.Optimization.ManagedUnwrittenStaticFieldFolding.Disabled);

        var report = Compile(assets, ReceiverRead(false),
            ReceiverRead(false).Replace("value * 2", "value * 3", StringComparison.Ordinal), _ => { },
            options => options with { OptimizationOverrides = overrides });

        Assert.True(report.Contains("early cutoff: declined (managed optimizations analyze across methods)",
            StringComparison.Ordinal), report);
    }

    [Theory]
    [MemberData(nameof(FieldReadsServed))]
    public void AnEditedReadNothingFoldsIsServed(string name, string first, string second)
    {
        using var assets = TestAssets.Create();

        var report = Compile(assets, first, second, _ => { });

        Assert.True(report.Contains("early cutoff: patched 1 of the last compile's functions", StringComparison.Ordinal),
            $"{name}: {report}");
    }

    [Theory]
    [MemberData(nameof(Declines))]
    public void AnEditWhosePremiseCannotBeProvenIsDeclined(string name, string first, string second, string reason)
    {
        using var assets = TestAssets.Create();

        var report = Compile(assets, first, second, _ => { });

        Assert.True(report.Contains($"early cutoff: declined (", StringComparison.Ordinal) &&
            report.Contains(reason, StringComparison.Ordinal), $"{name}: {report}");
    }

    // A kept compile another process removed, replaced or damaged costs the cutoff, never
    // the compile.
    // Methods are named by token: the edit's is Run.
    private const string Run = "[UnitCutoff]EntryPoint::0x06000001";

    public static TheoryData<string, string, string> Damage => new()
    {
        { "module", Plain, "no compile was kept" },
        { "facts", Plain, "the last compile kept no facts" },
        { "plans", Plain, "the kept compile is damaged" },
        { "plans format", Plain, "the last compile's plans cannot be replayed" },
        { "functions", Plain, "the last compile kept no function indices" },
        { "units", Guarded, "has no unit to compare its exception groups with" },
        { "patching", Plain, "the last compile's module cannot be patched" },
        { "function", Plain, $"{Run} has no function in the last compile's module" },
        // The edited method's calls dispatched by receiver flow, as the kept inputs list them: none, to another method,
        // and at the offset of its first call (a direct one, at IL_0001), which the last compile dispatched nowhere.
        { "flow sites", Dispatched, "has 1 dispatched calls, where the last compile had 0" },
        { "flow declaration", Dispatched, "where the last compile's called Damaged::Area" },
        { "flow offset", Dispatched.Replace("var scaled = input;", "var scaled = Scale(input);", StringComparison.Ordinal)
            .Replace("    private static int Measure(int input)",
                "    private static int Scale(int value) => value * 3;\n\n    private static int Measure(int input)",
                StringComparison.Ordinal), "the last compile has no call at" },
    };

    [Theory]
    [MemberData(nameof(Damage))]
    public void AKeptCompileThatIsNotWhatItWasIsDeclined(string damage, string program, string reason)
    {
        using var assets = TestAssets.Create();
        var edit = program.Replace("+ 1", "+ 3", StringComparison.Ordinal).Replace("* 1000", "* 2000", StringComparison.Ordinal);

        var report = Compile(assets, program, edit, units =>
        {
            switch (damage)
            {
                case "module":
                    File.Delete(Path.Combine(units, "module.wasm"));
                    break;
                case "facts":
                    KeptFile.Write(Path.Combine(units, "facts.bin"), "{"u8.ToArray());
                    break;
                case "plans":
                    KeptFile.Write(Path.Combine(units, "plans.bin"), [.. KeptFile.Read(Path.Combine(units, "plans.bin")), (byte)'x']);
                    break;
                case "plans format":
                    // Another compiler's plans, by their format number.
                    var plans = File.ReadAllBytes(Path.Combine(units, "plans.bin"));
                    plans[4]++;
                    File.WriteAllBytes(Path.Combine(units, "plans.bin"), plans);
                    break;
                case "functions":
                    KeptFile.Write(Path.Combine(units, "functions.bin"), []);
                    break;
                case "patching":
                    KeptFile.Write(Path.Combine(units, "module.wasm"), [0, 0x61, 0x73, 0x6D]);
                    break;
                case "flow sites":
                    DamageFlowSites(units, static _ => []);
                    break;
                case "flow declaration":
                    DamageFlowSites(units, static sites => [.. sites.Select(static site => site with { Declaration = "Damaged::Area" })]);
                    break;
                case "flow offset":
                    DamageFlowSites(units, static sites => [.. sites.Select(static site => site with { Offset = 1 })]);
                    break;
                case "function":
                    var path = Path.Combine(units, "functions.bin");
                    var functions = UnitFunctionIndices.Read(KeptFile.Read(path));
                    KeptFile.Write(path, UnitFunctionIndices.Write(
                        [.. functions.Functions.Where(pair => pair.Key != Run)],
                        functions.ImportedFunctions));
                    break;
                default:
                    foreach (var segment in Directory.GetFiles(units, "units-*.seg")) File.Delete(segment);
                    File.Delete(Path.Combine(units, "units.manifest"));
                    break;
            }
        });

        Assert.True(report.Contains(reason, StringComparison.Ordinal), $"{damage}: {report}");
    }

    // Rewrites the calls dispatched by receiver flow that each kept contribution lists.
    private static void DamageFlowSites(string units,
        Func<ImmutableArray<FlowSiteRecord>, ImmutableArray<FlowSiteRecord>> damage)
    {
        var path = Path.Combine(units, "inputs.bin");
        var inputs = CompilationInputsFormat.Read(KeptFile.Read(path));
        Assert.Contains(inputs.Contributions.Values, static record => !record.FlowSites.IsEmpty);
        KeptFile.Write(path, CompilationInputsFormat.Write(inputs with
        {
            Contributions = inputs.Contributions.ToFrozenDictionary(static pair => pair.Key,
                pair => pair.Value with { FlowSites = damage(pair.Value.FlowSites) }, StringComparer.Ordinal),
        }));
    }

    // Stack traces name source lines: a line that moved, though no body changed, numbers the symbols as the last
    // compile did, so the compile is served with the lines named again, as a plain compile names them.
    [Fact]
    public void AMovedLineIsServedWithTheLinesNamedAgain()
    {
        using var assets = TestAssets.Create();
        var moved = Plain.Replace("    private static int Twice", "\n    private static int Twice", StringComparison.Ordinal);

        var report = Compile(assets, Plain, moved, _ => { }, options => options with { EmitStackTrace = true }, pdb: true);

        Assert.True(report.Contains("early cutoff: nothing changed but the lines stack traces name", StringComparison.Ordinal),
            report);
    }

    // An edit that gives a method another number of lines takes other stack-trace symbols than the last compile
    // numbered, which only a full compile numbers again.
    [Fact]
    public void AnEditThatAddsALineIsDeclined()
    {
        using var assets = TestAssets.Create();
        var longer = Plain.Replace("private static int Twice(int value) => value * 2;",
            "private static int Twice(int value)\n    {\n        var doubled = value * 2;\n        return doubled;\n    }",
            StringComparison.Ordinal);
        Assert.NotEqual(Plain, longer);

        var report = Compile(assets, Plain, longer, _ => { }, options => options with { EmitStackTrace = true }, pdb: true);

        Assert.True(report.Contains("early cutoff: declined (the stack-trace symbols changed)", StringComparison.Ordinal),
            report);
    }

    // A compile whose stack-trace lines moved is served only where it can take the last compile's build ID again over
    // the moved names: over both sidecars and the type names' digest the last compile kept (facts an earlier nwc kept
    // hold no digest, and a sidecar written as null reads back empty), at the one place in its module that holds the
    // ID. A program that reads a type name holds it, whether no body changed or one did.
    public static TheoryData<string, string> Unrenamable => new()
    {
        { "no digest", "the last compile kept no sidecars or digest to take its build ID again" },
        { "no method symbols", "the last compile kept no sidecars or digest to take its build ID again" },
        { "short method symbols", "the last compile kept no sidecars or digest to take its build ID again" },
        { "no type symbols", "the last compile kept no sidecars or digest to take its build ID again" },
        { "short type symbols", "the last compile kept no sidecars or digest to take its build ID again" },
        { "another ID", "the last compile's build ID is not in its module" },
        { "another ID, edited", "the last compile's build ID is not in its module" },
    };

    [Theory]
    [MemberData(nameof(Unrenamable))]
    public void AMovedLineTheKeptCompileCannotNameAgainIsDeclined(string damage, string reason)
    {
        using var assets = TestAssets.Create();
        var moved = ReadsItsName.Replace("    private static int Twice", "\n    private static int Twice", StringComparison.Ordinal);
        if (damage == "another ID, edited") moved = moved.Replace("value * 2", "value * 3", StringComparison.Ordinal);
        Assert.NotEqual(ReadsItsName, moved);

        var report = Compile(assets, ReadsItsName, moved, units =>
        {
            var path = Path.Combine(units, "facts.bin");
            var (types, methods) = (Path.Combine(units, "type-symbols.bin"), Path.Combine(units, "method-symbols.bin"));
            switch (damage)
            {
                case "no digest":
                    var facts = JsonNode.Parse(KeptFile.Read(path))!.AsObject();
                    Assert.True(facts.Remove(nameof(KeptCompilationFacts.TypeSymbolsDigest)));
                    KeptFile.Write(path, System.Text.Encoding.UTF8.GetBytes(facts.ToJsonString()));
                    break;
                case "no method symbols":
                    File.Delete(methods);
                    break;
                case "short method symbols":
                    KeptFile.Write(methods, []);
                    break;
                case "no type symbols":
                    File.Delete(types);
                    break;
                case "short type symbols":
                    KeptFile.Write(types, []);
                    break;
                default:
                    byte[] id = File.ReadAllBytes(methods).AsSpan(8, SymbolSidecarWriter.BuildIdLength * sizeof(char)).ToArray();
                    var module = KeptFile.Read(Path.Combine(units, "module.wasm")).ToArray();
                    module[module.AsSpan().IndexOf(id)] ^= 1;
                    KeptFile.Write(Path.Combine(units, "module.wasm"), module);
                    break;
            }
        }, options => options with
        {
            // Reading a name loads the type-symbols sidecar over wasi:filesystem, which the platform world provides.
            Exports = [new("run", "EntryPoint", "Run")],
            WitPath = Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld = "netwasm:platform/platform@1.0.0",
            EmitStackTrace = true,
            EmitTypeNames = true,
        }, pdb: true);

        Assert.True(report.Contains($"early cutoff: declined (the stack-trace lines moved", StringComparison.Ordinal) ||
            damage.StartsWith("another ID", StringComparison.Ordinal), $"{damage}: {report}");
        Assert.True(report.Contains(reason, StringComparison.Ordinal), $"{damage}: {report}");
    }

    // Reads a type name, so in a world that can load the type-symbols sidecar its module holds the sidecar descriptor,
    // and with it the build ID.
    private const string ReadsItsName = """
        public static class EntryPoint
        {
            public static int Run(int input) => Twice(input) + ((object)input).GetType().Name.Length;

            private static int Twice(int value) => value * 2;
        }
        """;

    private const string ReadsItsTrace = """
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                try
                {
                    return Check(input);
                }
                catch (System.Exception failure)
                {
                    return failure.StackTrace?.Length ?? 0;
                }
            }

            private static int Check(int value)
            {
                if (value > 50) throw new System.InvalidOperationException("large");
                return value * 2;
            }
        }
        """;

    // A program that reads its stack traces has the build ID in its module, which binds it to its sidecars: an edit
    // that moves lines and changes a body is served with the module's build ID, and both sidecars, as a plain
    // compile writes them.
    [Fact]
    public void AnEditThatMovesLinesIsServedWithTheBuildIdAndSidecarsOfAPlainCompile()
    {
        using var assets = TestAssets.Create();
        var edited = ReadsItsTrace
            .Replace("    public static int Run", "\n    public static int Run", StringComparison.Ordinal)
            .Replace("value * 2", "value * 3", StringComparison.Ordinal);
        var obj = Path.Combine(assets.Directory, "obj");
        foreach (var (step, source) in new[] { ("first", ReadsItsTrace), ("second", edited) })
        {
            var assembly = assets.CompileSourceWithPortablePdb("UnitCutoff", source, optimize: true);
            var options = new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
                Optimization: FinalWasmOptimization.O0)
            { EmitStackTrace = true };
            var plain = NetWasmCompiler.Compile(options);
            using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
            var served = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options with
            {
                IntermediateOutputPath = obj,
                CompiledUnits = true,
            });
            Assert.True(plain.ApplicationModule.AsSpan().SequenceEqual(served.ApplicationModule), $"{step}: module");
            Assert.Equal(plain.MethodSymbols?.Bytes, served.MethodSymbols?.Bytes);
            Assert.Equal(plain.TypeSymbols?.Bytes, served.TypeSymbols?.Bytes);
        }
        var report = File.ReadAllText(Path.Combine(obj, "netwasm-units", "last-inputs.txt"));
        Assert.True(report.Contains("early cutoff: patched 1 of the last compile's functions, and named the lines", StringComparison.Ordinal),
            report);
    }

    // A compile with type names is served with the last compile's names.
    [Fact]
    public void AnUnchangedCompileWithTypeNamesIsServed()
    {
        using var assets = TestAssets.Create();

        var report = Compile(assets, Plain, Plain, _ => { }, options => options with { EmitTypeNames = true });

        Assert.Contains("early cutoff: nothing changed", report, StringComparison.Ordinal);
    }

    // The first program only tests for the type, so its names file leaves it out; the edit reads its name. Which type a
    // name is read of depends on the input: a name the compiler knows is text in the program, not in the file.
    [Fact]
    public void AnEditThatReadsATypesNameGetsItInTheNamesFile()
    {
        using var assets = TestAssets.Create();
        const string Tests = """
            public interface ITested;
            public sealed class Marker : ITested;

            public static class EntryPoint
            {
                public static int Run(int input) => Count(input > 5 ? new Marker() : null) + Named(input).Name.Length;

                private static System.Type Named(int input) => new[] { typeof(EntryPoint), typeof(Marker) }[input & 1];

                private static int Count(object? value) => value is ITested ? 1 : 0;
            }
            """;
        var names = new List<string?[]>();

        Compile(assets, Tests, Tests.Replace("typeof(Marker) }", "typeof(ITested) }", StringComparison.Ordinal), _ => { },
            options => options with { EmitTypeNames = true },
            compiled: (plain, kept) =>
            {
                Assert.Equal(plain.TypeSymbols!.Bytes, kept.TypeSymbols!.Bytes);
                names.Add([.. SymbolSidecarContents.Read(kept.TypeSymbols.Bytes).Texts]);
            });

        Assert.Equal(2, names.Count);
        Assert.Contains("Marker", names[0]);
        Assert.DoesNotContain("ITested", names[0]);
        Assert.Contains("ITested", names[1]);
    }

    // Units are kept by what the collector asks of compiled code. A program for a collector with generations
    // records its reference stores, so it is not served from units compiled for a collector without them, nor
    // the reverse; two collectors that ask the same share their units.
    [Fact]
    public void UnitsAreKeptByWhatTheCollectorAsksOfCompiledCode()
    {
        using var assets = TestAssets.Create();
        var obj = Path.Combine(assets.Directory, "obj");
        var assembly = assets.CompileOptimizedSource("UnitCutoff", Sites);
        string Compile(RuntimeCollector? collector)
        {
            var options = new CompilerOptions(assembly, [assets.CoreLib],
                "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0)
            {
                Collector = collector,
            };
            var plain = NetWasmCompiler.Compile(options).ApplicationModule;
            using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
            var module = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options with
            {
                IntermediateOutputPath = obj,
                CompiledUnits = true,
            }).ApplicationModule;
            Assert.True(plain.AsSpan().SequenceEqual(module), $"{collector?.Name}: the module differs from a plain compile");
            return File.ReadAllText(Path.Combine(obj, "netwasm-units", "last-inputs.txt"));
        }

        Compile(RuntimeCollector.Compact);
        var generations = Compile(RuntimeCollector.NetWasmGen);
        var back = Compile(RuntimeCollector.NetWasm);
        var same = Compile(RuntimeCollector.Bump);
        var unnamed = Compile(null);

        Assert.DoesNotContain("early cutoff: nothing changed", generations, StringComparison.Ordinal);
        Assert.DoesNotContain("early cutoff: nothing changed", back, StringComparison.Ordinal);
        Assert.Contains("early cutoff: nothing changed", same, StringComparison.Ordinal);
        Assert.Contains("early cutoff: nothing changed", unnamed, StringComparison.Ordinal);
    }

    // An edit that keeps what every edited method gives the receiver flow is served, its calls dispatched by flow taking
    // the last compile's targets at their offsets now: a literal, and code before the call that moves it.
    public static TheoryData<string, string, string> FlowKept => new()
    {
        { "literal", Dispatched, Dispatched.Replace("scaled + 1;", "scaled + 2;", StringComparison.Ordinal) },
        { "moved", Dispatched, Dispatched.Replace("var scaled = input;", "var scaled = input * 3 + 7;", StringComparison.Ordinal) },
        { "generic", Flowed, Flowed.Replace("+ 1", "+ 2", StringComparison.Ordinal) },
        // Every kind of site the flow answers, each moved by code inserted before it: interface and virtual calls
        // through a local, a generic virtual call, a delegate's invoke, a type test and a cast.
        { "every site moved", Mixed, Mixed.Replace("var offset = input;", "var offset = input * 5 - (input >> 2) + 11;",
            StringComparison.Ordinal) },
        // The same, with the sites' operands moved apart rather than the whole body shifted.
        { "sites spread", Mixed, Mixed.Replace("var total = shape.Area();", "var total = shape.Area() + (offset ^ 3);",
            StringComparison.Ordinal) },
        // Sites the whole-program reducers rewrite from the flow (a virtual call no allocated type implements, GetType()
        // of the one allocated type), moved: the served body takes the same rewrites a plain compile gives it. GetType() is
        // compared with a field, since a comparison with typeof declines the cutoff ("type switch").
        { "reduced sites moved", Reduced, Reduced.Replace("var offset = input;", "var offset = input * 7 + 2;",
            StringComparison.Ordinal) },
        // The program tests for the struct in another method, whose runs the edited one takes.
        { "a test for a type tested elsewhere", Unboxed, Unboxed.Replace("+ input;", "+ (value is Marker ? input : 1);", StringComparison.Ordinal) },
    };

    [Theory]
    [MemberData(nameof(FlowKept))]
    public void AnEditThatKeepsTheReceiverFlowIsServed(string name, string first, string second)
    {
        using var assets = TestAssets.Create();

        var report = Compile(assets, first, second, _ => { });

        Assert.True(report.Contains("early cutoff: patched 1 of the last compile's functions", StringComparison.Ordinal),
            $"{name}: {report}");
    }

    // Native imports, unmanaged calls and native callbacks do not stop the cutoff: an edit to a method that uses them,
    // or to one beside it, is served, and the link gets the native imports and the callback object a plain compile gives.
    [Theory]
    [InlineData("the method that calls native code", "Add(input, 2)", "Add(input, 3)")]
    [InlineData("a method beside it", "value * 5", "value * 6")]
    [InlineData("the callback", "a - b", "b - a")]
    public void AnEditBesideNativeCodeIsServed(string name, string before, string after)
    {
        using var assets = TestAssets.Create();
        const string Source = """
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;

            public static unsafe class EntryPoint
            {
                [DllImport("native_math", EntryPoint = "add")] private static extern int Add(int a, int b);

                [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
                private static int Subtract(int a, int b) => a - b;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Scale(int value) => value * 5;

                public static int Run(int input)
                {
                    delegate* unmanaged[Cdecl]<int, int, int> callback = &Subtract;
                    return Add(input, 2) + Scale(input) + callback(input, 1);
                }
            }
            """;
        var results = new List<(ModuleCompilationResult Plain, ModuleCompilationResult Kept)>();

        var report = Compile(assets, Source, Source.Replace(before, after, StringComparison.Ordinal), _ => { },
            isUnsafe: true, compiled: (plain, kept) => results.Add((plain, kept)));

        Assert.True(report.Contains("early cutoff: patched 1 of the last compile's functions", StringComparison.Ordinal),
            $"{name}: {report}");
        var (expected, served) = results[^1];
        Assert.True(served.PatchedLastCompile);
        Assert.Equal(Assert.Single(expected.NativeImports).EntryPoint, Assert.Single(served.NativeImports).EntryPoint);
        Assert.Equal(expected.NativeCallbackSupport!.ObjectBytes, served.NativeCallbackSupport!.ObjectBytes);
        Assert.Equal(expected.NativeCallbackSupport.TemporaryRuntimeExports, served.NativeCallbackSupport.TemporaryRuntimeExports);
    }

    // An edited method's own dispatch and type-test sites answer the cutoff's replay.
    [Fact]
    public void AnEditedMethodsOwnSitesAnswerItsReplay()
    {
        using var assets = TestAssets.Create();

        var report = Compile(assets, Sites, Sites.Replace("? 1 : 0", "? 2 : 0", StringComparison.Ordinal), _ => { });

        Assert.Contains("early cutoff: patched 1 of the last compile's functions", report, StringComparison.Ordinal);
    }

    // The last compile's report, after the second program compiled into its store; both
    // modules are a plain compile's.
    private static string Compile(TestAssets assets, string first, string second, Action<string> between,
        Func<CompilerOptions, CompilerOptions>? configure = null, bool pdb = false, bool isUnsafe = false,
        Action<ModuleCompilationResult, ModuleCompilationResult>? compiled = null)
    {
        var obj = Path.Combine(assets.Directory, "obj");
        var units = Path.Combine(obj, "netwasm-units");
        foreach (var (step, source) in new[] { ("first", first), ("second", second) })
        {
            var assembly = pdb
                ? assets.CompileSourceWithPortablePdb("UnitCutoff", source, optimize: true)
                : isUnsafe
                    ? assets.CompileOptimizedUnsafeSource("UnitCutoff", source)
                    : assets.CompileOptimizedSource("UnitCutoff", source);
            var options = new CompilerOptions(assembly, [assets.CoreLib],
                "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0);
            options = configure?.Invoke(options) ?? options;
            var plain = ModuleCompilationResult.Of(NetWasmCompiler.Compile(options));
            using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
            var module = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options with
            {
                IntermediateOutputPath = obj,
                CompiledUnits = true,
            });
            Assert.True(plain.ApplicationModule.AsSpan().SequenceEqual(module.ApplicationModule),
                $"{step}: the module differs from a plain compile");
            compiled?.Invoke(plain, module);
            if (step == "first") between(units);
        }
        return File.ReadAllText(Path.Combine(units, "last-inputs.txt"));
    }
}
