// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Code splitting (docs/code-splitting.md): a program compiled as one closed world, cut into a main module and lazily
// loaded pieces that LazyModule.LoadAsync names.
public sealed class CodeSplittingCompilationTests
{
    // Two pieces. The editor's piece loads first: code after a call whose receiver only a piece constructs runs only
    // once that piece is loaded, so the partition counts it as that piece's (and as the main module's when two pieces
    // reach it). "reports" holds static calls, virtual overrides and an interface implementation only the piece
    // constructs, a delegate the piece creates, a generic instantiated only in the piece, a string and statics, and an
    // exception it throws for the main module to catch; "editor" holds a second piece's code.
    internal const string TwoPieceSource = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using NetWasm.Splitting;

        public interface IShape { int Area(); }

        public abstract class Widget
        {
            public abstract string Render();
            public virtual int Weight() => 1;
        }

        public sealed class ReportWidget : Widget
        {
            private readonly int _size;
            public ReportWidget(int size) { _size = size; }
            public override string Render() => "report:" + _size.ToString();
            public override int Weight() => _size * 3;
        }

        public sealed class Square : IShape
        {
            public int Side;
            public int Area() => Side * Side;
        }

        public sealed class ReportException : Exception
        {
            public ReportException(int code) : base("report failed") { Code = code; }
            public int Code { get; }
        }

        public sealed class Box<T>
        {
            public Box(T value) { Value = value; }
            public T Value { get; }
        }

        public static class Reports
        {
            public static int Made;
            public static string Title = "Quarterly " + DateTime.MinValue.Year.ToString();

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static Widget Make(int size) { Made++; return new ReportWidget(size); }
            public static IShape Shape(int side) => new Square { Side = side };
            public static Func<int, int> Scaler(int factor) => value => value * factor + Made;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Fail(int code) => throw new ReportException(code);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static long Boxes(int count)
            {
                var boxes = new List<Box<long>>();
                for (var i = 1; i <= count; i++) boxes.Add(new Box<long>(i * 1000L));
                long total = 0;
                foreach (var box in boxes) total += box.Value;
                return total;
            }
        }

        public static class Editor
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Edit(string text)
            {
                var builder = new System.Text.StringBuilder(text);
                builder.Append('!', 3);
                var counts = new Dictionary<char, int>();
                foreach (var c in builder.ToString()) counts[c] = counts.TryGetValue(c, out var n) ? n + 1 : 1;
                return counts['!'] * 100 + counts.Count;
            }
        }

        public static class EntryPoint
        {
            private static T Wait<T>(System.Threading.Tasks.Task<T> task) => task.GetAwaiter().GetResult();

            public static int Run(int input)
            {
                var score = 0;
                if (Wait(LazyModule.LoadAsync("editor", () => Editor.Edit("hello"))) == 305) score |= 32;
                var widget = Wait(LazyModule.LoadAsync("reports", () => Reports.Make(input)));
                if (widget.Render() == "report:" + input.ToString()) score |= 1;
                if (widget.Weight() == input * 3) score |= 2;
                var shape = Wait(LazyModule.LoadAsync("reports", () => Reports.Shape(input)));
                if (shape.Area() == input * input) score |= 4;
                var scale = Wait(LazyModule.LoadAsync("reports", () => Reports.Scaler(2)));
                if (scale(5) == 10 + Reports.Made) score |= 8;
                try
                {
                    Wait(LazyModule.LoadAsync("reports", () => Reports.Fail(input)));
                }
                catch (ReportException exception) when (exception.Code == input)
                {
                    score |= 16;
                }
                if (Wait(LazyModule.LoadAsync("reports", () => Reports.Title)) == "Quarterly 1") score |= 64;
                if (Wait(LazyModule.LoadAsync("reports", () => Reports.Boxes(input))) == 1000L * input * (input + 1) / 2)
                    score |= 128;
                return score;
            }
        }
        """;

    // A piece whose code runs before it loads finds its stand-in's slot empty: the stand-in throws
    // InvalidOperationException, which the program catches, rather than running anything else.
    private const string NotLoadedSource = """
        using System;
        using NetWasm.Splitting;

        public static class Heavy
        {
            public static int Compute(int input) { var total = 0; for (var i = 0; i < input; i++) total += i * i; return total; }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                try
                {
                    return LazyModule.LoadAsync("heavy", () => Heavy.Compute(input)).GetAwaiter().GetResult();
                }
                catch (InvalidOperationException exception) when (exception.Message.Contains("piece 'heavy' ran before the piece was loaded"))
                {
                    return 7;
                }
            }
        }
        """;

    // LoadAsync awaited in async methods, whose bodies the compiler lowers from runtime-async IL, with the closure, a
    // cached static lambda and a void body.
    private const string AsyncSource = """
        using System;
        using System.Threading.Tasks;
        using NetWasm.Splitting;

        public static class Charts
        {
            public static int Drawn;
            public static int Draw(int size) { Drawn += size; return size * 10; }
            public static int Fixed() => 9;
            public static void Clear() => Drawn = 0;
        }

        public static class EntryPoint
        {
            private static async Task<int> Open(int input)
            {
                var total = await LazyModule.LoadAsync("charts", () => Charts.Draw(input));
                total += await LazyModule.LoadAsync("charts", () => Charts.Fixed());
                total += Charts.Drawn;
                await LazyModule.LoadAsync("charts", () => Charts.Clear());
                return total + Charts.Drawn;
            }

            public static int Run(int input) => Open(input).GetAwaiter().GetResult();
        }
        """;

    // An await of an interface call whose only lowered async target is a type the piece alone constructs. The whole
    // program keeps the site's direct-call request (RuntimeAsync.CallDirectVirtual, and DeclineDirect in the target
    // that is not lowered); the program without the piece drops it. The main module renders the home view before the
    // piece loads.
    private const string DirectRequestSource = """
        using System;
        using System.Threading.Tasks;
        using NetWasm.Splitting;

        public interface IView { Task<int> RenderAsync(int input); }

        public sealed class HomeView : IView
        {
            public Task<int> RenderAsync(int input) => Task.FromResult(input + 1);
        }

        public sealed class ReportsView : IView
        {
            public async Task<int> RenderAsync(int input)
            {
                await Task.CompletedTask;
                return input * 100;
            }
        }

        public static class Reports
        {
            public static IView Make() => new ReportsView();
        }

        public static class EntryPoint
        {
            private static async Task<int> Show(IView view, int input) => await view.RenderAsync(input);

            private static async Task<int> Open(int input)
            {
                var total = await Show(new HomeView(), input);
                if (input > 100)
                {
                    var reports = await LazyModule.LoadAsync("reports", () => Reports.Make());
                    total += await Show(reports, input);
                }
                return total;
            }

            public static int Run(int input) => Open(input).GetAwaiter().GetResult();
        }
        """;

    // Only the piece changes an ambient context (an AsyncLocal), so over the whole program RuntimeAsync.ContextsMayChange
    // is true: the main module's direct await of Work.StepAsync goes through the method's entry. The program without the
    // piece answers false, where the await calls the separate body instead. What the true answer keeps either checks
    // AmbientContextChanges.Made as it runs, which only the piece sets, or is runtime-async support the program without
    // the piece reaches anyway, so this ran before the planner held the whole program's answers too.
    private const string ContextChangeSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;
        using NetWasm.Splitting;

        public static class Work
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static async Task<int> StepAsync(int input)
            {
                await Task.CompletedTask;
                return input + 1;
            }
        }

        public static class Ambient
        {
            public static readonly AsyncLocal<int> Local = new();
        }

        public static class Reports
        {
            public static int Make()
            {
                Ambient.Local.Value = 9;
                return Ambient.Local.Value * 1000;
            }
        }

        public static class EntryPoint
        {
            private static async Task<int> Open(int input)
            {
                var total = await Work.StepAsync(input);
                if (input > 100) total += await LazyModule.LoadAsync("reports", () => Reports.Make());
                return total;
            }

            public static int Run(int input) => Open(input).GetAwaiter().GetResult();
        }
        """;

    // Only the piece names Monitor.Exit and Monitor.IsEntered, so over the whole program Monitor.OwnershipObserved is
    // true and the main module's lock records the object it enters. The program without the piece answers false, where
    // entering a monitor records nothing: before the planner held the whole program's answers, the recording moved to
    // the piece and the lock ran the piece's code before it loaded.
    private const string MonitorOwnershipSource = """
        using System;
        using System.Threading;
        using NetWasm.Splitting;

        public static class Shared
        {
            public static readonly object Gate = new();
            public static int Count;
        }

        public static class Reports
        {
            public static int Make()
            {
                Monitor.Enter(Shared.Gate);
                try
                {
                    return Monitor.IsEntered(Shared.Gate) ? 7 : 0;
                }
                finally
                {
                    Monitor.Exit(Shared.Gate);
                }
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                lock (Shared.Gate)
                {
                    Shared.Count += input;
                }
                if (input > 100) Shared.Count += LazyModule.LoadAsync("reports", () => Reports.Make()).GetAwaiter().GetResult();
                return Shared.Count;
            }
        }
        """;

    // NW1022: a body that is not a lambda written at the call, and a piece name that is not a constant.
    private const string UnsplittableSource = """
        using System;
        using NetWasm.Splitting;

        public static class Parts
        {
            public static int Named() => 5;
            public static int Other(int value) => value + 1;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var name = input > 100 ? "far" : "near";
                var first = LazyModule.LoadAsync("group", Parts.Named).GetAwaiter().GetResult();
                var second = LazyModule.LoadAsync(name, () => Parts.Other(input)).GetAwaiter().GetResult();
                var third = LazyModule.LoadAsync(input > 100 ? "far" : "near", () => Parts.Other(2)).GetAwaiter().GetResult();
                var fourth = LazyModule.LoadAsync("Upper", () => Parts.Other(3)).GetAwaiter().GetResult();
                return first + second + third + fourth;
            }
        }
        """;

    // A program that never names a piece.
    private const string UnmarkedSource = """
        using System;
        using System.Collections.Generic;
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var values = new List<string> { "a", input.ToString() };
                try { if (values.Count == 2) throw new InvalidOperationException(values[1]); }
                catch (InvalidOperationException exception) { return exception.Message.Length + 40; }
                return 0;
            }
        }
        """;

    // A body whose delegate the program also keeps in a field of its own: the main module can call it before the
    // piece loads, so the call does not split.
    private const string EscapingBodySource = """
        using System;
        using System.Runtime.CompilerServices;
        using NetWasm.Splitting;

        public static class Hidden
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Compute(int input) => input * 7 + 1;
        }

        public static class EntryPoint
        {
            private static Func<int> s_saved = () => 0;

            public static int Run(int input)
            {
                _ = LazyModule.LoadAsync("saved", s_saved = () => Hidden.Compute(input));
                return s_saved();
            }
        }
        """;

    // Calls into a piece the vertical slice does not otherwise make: a function pointer the piece takes and the main
    // module calls (calli), a generic virtual method of a type only the piece constructs, and a static field whose
    // initializer only the piece runs. The pieces are not linked until a call needs them, so main-module code that
    // runs first (the static constructors the runtime runs, say) must not reach their code.
    private const string MoreCallKindsSource = """
        using System;
        using System.Runtime.CompilerServices;
        using NetWasm.Splitting;

        public interface IConverter { string Convert<T>(T value); }

        public sealed class Brackets : IConverter
        {
            public string Convert<T>(T value) => "[" + value!.ToString() + "]";
        }

        public static unsafe class Ops
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Triple(int value) => value * 3 + Settings.Offset;
            public static nint Pick() => (nint)(delegate*<int, int>)&Triple;
        }

        public static class Settings
        {
            public static int Offset = DateTime.MinValue.Year + 1;
        }

        public static unsafe class EntryPoint
        {
            private static T Wait<T>(System.Threading.Tasks.Task<T> task) => task.GetAwaiter().GetResult();

            public static int Run(int input)
            {
                if (input < 0) return -1;
                if (input < 10) return input + 1;
                var pointer = (delegate*<int, int>)Wait(LazyModule.LoadAsync("ops", () => Ops.Pick()));
                var converter = Wait(LazyModule.LoadAsync("convert", () => (IConverter)new Brackets()));
                return pointer(input) + converter.Convert(input).Length * 100 + converter.Convert("abc").Length * 1000;
            }
        }
        """;

    // Asynchronous bodies (LoadAsync's Func<Task<T>> and Func<Task> overloads), whose awaits the piece's code runs.
    private const string AsyncBodySource = """
        using System;
        using System.Threading.Tasks;
        using NetWasm.Splitting;

        public static class Feed
        {
            public static int Touched;
            public static async Task<int> Fetch(int value) { await Task.FromResult(0); return value * 2 + 1; }
            public static async Task Touch(int value) { await Task.FromResult(0); Touched += value; }
        }

        public static class EntryPoint
        {
            private static async Task<int> Open(int input)
            {
                var total = await LazyModule.LoadAsync("feed", async () =>
                {
                    var first = await Feed.Fetch(input);
                    return first + await Feed.Fetch(first);
                });
                await LazyModule.LoadAsync("feed", async () => await Feed.Touch(input));
                return total * 10 + Feed.Touched;
            }

            public static int Run(int input) => Open(input).GetAwaiter().GetResult();
        }
        """;

    // A library's own wrapper, marked [LazyLoadForwarder]: Lazy.Load takes the piece name and the body, then a
    // fallback after them, and keeps them in a view that calls LoadAsync only when it opens. The call to Load splits as
    // a LoadAsync call would, for a closure and for a cached static lambda; the view's LoadAsync passes on a name and a
    // body it did not make, so the build says nothing about it. Spaced is marked but puts a parameter between the name
    // and the body, which the build reports, and its call stays in the main module.
    private const string ForwarderSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;
        using NetWasm.Splitting;

        public static class Charts
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Draw(int points)
            {
                var total = 0;
                for (var i = 1; i <= points; i++) total += i * i;
                return total;
            }
        }

        public static class Maps
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Plot(int x) => x * 11 + 3;
        }

        public sealed class LazyView
        {
            private readonly string _piece;
            private readonly Func<int> _body;

            public LazyView(string piece, Func<int> body, int fallback)
            {
                _piece = piece;
                _body = body;
                Fallback = fallback;
            }

            public int Fallback { get; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public Task<int> OpenAsync() => LazyModule.LoadAsync(_piece, _body);
        }

        public static class Lazy
        {
            [LazyLoadForwarder(nameof(piece), nameof(body))]
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static LazyView Load(string piece, Func<int> body, int fallback = -1) => new(piece, body, fallback);

            [LazyLoadForwarder(nameof(piece), nameof(body))]
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static Task<int> Spaced(string piece, int unused, Func<int> body) => LazyModule.LoadAsync(piece, body);
        }

        public static class EntryPoint
        {
            private static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

            public static int Run(int input)
            {
                var charts = Lazy.Load("charts", () => Charts.Draw(input), fallback: input + 1);
                var maps = Lazy.Load("maps", () => Maps.Plot(2));
                var spaced = Wait(Lazy.Spaced("spaced", 0, () => 5));
                return Wait(charts.OpenAsync()) * 1000 + Wait(maps.OpenAsync()) * 10 + charts.Fallback - input +
                    maps.Fallback + spaced;
            }
        }
        """;

    // A forwarder whose piece parameter follows another string: the name is the argument right before the body, so
    // a constant label before a piece name held in a local is not taken for the name.
    private const string LabeledForwarderSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;
        using NetWasm.Splitting;

        public static class Lazy
        {
            [LazyLoadForwarder(nameof(piece), nameof(body))]
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static Task<int> Labeled(string label, string piece, Func<int> body) =>
                LazyModule.LoadAsync(piece, body);
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var name = input > 100 ? "far" : "near";
                var cached = Lazy.Labeled("other", name, () => 5).GetAwaiter().GetResult();
                var closure = Lazy.Labeled("other", name, () => input * 2).GetAwaiter().GetResult();
                return cached * 100 + closure;
            }
        }
        """;

    internal static CompilationResult Compile(TestAssets assets, string name, string source, bool split,
        WasmTarget target = WasmTarget.Wasm32, FinalWasmOptimization optimization = FinalWasmOptimization.O0,
        ILoggerProvider? logs = null)
    {
        var assembly = source.Contains("unsafe", StringComparison.Ordinal)
            ? assets.CompileOptimizedUnsafeSource(name, source)
            : assets.CompileOptimizedSource(name, source);
        var options = new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization)
        {
            CodeSplitting = split,
        };
        if (logs is null) return NetWasmCompiler.Compile(options);
        using var services = new ServiceCollection().AddNetWasmCompiler().AddSingleton(logs).BuildServiceProvider();
        return services.GetRequiredService<INetWasmCompiler>().Compile(options);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O2)]
    public void SplitProgramRunsAsTheUnsplitProgramDoes(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var whole = Compile(assets, "SplitWhole", TwoPieceSource, split: false, target, optimization);
        var split = Compile(assets, "SplitCut", TwoPieceSource, split: true, target, optimization);
        Assert.Empty(whole.Pieces);
        Assert.Equal(["editor", "reports"], split.Pieces.Select(piece => piece.Name));
        Assert.Equal([0, 1], split.Pieces.Select(piece => piece.Number));
        Assert.Equal(255, CompilerTestSupport.ExecuteWithStandardWasiNode(
            whole.ApplicationModule, assets.Directory, 4, target, whole.StaticDataEnd));
        Assert.Equal(255, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [.. split.Pieces.Select(piece => piece.Module)], assets.Directory, 4, target,
            split.StaticDataEnd));
        // The main module is the smaller for what the pieces took.
        Assert.True(split.ApplicationModule.Length < whole.ApplicationModule.Length,
            $"{split.ApplicationModule.Length} >= {whole.ApplicationModule.Length}");
    }

    [Fact]
    public void EachPieceTakesTheCodeOnlyItsBodiesReach()
    {
        using var assets = TestAssets.Create();
        var split = Compile(assets, "SplitPartition", TwoPieceSource, split: true);
        var editor = split.Pieces.Single(piece => piece.Name == "editor");
        var reports = split.Pieces.Single(piece => piece.Name == "reports");
        // The partition is by what each body reaches, so these methods are kept out of line to be named.
        // Static calls, overrides and an interface method only the piece constructs, a generic only it instantiates,
        // a delegate's target it creates, and its exception's constructor.
        Assert.Contains(reports.Methods, method => method.Contains("Reports::Make", StringComparison.Ordinal));
        Assert.Contains(reports.Methods, method => method.Contains("ReportWidget::Render", StringComparison.Ordinal));
        Assert.Contains(reports.Methods, method => method.Contains("ReportWidget::Weight", StringComparison.Ordinal));
        Assert.Contains(reports.Methods, method => method.Contains("Square::Area", StringComparison.Ordinal));
        Assert.Contains(reports.Methods, method => method.Contains("Box", StringComparison.Ordinal));
        Assert.Contains(reports.Methods, method => method.Contains("Reports::Fail", StringComparison.Ordinal));
        Assert.Contains(editor.Methods, method => method.Contains("Editor::Edit", StringComparison.Ordinal));
        // Neither piece takes the other's code, the entry point, or what both use.
        Assert.DoesNotContain(reports.Methods, method => method.Contains("Editor::", StringComparison.Ordinal));
        Assert.DoesNotContain(editor.Methods, method => method.Contains("Reports::", StringComparison.Ordinal));
        Assert.DoesNotContain(split.Pieces.SelectMany(piece => piece.Methods),
            method => method.Contains("EntryPoint::Run", StringComparison.Ordinal) ||
                method.Contains("LazyModule", StringComparison.Ordinal));
        // What both pieces use (StringBuilder, say, which Reports.Make's string concatenation does not reach) is the
        // piece's only when the other does not reach it.
        Assert.Contains(editor.Methods, method => method.Contains("StringBuilder::Append", StringComparison.Ordinal));
    }

    [Fact]
    public void PiecesLinkOnlyToTheMainModule()
    {
        using var assets = TestAssets.Create();
        var split = Compile(assets, "SplitLinkage", TwoPieceSource, split: true);
        var main = WasmImportsAndExports(split.ApplicationModule);
        Assert.Contains(("export", "netwasm.split.table"), main);
        Assert.Contains(("export", "netwasm.split.memory"), main);
        foreach (var piece in split.Pieces)
        {
            var linkage = WasmImportsAndExports(piece.Module);
            Assert.DoesNotContain(linkage, item => item.Kind == "export");
            Assert.All(linkage, item => Assert.StartsWith("netwasm.split.main/", item.Name, StringComparison.Ordinal));
            // Each function a piece imports is one the main module exports for it.
            foreach (var (_, name) in linkage)
                Assert.Contains(("export", "netwasm.split." + name["netwasm.split.main/".Length..]), main);
        }
    }

    // A program-fact answer the whole program gives only because of the piece's code. The main module is compiled with
    // that answer and runs before the piece loads, so the code the answer keeps stays in the main module: the await's
    // direct-call request (RuntimeAsync.CallDirectVirtual and DeclineDirect), a lock's ownership record, and the entry
    // that catches for an ambient context.
    [Theory]
    [InlineData("SplitDirectRequest", FinalWasmOptimization.O0, 5, 6, 500, 501 + 50000)]
    [InlineData("SplitDirectRequest", FinalWasmOptimization.O2, 5, 6, 500, 501 + 50000)]
    [InlineData("SplitContextChange", FinalWasmOptimization.O0, 5, 6, 500, 501 + 9000)]
    [InlineData("SplitContextChange", FinalWasmOptimization.O2, 5, 6, 500, 501 + 9000)]
    [InlineData("SplitMonitorOwnership", FinalWasmOptimization.O0, 5, 5, 500, 507)]
    [InlineData("SplitMonitorOwnership", FinalWasmOptimization.O2, 5, 5, 500, 507)]
    public void CodeAWholeProgramFactKeepsBecauseOfAPieceStaysInTheMainModule(
        string name, FinalWasmOptimization optimization, int early, int earlyResult, int late, int lateResult)
    {
        using var assets = TestAssets.Create();
        var source = name switch
        {
            "SplitDirectRequest" => DirectRequestSource,
            "SplitContextChange" => ContextChangeSource,
            _ => MonitorOwnershipSource,
        };
        var split = Compile(assets, name, source, split: true, optimization: optimization);
        var reports = Assert.Single(split.Pieces);
        Assert.Contains(reports.Methods, method => method.Contains("Reports::Make", StringComparison.Ordinal));
        var modules = split.Pieces.Select(piece => piece.Module).ToArray();
        Assert.Equal(lateResult, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, modules, assets.Directory, late, WasmTarget.Wasm32, split.StaticDataEnd));
        // With no piece linked, the code that runs first must all be in the main module.
        Assert.Equal(earlyResult, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, modules, assets.Directory, early, WasmTarget.Wasm32, split.StaticDataEnd,
            piecesLinked: false));
    }

    [Fact]
    public void AStandInWhosePieceIsNotLoadedThrows()
    {
        using var assets = TestAssets.Create();
        var split = Compile(assets, "SplitNotLoaded", NotLoadedSource, split: true);
        var heavy = Assert.Single(split.Pieces);
        Assert.Equal("heavy", heavy.Name);
        var modules = split.Pieces.Select(piece => piece.Module).ToArray();
        Assert.Equal(55, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, modules, assets.Directory, 6, WasmTarget.Wasm32, split.StaticDataEnd));
        Assert.Equal(7, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, modules, assets.Directory, 6, WasmTarget.Wasm32, split.StaticDataEnd,
            piecesLinked: false, pieceNames: [.. split.Pieces.Select(piece => piece.Name)]));
    }

    [Fact]
    public void CallsSplittingCannotCutStayInTheMainModuleWithAWarning()
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var split = Compile(assets, "SplitUnsplittable", UnsplittableSource, split: true, logs: logs);
        Assert.Empty(split.Pieces);
        var warnings = logs.Entries.Where(entry => entry.Id.Name == "NW1022").Select(entry => entry.Message).ToArray();
        Assert.Equal(4, warnings.Length);
        Assert.Single(warnings, message => message.Contains("not a lambda", StringComparison.Ordinal));
        Assert.Equal(2, warnings.Count(message => message.Contains("not a constant string", StringComparison.Ordinal)));
        Assert.Single(warnings, message => message.Contains("'Upper' is not", StringComparison.Ordinal));
        Assert.Equal(18, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [], assets.Directory, 5, WasmTarget.Wasm32, split.StaticDataEnd));
    }

    [Fact]
    public void AForwarderTakesItsPieceNameOnlyFromTheArgumentBeforeItsBody()
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var split = Compile(assets, "SplitLabeled", LabeledForwarderSource, split: true, logs: logs);
        Assert.Empty(split.Pieces);
        var warnings = logs.Entries.Where(entry => entry.Id.Name == "NW1022").Select(entry => entry.Message).ToArray();
        Assert.Equal(2, warnings.Length);
        Assert.All(warnings, message => Assert.Contains("not a constant string", message, StringComparison.Ordinal));
        Assert.Equal(512, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [], assets.Directory, 6, WasmTarget.Wasm32, split.StaticDataEnd));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O2)]
    public void SplittingAProgramThatNamesNoPieceChangesNoByte(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var off = Compile(assets, "SplitOff", UnmarkedSource, split: false, optimization: optimization);
        var on = Compile(assets, "SplitOn", UnmarkedSource, split: true, optimization: optimization);
        Assert.Empty(on.Pieces);
        Assert.Equal(off.ApplicationModule, on.ApplicationModule);
        Assert.Equal(41, CompilerTestSupport.ExecuteWithStandardWasiNode(
            on.ApplicationModule, assets.Directory, 3, WasmTarget.Wasm32, on.StaticDataEnd));
    }

    [Fact]
    public void LoadAsyncAwaitedInAnAsyncMethodSplits()
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var split = Compile(assets, "SplitAsync", AsyncSource, split: true, logs: logs);
        Assert.DoesNotContain(logs.Entries, entry => entry.Id.Name == "NW1022");
        var piece = Assert.Single(split.Pieces);
        Assert.Equal("charts", piece.Name);
        Assert.Contains(piece.Methods, method => method.Contains("Charts::Draw", StringComparison.Ordinal));
        // 5 * 10 + 9 + 5, then the cleared count.
        Assert.Equal(64, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [.. split.Pieces.Select(item => item.Module)], assets.Directory, 5,
            WasmTarget.Wasm32, split.StaticDataEnd));
    }

    [Fact]
    public void ABodyTheProgramAlsoKeepsElsewhereDoesNotSplit()
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var split = Compile(assets, "SplitEscape", EscapingBodySource, split: true, logs: logs);
        Assert.Empty(split.Pieces);
        Assert.Single(logs.Entries, entry => entry.Id.Name == "NW1022" &&
            entry.Message.Contains("also stored in a field", StringComparison.Ordinal));
        // The main module calls the kept delegate before any piece is linked.
        Assert.Equal(29, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [], assets.Directory, 4, WasmTarget.Wasm32, split.StaticDataEnd,
            piecesLinked: false));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O2)]
    public void FunctionPointersGenericVirtualMethodsAndStaticsReachIntoAPiece(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var whole = Compile(assets, "SplitKindsWhole", MoreCallKindsSource, split: false, optimization: optimization);
        var split = Compile(assets, "SplitKinds", MoreCallKindsSource, split: true, optimization: optimization);
        Assert.Equal(["convert", "ops"], split.Pieces.Select(piece => piece.Name));
        if (optimization == FinalWasmOptimization.O0)
        {
            var ops = split.Pieces.Single(piece => piece.Name == "ops");
            var convert = split.Pieces.Single(piece => piece.Name == "convert");
            Assert.Contains(ops.Methods, method => method.Contains("Ops::Triple", StringComparison.Ordinal));
            Assert.Contains(ops.Methods, method => method.Contains("Settings::.cctor", StringComparison.Ordinal));
            // Brackets.Convert<int> and Convert<string>, named by token as generic method instances are.
            Assert.Contains(convert.Methods, method => method.Contains("Brackets::", StringComparison.Ordinal) &&
                method.EndsWith("<primitive:i4>", StringComparison.Ordinal));
            Assert.Contains(convert.Methods, method => method.Contains("Brackets::", StringComparison.Ordinal) &&
                method.EndsWith("<primitive:string>", StringComparison.Ordinal));
        }
        var modules = split.Pieces.Select(piece => piece.Module).ToArray();
        // 12 * 3 + 2, "[12]" and "[abc]".
        const int expected = 38 + 400 + 5000;
        Assert.Equal(expected, CompilerTestSupport.ExecuteWithStandardWasiNode(
            whole.ApplicationModule, assets.Directory, 12, WasmTarget.Wasm32, whole.StaticDataEnd));
        Assert.Equal(expected, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, modules, assets.Directory, 12, WasmTarget.Wasm32, split.StaticDataEnd));
        // Main-module code alone, with no piece linked, runs as it does unsplit.
        Assert.Equal(5, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, modules, assets.Directory, 4, WasmTarget.Wasm32, split.StaticDataEnd,
            piecesLinked: false));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O2)]
    public void AsynchronousBodiesSplit(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var split = Compile(assets, "SplitAsyncBodies", AsyncBodySource, split: true, optimization: optimization, logs: logs);
        Assert.DoesNotContain(logs.Entries, entry => entry.Id.Name == "NW1022");
        var piece = Assert.Single(split.Pieces);
        if (optimization == FinalWasmOptimization.O0)
            Assert.Contains(piece.Methods, method => method.Contains("Feed::Fetch", StringComparison.Ordinal));
        // Fetch(3) = 7, Fetch(7) = 15, so 22 * 10 + 3.
        Assert.Equal(223, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [.. split.Pieces.Select(item => item.Module)], assets.Directory, 3,
            WasmTarget.Wasm32, split.StaticDataEnd));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O2)]
    public void CallsToAMarkedForwarderSplitAsLoadAsyncCallsDo(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var whole = Compile(assets, "SplitForwarderWhole", ForwarderSource, split: false, optimization: optimization);
        var split = Compile(assets, "SplitForwarder", ForwarderSource, split: true, optimization: optimization, logs: logs);
        Assert.Equal(["charts", "maps"], split.Pieces.Select(piece => piece.Name));
        var warning = Assert.Single(logs.Entries, entry => entry.Id.Name == "NW1022");
        Assert.Contains("Lazy::Spaced", warning.Message, StringComparison.Ordinal);
        Assert.Contains("does not come right after", warning.Message, StringComparison.Ordinal);
        if (optimization == FinalWasmOptimization.O0)
        {
            Assert.Contains(split.Pieces.Single(piece => piece.Name == "charts").Methods,
                method => method.Contains("Charts::Draw", StringComparison.Ordinal));
            Assert.Contains(split.Pieces.Single(piece => piece.Name == "maps").Methods,
                method => method.Contains("Maps::Plot", StringComparison.Ordinal));
        }
        // Draw(3) = 14, Plot(2) = 25, the fallbacks 4 and -1, and Spaced's 5.
        const int expected = 14 * 1000 + 25 * 10 + 4 - 3 - 1 + 5;
        Assert.Equal(expected, CompilerTestSupport.ExecuteWithStandardWasiNode(
            whole.ApplicationModule, assets.Directory, 3, WasmTarget.Wasm32, whole.StaticDataEnd));
        Assert.Equal(expected, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [.. split.Pieces.Select(piece => piece.Module)], assets.Directory, 3,
            WasmTarget.Wasm32, split.StaticDataEnd));
    }

    [Fact]
    public void SplittingABuildNoJavaScriptHostLoadsIsAnError()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("SplitHostless", UnmarkedSource);
        var wit = Path.Combine(assets.Root, "tests", "NetWasm.Compiler.Tests", "Fixtures", "scalar-component.wit");
        foreach (var options in new[]
        {
            new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
                EntryPointKind: CompilerEntryPointKind.Library, WitPath: wit) { PlainCoreModule = true, CodeSplitting = true },
            new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], WitPath: wit) { CodeSplitting = true },
        })
        {
            var exception = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(options));
            Assert.Equal(DiagnosticCode.CodeSplitting, exception.Diagnostic.Code);
            Assert.Contains("code splitting needs the JavaScript host", exception.Message, StringComparison.Ordinal);
        }
    }

    // Each import as "module/name" and each export's name, by kind.
    private static List<(string Kind, string Name)> WasmImportsAndExports(byte[] module)
    {
        var items = new List<(string, string)>();
        var position = 8;
        uint Leb()
        {
            uint value = 0;
            for (var shift = 0; ; shift += 7)
            {
                var b = module[position++];
                value |= (uint)(b & 0x7f) << shift;
                if ((b & 0x80) == 0) return value;
            }
        }
        string Name()
        {
            var length = (int)Leb();
            var text = System.Text.Encoding.UTF8.GetString(module, position, length);
            position += length;
            return text;
        }
        void Limits()
        {
            var flags = Leb();
            Leb();
            if ((flags & 1) != 0) Leb();
        }
        while (position < module.Length)
        {
            var id = module[position++];
            var size = (int)Leb();
            var end = position + size;
            if (id == 2)
            {
                for (var count = Leb(); count > 0; count--)
                {
                    var name = Name() + "/" + Name();
                    switch (module[position++])
                    {
                        case 0: Leb(); break;
                        case 1: position++; Limits(); break;
                        case 2: Limits(); break;
                        case 3: position += 2; break;
                        case 4: position++; Leb(); break;
                    }
                    items.Add(("import", name));
                }
            }
            else if (id == 7)
            {
                for (var count = Leb(); count > 0; count--)
                {
                    items.Add(("export", Name()));
                    position++;
                    Leb();
                }
            }
            position = end;
        }
        return items;
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<(LogLevel Level, EventId Id, string Message)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                Entries.Enqueue((logLevel, eventId, formatter(state, exception)));
        }
        public void Dispose() { }
    }
}
