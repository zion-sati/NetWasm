// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Every exception a failed check throws, at every level and on both targets, has the type, message and first frame
// desktop gives it: above O0 the checks of a function branch to one throw block per kind (ImplicitThrowFolder), and at
// None and O0 each check throws where it fails. The checks sit alone, several kinds and several of one kind to a
// method, in a loop, and inside and outside a try.
public sealed class ImplicitThrowKindCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using System.Runtime.Intrinsics;
        using System.Text;

        public class Holder
        {
            public int Value = 5;

            public virtual int Twice() => Value * 2;
        }

        public class Base;

        public sealed class Derived : Base
        {
            public int Value = 1;
        }

        public enum Color { Red = 1, Green = 2 }

        public enum Size { Small = 1 }

        public static unsafe class EntryPoint
        {
            public static int Run(int input)
            {
                Console.Write(Report());
                return input;
            }

            public static string Report()
            {
                var text = new StringBuilder();
                var values = new[] { 1, 2, 3 };
                var holder = new Holder();
                Case(text, "FieldOfNull", () => FieldOfNull(null!));
                Case(text, "StoreToNull", () => StoreToNull(null!));
                Case(text, "LengthOfNull", () => LengthOfNull(null!));
                Case(text, "CallOnNull", () => CallOnNull(null!));
                Case(text, "Load", () => Load(values, 3));
                Case(text, "LoadBelow", () => Load(values, -1));
                Case(text, "Store", () => Store(values, 7));
                Case(text, "Element", () => Element(values, 3));
                Case(text, "Sum", () => Sum(values, 4));
                Case(text, "SumInRange", () => Sum(values, 3));
                Case(text, "Divide", () => Divide(7, 0));
                Case(text, "Remainder", () => Remainder(7, 0));
                Case(text, "DivideLong", () => DivideLong(7, 0));
                Case(text, "MinOverMinusOne", () => Divide(int.MinValue, -1));
                Case(text, "Add", () => Add(int.MaxValue, 1));
                Case(text, "Narrow", () => Narrow(300));
                Case(text, "FromDouble", () => FromDouble(double.NaN));
                Case(text, "CovariantStore", () => CovariantStore(new string[1]));
                Case(text, "CovariantAddress", () => CovariantAddress(new string[1]));
                Case(text, "Cast", () => Cast(new Base()));
                Case(text, "Unbox", () => Unbox("text"));
                Case(text, "MixedNull", () => Mixed(null!, values, 1, 1));
                Case(text, "MixedIndex", () => Mixed(holder, values, 5, 1));
                Case(text, "MixedDivide", () => Mixed(holder, values, 1, 0));
                Case(text, "MixedFine", () => Mixed(holder, values, 2, 3));
                Case(text, "CaughtInside", () => Guarded(values, 9, 0));
                Case(text, "ThrownOutside", () => Guarded(values, 1, 9));
                Case(text, "GetElement", () => Lane(Vector128.Create(1, 2, 3, 4), 9));
                Case(text, "UnsupportedElement", () => UnsupportedLane(default, 0));
                Case(text, "HasNullFlag", () => Flag(Color.Red, null!));
                Case(text, "CompareOtherEnum", () => Compare(Color.Red, Size.Small));
                Case(text, "AllocateTooMuch", () => Allocate(nuint.MaxValue));
                return text.ToString();
            }

            private static void Case(StringBuilder text, string name, Func<int> run)
            {
                try
                {
                    var value = run();
                    text.Append(name).Append('=').Append(value).Append('\n');
                }
                catch (Exception error)
                {
                    text.Append(name).Append('|').Append(error.GetType().FullName).Append('|').Append(error.Message)
                        .Append('|').Append(Top(error.StackTrace)).Append('\n');
                }
            }

            // The name of the method the first frame of a trace names.
            private static string Top(string? trace)
            {
                if (trace is null) return "(no trace)";
                var line = trace.Split('\n')[0].Trim();
                if (line.StartsWith("at ", StringComparison.Ordinal)) line = line.Substring(3);
                var end = line.IndexOfAny(['(', ' ', '[']);
                if (end >= 0) line = line.Substring(0, end);
                return line.Substring(line.LastIndexOfAny(['.', ':']) + 1);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FieldOfNull(Holder holder) => holder.Value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoreToNull(Holder holder)
            {
                holder.Value = 3;
                return 0;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LengthOfNull(int[] values) => values.Length;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CallOnNull(Holder holder) => holder.Twice();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Load(int[] values, int index) => values[index];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Store(int[] values, int index)
            {
                values[index] = 4;
                return values[0];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Element(int[] values, int index)
            {
                ref var element = ref values[index];
                element++;
                return element;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(int[] values, int count)
            {
                var sum = 0;
                for (var i = 0; i < count; i++) sum += values[i] * (i + 1);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Divide(int left, int right) => left / right;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Remainder(int left, int right) => left % right;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DivideLong(long left, long right) => (int)(left / right);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Add(int left, int right) => checked(left + right);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Narrow(int value) => checked((byte)value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FromDouble(double value) => checked((int)value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CovariantStore(object[] items)
            {
                items[0] = 1;
                return items.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CovariantAddress(object[] items)
            {
                ref var item = ref items[0];
                return item is null ? 1 : 2;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Cast(Base value) => ((Derived)value).Value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Unbox(object value) => (int)value;

            // A null holder, an index past the end and a zero divisor, each in the one method.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Mixed(Holder holder, int[] values, int index, int divisor) =>
                holder.Value + values[index] / divisor + values[index - 1];

            // The check inside the try throws to its catch; the one outside leaves the method.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Guarded(int[] values, int inside, int outside)
            {
                var total = values[outside];
                try
                {
                    total += values[inside];
                }
                catch (IndexOutOfRangeException)
                {
                    total = -total - 1;
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(Vector128<int> vector, int index) => vector.GetElement(index);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnsupportedLane(Vector128<char> vector, int index) => vector.GetElement(index);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Flag(Color color, Enum flag) => color.HasFlag(flag) ? 1 : 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Compare(Color color, object other) => color.CompareTo(other);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Allocate(nuint size)
            {
                var memory = NativeMemory.Alloc(size);
                NativeMemory.Free(memory);
                return 1;
            }
        }
        """;

    // Known departures from desktop, tracked by the 0.17.1 plan row on implicit exception messages: the exception has
    // the type desktop gives it, but the message its getter gives (the type's default), and where a CoreLib method
    // desktop runs throws it (Enum.HasFlag's, Enum.CompareTo's), the first frame is the method that called the
    // intrinsic NetWasm makes of it, as for every other failed check.
    private static readonly Dictionary<string, (bool Message, bool Frame)> Departures = new()
    {
        ["Cast"] = (true, false),
        ["Unbox"] = (true, false),
        ["UnsupportedElement"] = (true, false),
        ["HasNullFlag"] = (true, true),
        ["CompareOtherEnum"] = (true, true),
    };

    public static TheoryData<FinalWasmOptimization, WasmTarget> Levels
    {
        get
        {
            var levels = new TheoryData<FinalWasmOptimization, WasmTarget>();
            foreach (var level in Enum.GetValues<FinalWasmOptimization>())
            {
                levels.Add(level, WasmTarget.Wasm32);
                levels.Add(level, WasmTarget.Wasm64);
            }
            return levels;
        }
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void EachFailedCheckThrowsWhatDesktopThrows(FinalWasmOptimization level, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedUnsafeSource("ImplicitThrowKinds", Source);
        var result = Compile(assets, assembly, level, target);

        var output = ExecuteWithStandardWasiNodeCapturingOutput(result.ApplicationModule, assets.Directory, 0, target,
            result.StaticDataEnd, result.TypeSymbols!.Bytes, result.MethodSymbols!.Bytes);

        Assert.Equal(Expected.Value, output.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    // ckfinite, which C# never emits, throws on a NaN or an infinity; desktop runs the same IL.
    [Theory]
    [MemberData(nameof(Levels))]
    public void CheckFiniteThrowsWhatDesktopThrows(FinalWasmOptimization level, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = Path.Combine(assets.Directory, "CheckFinite.dll");
        File.WriteAllBytes(assembly, CheckFiniteAssemblyBuilder.Build());
        var result = Compile(assets, assembly, level, target,
            ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib")
                .Add("System.Console", "NetWasm.CoreLib").Add("System.Runtime", "NetWasm.CoreLib"));

        var output = ExecuteWithStandardWasiNodeCapturingOutput(result.ApplicationModule, assets.Directory, 0, target,
            result.StaticDataEnd, result.TypeSymbols!.Bytes, result.MethodSymbols!.Bytes);

        Assert.Equal(DesktopCheckFinite.Value, output.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    // A calli through a pointer to no method its signature admits stops the program (ManagedExceptionKind.DispatchMiss)
    // with the runtime's report, which no catch takes; the pointers to methods call them. Desktop has no defined
    // behavior to compare with.
    private const string DispatchMissSource = """
        using System;
        using System.Runtime.CompilerServices;

        public static unsafe class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Twice(int value) => value * 2;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Thrice(int value) => value * 3;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static delegate*<int, int> Pick(int input) =>
                input == 0 ? &Twice : input == 1 ? &Thrice : (delegate*<int, int>)(nint)(input * 4096 + 8);

            public static int Run(int input)
            {
                try { return Pick(input)(input + 5); }
                catch (Exception) { return -1; }
            }
        }
        """;

    [Theory]
    [MemberData(nameof(Levels))]
    public void ACallThroughAPointerToNoMethodReportsTheMissAndStops(FinalWasmOptimization level, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, assets.CompileOptimizedUnsafeSource("ImplicitThrowDispatchMiss", DispatchMissSource),
            level, target);

        Assert.Equal(10, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, target,
            result.StaticDataEnd));
        Assert.Equal(18, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, target,
            result.StaticDataEnd));
        // The test host stands in for the runtime's report_dispatch_miss with a line of its own; the runtime's text is
        // its contract test's (tests/NetWasm.Runtime.Tests/runtime_environment_contract.mjs).
        Assert.Contains("dispatch miss report\n", ExecuteWithStandardWasiNodeExpectingStop(result.ApplicationModule,
            assets.Directory, 2, target, result.StaticDataEnd), StringComparison.Ordinal);
    }

    private static readonly Lazy<string[]> DesktopCheckFinite = new(static () =>
    {
        var context = new AssemblyLoadContext("CheckFinite.Desktop", isCollectible: true);
        try
        {
            var outcome = context.LoadFromStream(new MemoryStream(CheckFiniteAssemblyBuilder.Build()))
                .GetType("EntryPoint")!.GetMethod("Outcome")!;
            string[] outcomes =
                [.. Enumerable.Range(0, CheckFiniteAssemblyBuilder.Inputs).Select(input => (string)outcome.Invoke(null, [input])!)];
            // Three throws whose first frame is the checking method, then 3.5 truncated.
            Assert.All(outcomes.Take(3), outcome => Assert.EndsWith("|Finite", outcome, StringComparison.Ordinal));
            Assert.Equal("3", outcomes[3]);
            return outcomes;
        }
        finally
        {
            context.Unload();
        }
    });

    // The outcomes read type names, which a program carries only in its type-symbols sidecar (issue 225), and first
    // frames, which its method-symbols sidecar names.
    private static CompilationResult Compile(TestAssets assets, string assembly, FinalWasmOptimization level,
        WasmTarget target, ImmutableDictionary<string, string>? aliases = null) =>
        NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run",
            [new("run", "EntryPoint", "Run")], Target: target, Optimization: level, EmitStackTrace: true,
            EmitTypeNames: true, WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0", ReferenceAssemblyAliases: aliases));

    private static readonly Lazy<string[]> Expected = new(static () =>
        [.. Desktop().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(Departed)]);

    // The line NetWasm writes for desktop's: the getter's message and the calling method's frame where it departs.
    private static string Departed(string line)
    {
        var fields = line.Split('|');
        if (fields.Length != 4 || !Departures.TryGetValue(fields[0], out var departs)) return line;
        if (departs.Message)
        {
            fields[2] = ((Exception)Activator.CreateInstance(Type.GetType(fields[1], throwOnError: true)!)!).Message;
        }
        if (departs.Frame) fields[3] = Caller(fields[0]);
        return string.Join('|', fields);
    }

    private static string Caller(string name) => name switch
    {
        "HasNullFlag" => "Flag",
        "CompareOtherEnum" => "Compare",
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };

    private static string Desktop()
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("ImplicitThrowKinds.Desktop",
            [CSharpSyntaxTree.ParseText(Source)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release,
                allowUnsafe: true));
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        stream.Position = 0;
        var context = new AssemblyLoadContext("ImplicitThrowKinds.Desktop", isCollectible: true);
        try
        {
            return (string)context.LoadFromStream(stream).GetType("EntryPoint")!.GetMethod("Report")!.Invoke(null, null)!;
        }
        finally
        {
            context.Unload();
        }
    }
}
