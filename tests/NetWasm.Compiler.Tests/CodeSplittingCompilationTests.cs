// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Splitting;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Splitting;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.Logging;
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

    // A piece whose code runs before it loads finds its stand-in's slot empty: the host names the piece and the program
    // stops with a trap. The program's catch never runs: the caller may hold references the collector does not see, so
    // nothing of the program may run after it.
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
                catch (Exception)
                {
                    return 7;
                }
            }
        }
        """;

    // A marked forwarder that runs its body itself, in a program that never calls LoadAsync: nothing can load a piece, so
    // the call is no split point (NW1022) and runs its body from the main module.
    private const string LoaderlessSource = """
        using System;
        using System.Runtime.CompilerServices;
        using NetWasm.Splitting;

        public static class Early
        {
            [LazyLoadForwarder(nameof(piece), nameof(body))]
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Run(string piece, Func<int> body) => body();
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                try
                {
                    return Early.Run("early", () => input * 3 + 1);
                }
                catch (Exception)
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
    // entering a monitor records nothing: with the recording in the piece, the lock would run the piece's code before
    // it loaded.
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

    // The main module calls Mix twice and the piece calls it once more. Three calls are too many to inline at each, so the
    // main module calls it; the program without the piece has only two, and inlines both.
    private const string CallCountSource = """
        using NetWasm.Splitting;

        public static class Mixer
        {
            public static int Mix(int v)
            {
                var a = v ^ (v >>> 7); a += v * 31; a ^= a << 9; a -= v / 3; a = (a ^ (a >>> 5)) * 17; a += a % 1021; a ^= a >> 3;
                var b = a * 7 + v; b ^= b << 13; b ^= b >>> 17; b ^= b << 5; b += a % 509; b = b * 33 ^ a; b -= b / 7; b ^= a >> 11;
                var c = a - b; c = c * 41 + (b >>> 3); c ^= c << 7; c += b % 251; c = (c ^ (c >>> 9)) * 13; c -= a / 11; c ^= b << 2;
                var d = c + b * 3; d ^= d >>> 12; d ^= d << 25; d ^= d >>> 27; d += c % 127; d = d * 19 ^ b; d -= c / 13; d ^= a << 4;
                a = d * 5 + c; a ^= a << 3; a += b / 17; a = (a ^ (a >>> 6)) * 11; a -= d % 97; a ^= c >> 2; a += d << 1;
                b = a * 29 - d; b ^= b >>> 4; b += c / 19; b = (b ^ (b << 11)) * 3; b -= a % 89; b ^= d >> 5; b += c << 2;
                return (a ^ b ^ c ^ d) & 0xffff;
            }
        }

        public static class Reports
        {
            public static int Make(int x) => Mixer.Mix(x + 5) * 3;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var total = Mixer.Mix(input);
                total += Mixer.Mix(input + 1) >> 1;
                if (input > 100) total += LazyModule.LoadAsync("reports", () => Reports.Make(input)).GetAwaiter().GetResult();
                return total;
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

    // Bodies C# caches in a field of a closure, because each is made in a nested lambda or a loop that can run more
    // than once while the closure lives: a nested lambda's own closure, a loop's closure through the method's local, a
    // parent closure through a nested one's link, a forwarder's call with an argument after the body, an await in an
    // async method, and a generic method's closure in a nested lambda and in a loop (its fields read through the
    // closure's generic instance). Each body is made twice, the second time from the cache.
    private const string ClosureCachedSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;
        using NetWasm.Splitting;

        public static class Pages
        {
            public static int Opened;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int User(int id) { Opened++; return id * 10 + 1; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Row(int id) { Opened++; return id + 100; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Nested(int id) { Opened++; return id * 3; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Routed(int id) { Opened++; return id * 7; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Fetched(int id) { Opened++; return id + 1000; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Generic<T>(T id) { Opened++; return id is int value ? value * 11 : -1; }
        }

        public static class Lazy
        {
            [LazyLoadForwarder(nameof(piece), nameof(body))]
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static Task<int> View(string piece, Func<int> body, int fallback) =>
                LazyModule.LoadAsync(piece, body);
        }

        public static class EntryPoint
        {
            private static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();
            private static Func<Task<int>> Wrap(Func<Task<int>> inner) => inner;
            private static Func<int, Func<Task<int>>> Wrap2(Func<int, Func<Task<int>>> inner) => inner;

            // The bodies use only an outer variable and are made in a nested lambda or a loop, so C# caches each
            // delegate in a field of that variable's closure; each is made twice, the second time from the cache.
            private static async Task<int> Fetch(int input)
            {
                var total = 0;
                for (var i = 0; i < 2; i++) total += await LazyModule.LoadAsync("fetch", () => Pages.Fetched(input));
                return total;
            }

            // A generic method's closure: its fields are read through the closure's generic instance.
            private static Func<Task<int>> Generic<T>(T id) =>
                Wrap(() => LazyModule.LoadAsync("generic", () => Pages.Generic(id)));

            private static int GenericLoop<T>(T id)
            {
                var sum = 0;
                for (var i = 0; i < 2; i++) sum += Wait(LazyModule.LoadAsync("generic", () => Pages.Generic(id)));
                return sum;
            }

            public static int Run(int input)
            {
                // The nested lambda's own closure.
                Func<int, Func<Task<int>>> user = id => Wrap(() => LazyModule.LoadAsync("users", () => Pages.User(id)));
                var users = user(input);
                var total = Wait(users()) + Wait(users());
                // A loop: the method's closure, through its local.
                for (var i = 0; i < 2; i++) total += Wait(LazyModule.LoadAsync("rows", () => Pages.Row(input)));
                // A nested lambda with a closure of its own: the parent's closure through its link.
                Func<int, Func<int, Func<Task<int>>>> nested = id => Wrap2(n => Wrap(() =>
                    n > 0 ? LazyModule.LoadAsync("nested", () => Pages.Nested(id)) : Task.FromResult(0)));
                var inner = nested(input)(1);
                total += Wait(inner()) + Wait(inner());
                // A forwarder, with an argument after the body.
                Func<int, Func<Task<int>>> routed = id => Wrap(() => Lazy.View("routes", () => Pages.Routed(id), -1));
                var route = routed(input);
                total += Wait(route()) + Wait(route());
                // An await in an async method.
                total += Wait(Fetch(input));
                var generic = Generic(input);
                total += Wait(generic()) + Wait(generic()) + GenericLoop(input);
                return total + Pages.Opened;
            }
        }
        """;

    // NW1022 for calls whose body C# caches in a closure's field but that break another rule, and for lambdas made at
    // a call with a name that is not a constant, which are never taken for a library handing on a body.
    private const string ClosureCachedWarningsSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;
        using NetWasm.Splitting;

        public static class Parts
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int A(int value) => value + 1;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int B(int value) => value + 2;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int C(int value) => value + 3;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int D(int value) => value + 4;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int E(int value) => value + 5;
        }

        public sealed class Holder { public Func<int>? Kept; }

        public static class EntryPoint
        {
            private static Func<int>? s_saved;
            private static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();
            private static Func<Task<int>> Wrap(Func<Task<int>> inner) => inner;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Func<int> Wrapped(Func<int> body) => body;
            private static Func<int>? s_last;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Func<int> Compose(Func<int> body, Func<int, int> after) => () => after(body());

            // A library handing on a body it holds: stored as it goes, or wrapped with a lambda of its own.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Task<int> HandOnStored(string piece, Func<int> body) => LazyModule.LoadAsync(piece, s_last = body);
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Task<int> HandOnKept(string piece, Func<int> body, Holder holder) =>
                LazyModule.LoadAsync(piece, holder.Kept = body);
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Task<int> HandOnComposed(string piece, Func<int> body) =>
                LazyModule.LoadAsync(piece, Compose(body, x => x));

            public static int Run(int input)
            {
                var name = input > 100 ? "far" : "near";
                // C#'s closure cache with a name that is not a constant.
                Func<int, Func<Task<int>>> named = id => Wrap(() => LazyModule.LoadAsync(name, () => Parts.A(id)));
                var total = Wait(named(input)());
                // C#'s closure cache, and the program keeps the delegate in a static field too.
                Func<int, Func<Task<int>>> saved = id => Wrap(() => LazyModule.LoadAsync("saved", s_saved = () => Parts.B(id)));
                total += Wait(saved(input)()) + s_saved!();
                // The program keeps the delegate in an object's field.
                var holder = new Holder();
                total += Wait(LazyModule.LoadAsync("kept", holder.Kept = () => Parts.C(input))) + holder.Kept();
                // A lambda kept in a local, and one handed through a method, with a name that is not a constant.
                Func<int> local;
                total += Wait(LazyModule.LoadAsync(name, local = () => Parts.D(input))) + local();
                total += Wait(LazyModule.LoadAsync(name, Wrapped(() => Parts.E(input))));
                // Bodies handed on, which say nothing.
                total += Wait(HandOnStored(name, () => Parts.A(input))) + Wait(HandOnKept(name, () => Parts.B(input), holder)) +
                    Wait(HandOnComposed(name, () => Parts.C(input)));
                return total;
            }
        }
        """;

    // A program that never names a piece.
    private const string UnmarkedSource = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var values = new List<string> { "a", input.ToString() };
                try { if (values.Count == 2) throw new InvalidOperationException(values[1]); }
                catch (InvalidOperationException exception)
                {
                    return exception.Message.Length + 40 + LazyModuleHost.LoadFromHostAsync(0) +
                        NetWasm.Splitting.Loader.LoadFromHostAsync(0);
                }
                return 0;
            }
        }

        // Methods named as the one whose reach keeps the stand-ins' callee, in types that are not the core library's:
        // they keep nothing of code splitting.
        public static class LazyModuleHost
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int LoadFromHostAsync(int value) => value;
        }

        namespace NetWasm.Splitting
        {
            public static class Loader
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int LoadFromHostAsync(int value) => value;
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

    // A piece that stores references into an object the main module made, which a collector with generations records.
    private const string ReferenceStoresSource = """
        using System;
        using System.Runtime.CompilerServices;
        using NetWasm.Splitting;

        public sealed class Holder { public object? Value; public Holder? Next; }

        public static class Links
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Fill(Holder holder, int count)
            {
                for (var index = 0; index < count; index++)
                    holder.Next = new Holder { Value = index.ToString(), Next = holder.Next };
                var length = 0;
                for (var node = holder.Next; node is not null; node = node.Next) length += ((string)node.Value!).Length;
                return length;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var holder = new Holder();
                var length = LazyModule.LoadAsync("links", () => Links.Fill(holder, input)).GetAwaiter().GetResult();
                return length * 10 + (holder.Next is null ? 0 : 1);
            }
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

    // A piece's failed checks throw through the main module's throw functions: one the piece catches itself, and one
    // that leaves the piece through the task its load returns.
    private const string PieceThrowsSource = """
        using System;
        using System.Runtime.CompilerServices;
        using NetWasm.Splitting;

        public static class Checks
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Pick(int[] values, int index, int divisor) => values[index] / divisor;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Guarded(int[] values, int index)
            {
                try { return Pick(values, index, 1); }
                catch (IndexOutOfRangeException) { return -100; }
            }
        }

        public static class EntryPoint
        {
            private static T Wait<T>(System.Threading.Tasks.Task<T> task) => task.GetAwaiter().GetResult();

            public static int Run(int input)
            {
                if (input < 0) return -1;
                var values = new[] { 10, 20, 30 };
                var guarded = Wait(LazyModule.LoadAsync("checks", () => Checks.Guarded(values, input)));
                try
                {
                    return guarded + Wait(LazyModule.LoadAsync("checks", () => Checks.Pick(values, input, input - 1)));
                }
                catch (IndexOutOfRangeException) { return guarded * 1000 + 7; }
                catch (DivideByZeroException) { return guarded * 1000 + 9; }
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    public void APiecesFailedChecksThrowAsTheyDoUnsplit(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var whole = Compile(assets, "PieceThrowsWhole", PieceThrowsSource, split: false, target, optimization);
        var split = Compile(assets, "PieceThrows", PieceThrowsSource, split: true, target, optimization);
        var piece = Assert.Single(split.Pieces);
        Assert.Contains(piece.Methods, method => method.Contains("Checks::Pick", StringComparison.Ordinal));
        byte[][] modules = [piece.Module];
        // 10 - 10; 20, then 20 / 0; 30 + 30; -100 for the index the piece catches, then the one main catches.
        foreach (var (input, expected) in new[] { (0, 0), (1, 20009), (2, 60), (5, -99993) })
        {
            Assert.Equal(expected, CompilerTestSupport.ExecuteWithStandardWasiNode(
                whole.ApplicationModule, assets.Directory, input, target, whole.StaticDataEnd));
            Assert.Equal(expected, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
                split.ApplicationModule, modules, assets.Directory, input, target, split.StaticDataEnd));
        }
    }

    internal static CompilationResult Compile(TestAssets assets, string name, string source, bool split,
        WasmTarget target = WasmTarget.Wasm32, FinalWasmOptimization optimization = FinalWasmOptimization.O0,
        ILoggerProvider? logs = null, Action<IServiceCollection>? configure = null, RuntimeCollector? collector = null,
        bool optimizedIl = true, bool runtimeAsync = false)
    {
        var assembly = source.Contains("unsafe", StringComparison.Ordinal)
            ? assets.CompileOptimizedUnsafeSource(name, source)
            : runtimeAsync
                ? assets.CompileSourceWithCompiler(
                    name, source, TestAssets.RepositorySdkVersion, "latest", optimizedIl, ["runtime-async=on"])
                : optimizedIl ? assets.CompileOptimizedSource(name, source) : assets.CompileSource(name, source);
        var options = new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization)
        {
            CodeSplitting = split,
            Collector = collector,
        };
        if (logs is null && configure is null) return NetWasmCompiler.Compile(options);
        var collection = new ServiceCollection().AddNetWasmCompiler();
        if (logs is not null) collection.AddSingleton(logs);
        configure?.Invoke(collection);
        using var services = collection.BuildServiceProvider();
        return NetWasmCompiler.Compile(services, options);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O2)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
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
    // direct-call request (RuntimeAsync.CallDirectVirtual and DeclineDirect), a lock's ownership record, the entry that
    // catches for an ambient context, and a method the piece's call leaves too many call sites to inline.
    [Theory]
    [InlineData("SplitDirectRequest", FinalWasmOptimization.O0, "Reports::Make", 5, 6, 500, 501 + 50000)]
    [InlineData("SplitDirectRequest", FinalWasmOptimization.O2, "<Open>b__", 5, 6, 500, 501 + 50000)]
    [InlineData("SplitContextChange", FinalWasmOptimization.O0, "Reports::Make", 5, 6, 500, 501 + 9000)]
    [InlineData("SplitContextChange", FinalWasmOptimization.O2, "<Open>b__", 5, 6, 500, 501 + 9000)]
    [InlineData("SplitMonitorOwnership", FinalWasmOptimization.O0, "Reports::Make", 5, 5, 500, 507)]
    [InlineData("SplitMonitorOwnership", FinalWasmOptimization.O2, "Reports::Make", 5, 5, 500, 507)]
    [InlineData("SplitCallCount", FinalWasmOptimization.O1, "<Run>b__", 5, 54718, 105, 212133)]
    [InlineData("SplitCallCount", FinalWasmOptimization.O3, "<Run>b__", 5, 54718, 105, 212133)]
    public void CodeAWholeProgramFactKeepsBecauseOfAPieceStaysInTheMainModule(
        string name, FinalWasmOptimization optimization, string pieceMethod, int early, int earlyResult, int late, int lateResult)
    {
        using var assets = TestAssets.Create();
        var source = name switch
        {
            "SplitDirectRequest" => DirectRequestSource,
            "SplitContextChange" => ContextChangeSource,
            "SplitCallCount" => CallCountSource,
            _ => MonitorOwnershipSource,
        };
        var split = Compile(assets, name, source, split: true, optimization: optimization);
        var reports = Assert.Single(split.Pieces);
        // The piece's method that makes the report: the lambda it loads, once Make is inlined into it.
        Assert.Contains(reports.Methods, method => method.Contains(pieceMethod, StringComparison.Ordinal));
        var modules = split.Pieces.Select(piece => piece.Module).ToArray();
        Assert.Equal(lateResult, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, modules, assets.Directory, late, WasmTarget.Wasm32, split.StaticDataEnd));
        // With no piece linked, the code that runs first must all be in the main module.
        Assert.Equal(earlyResult, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, modules, assets.Directory, early, WasmTarget.Wasm32, split.StaticDataEnd,
            piecesLinked: false));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AStandInWhosePieceIsNotLoadedStopsTheProgram(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var split = Compile(assets, "SplitNotLoaded", NotLoadedSource, split: true, optimization: optimization);
        var heavy = Assert.Single(split.Pieces);
        Assert.Equal("heavy", heavy.Name);
        var modules = split.Pieces.Select(piece => piece.Module).ToArray();
        Assert.Equal(55, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, modules, assets.Directory, 6, WasmTarget.Wasm32, split.StaticDataEnd));
        var report = CompilerTestSupport.ExecuteSplitWithStandardWasiNodeExpectingStop(
            split.ApplicationModule, assets.Directory, 6, WasmTarget.Wasm32, split.StaticDataEnd,
            [.. split.Pieces.Select(piece => piece.Name)]);
        Assert.Contains("piece 'heavy' ran before the piece was loaded, so the program stops", report, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AProgramThatLoadsNoPieceSplitsNothing(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var split = Compile(assets, "SplitLoaderless", LoaderlessSource, split: true, optimization: optimization, logs: logs);

        Assert.Empty(split.Pieces);
        var warning = Assert.Single(logs.Entries, entry => entry.Id.Name == "NW1022");
        Assert.Equal("Lazily loaded piece 'early' stays in the main module: nothing in the program loads a piece (no call " +
            "reaches LazyModule.LoadAsync or PreloadAsync).", warning.Message);
        Assert.Equal(19, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [], assets.Directory, 6, WasmTarget.Wasm32, split.StaticDataEnd));
    }

    // A piece's function the splitter keeps in the main module (one that uses a table, takes a function reference or
    // uses a segment; the compiler's own output has few, so a splitter that keeps one stands in) is counted for its
    // piece and named at debug level, and the program still runs.
    [Fact]
    public void FunctionsThatCannotMoveAreCountedAndLogged()
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider(LogLevel.Debug);
        var splitter = new KeepingSplitter(new WasmModuleSplitter());
        var split = Compile(assets, "SplitKept", TwoPieceSource, split: true, logs: logs,
            configure: services => services.AddSingleton<IWasmModuleSplitter>(splitter));

        Assert.Equal(new[] { splitter.Piece == "editor" ? 1 : 0, splitter.Piece == "reports" ? 1 : 0 },
            split.Pieces.Select(piece => piece.KeptFunctionCount));
        var kept = Assert.Single(logs.Entries, entry => entry.Id.Name == "CodeSplittingKeptFunction");
        Assert.Equal(LogLevel.Debug, kept.Level);
        Assert.Matches(
            $@"^Code splitting keeps function {splitter.Function} \(.+\) of piece '{splitter.Piece}' in the main module: uses a table\.$",
            kept.Message);
        Assert.Equal(255, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [.. split.Pieces.Select(piece => piece.Module)], assets.Directory, 4, WasmTarget.Wasm32,
            split.StaticDataEnd));
    }

    // Keeps the last function of the first piece that asks for more than one in the main module, as the splitter does
    // for a function that uses a table.
    private sealed class KeepingSplitter(IWasmModuleSplitter inner) : IWasmModuleSplitter
    {
        public string? Piece { get; private set; }
        public uint Function { get; private set; }

        public WasmSplitResult Split(WasmSplitRequest request)
        {
            var index = request.Pieces.IndexOf(request.Pieces.First(piece => piece.Functions.Length > 1));
            var piece = request.Pieces[index];
            (Piece, Function) = (piece.Name, piece.Functions[^1]);
            var result = inner.Split(request with
            {
                Pieces = request.Pieces.SetItem(index, piece with { Functions = piece.Functions[..^1] }),
            });
            return result with { Kept = [.. result.Kept, (Function, "uses a table")] };
        }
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

    // Release and Debug IL, and the async method as Roslyn's state machine (which the compiler rewrites) and as
    // runtime-async IL (whose await the compiler turns into a request right after the body).
    [Theory]
    [InlineData(true, false, WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(true, false, WasmTarget.Wasm64, FinalWasmOptimization.O0)]
    [InlineData(true, false, WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(true, false, WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(true, false, WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(false, false, WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(false, false, WasmTarget.Wasm64, FinalWasmOptimization.O0)]
    [InlineData(false, false, WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(true, true, WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(true, true, WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(false, true, WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    public void BodiesCSharpCachesInAClosureFieldSplit(bool optimizedIl, bool runtimeAsync, WasmTarget target,
        FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var split = Compile(assets, "SplitClosureCached", ClosureCachedSource, split: true, target, optimization, logs,
            optimizedIl: optimizedIl, runtimeAsync: runtimeAsync);
        Assert.DoesNotContain(logs.Entries, entry => entry.Id.Name == "NW1022");
        Assert.Equal(["fetch", "generic", "nested", "routes", "rows", "users"], split.Pieces.Select(piece => piece.Name));
        // Each piece holds its page; a generic method's instance is named by its token and type arguments.
        foreach (var (name, method) in new[]
            {
                ("fetch", "Pages::Fetched"), ("generic", "Pages::0x"), ("nested", "Pages::Nested"),
                ("routes", "Pages::Routed"), ("rows", "Pages::Row"), ("users", "Pages::User"),
            })
        {
            Assert.Contains(split.Pieces.Single(piece => piece.Name == name).Methods,
                piece => piece.Contains(method, StringComparison.Ordinal));
        }
        // As desktop .NET: 51 * 2 + 105 * 2 + 15 * 2 + 35 * 2 + 1005 * 2 + 55 * 4, and the fourteen pages opened.
        Assert.Equal(2656, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [.. split.Pieces.Select(piece => piece.Module)], assets.Directory, 5, target,
            split.StaticDataEnd));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACallWithALambdaMadeAtItIsSplitOrSaysWhyNot(bool optimizedIl)
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var split = Compile(assets, "SplitClosureWarned", ClosureCachedWarningsSource, split: true, logs: logs,
            optimizedIl: optimizedIl);
        Assert.Empty(split.Pieces);
        var warnings = logs.Entries.Where(entry => entry.Id.Name == "NW1022").Select(entry => entry.Message).ToArray();
        Assert.Equal(4, warnings.Length);
        Assert.Single(warnings, message => message.Contains("not a constant string", StringComparison.Ordinal));
        Assert.Equal(2, warnings.Count(message => message.Contains("also stored in a field", StringComparison.Ordinal)));
        Assert.Single(warnings, message => message.Contains("not a delegate made at the call", StringComparison.Ordinal));
        // As desktop .NET: 6 + 7 * 2 + 8 * 2 + 9 * 2 + 10, then 6 + 7 + 8 handed on.
        Assert.Equal(85, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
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
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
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
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AsynchronousBodiesSplit(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var whole = Compile(assets, "SplitAsyncBodiesWhole", AsyncBodySource, split: false, optimization: optimization);
        var split = Compile(assets, "SplitAsyncBodies", AsyncBodySource, split: true, optimization: optimization, logs: logs);
        Assert.DoesNotContain(logs.Entries, entry => entry.Id.Name == "NW1022");
        var piece = Assert.Single(split.Pieces);
        if (optimization == FinalWasmOptimization.O0)
            Assert.Contains(piece.Methods, method => method.Contains("Feed::Fetch", StringComparison.Ordinal));
        // Fetch(3) = 7, Fetch(7) = 15, so 22 * 10 + 3.
        Assert.Equal(223, CompilerTestSupport.ExecuteWithStandardWasiNode(
            whole.ApplicationModule, assets.Directory, 3, WasmTarget.Wasm32, whole.StaticDataEnd));
        Assert.Equal(223, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [.. split.Pieces.Select(item => item.Module)], assets.Directory, 3,
            WasmTarget.Wasm32, split.StaticDataEnd));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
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

    // A piece shares the main module's memory, so under a collector with generations its reference stores reach the
    // main module's write barrier, through an import from the main module as any other main-module function. The other
    // collectors ask nothing of compiled code (ReferenceWriteBarrierCompilationTests); the browser runs the split
    // fixture under each of them on the linked runtime.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void APieceRecordsItsReferenceStoresThroughTheMainModule(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var whole = Compile(assets, "SplitStoresWhole", ReferenceStoresSource, split: false, optimization: optimization,
            collector: RuntimeCollector.NetWasmGen);
        var split = Compile(assets, "SplitStores", ReferenceStoresSource, split: true, optimization: optimization,
            collector: RuntimeCollector.NetWasmGen);
        var piece = Assert.Single(split.Pieces);
        var barriers = WasmModuleInspection.ReadFunctionImports(split.ApplicationModule)
            .Select((import, index) => (import.Name, Index: (uint)index))
            .Where(import => import.Name.StartsWith("record_reference_write", StringComparison.Ordinal))
            .Select(import => import.Index)
            .ToHashSet();
        Assert.NotEmpty(barriers);
        var exports = WasmModuleInspection.ReadFunctionExports(split.ApplicationModule);
        Assert.Contains(WasmModuleInspection.ReadFunctionImports(piece.Module), import =>
            exports.TryGetValue("netwasm.split." + import.Name, out var index) && barriers.Contains(index));
        // "0" to "11": ten digits and two pairs, then one for the list the piece left in the holder.
        const int expected = 14 * 10 + 1;
        Assert.Equal(expected, CompilerTestSupport.ExecuteWithStandardWasiNode(
            whole.ApplicationModule, assets.Directory, 12, WasmTarget.Wasm32, whole.StaticDataEnd));
        Assert.Equal(expected, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [piece.Module], assets.Directory, 12, WasmTarget.Wasm32, split.StaticDataEnd));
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
            new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
                EntryPointKind: CompilerEntryPointKind.Library) { Barebones = true, CodeSplitting = true },
        })
        {
            var exception = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(options));
            Assert.Equal(DiagnosticCode.CodeSplittingWithoutJavaScriptHost, exception.Diagnostic.Code);
            Assert.Contains("code splitting needs the JavaScript host", exception.Message, StringComparison.Ordinal);
        }
    }

    // A method only two pieces' code reaches together stays in the main module: "make" constructs the only Tally and
    // "count" makes the only call that can dispatch to its Count, so the program reaches Tally.Count with either piece
    // stubbed out of neither analysis.
    private const string TwoPiecesTogetherSource = """
        using System.Runtime.CompilerServices;
        using NetWasm.Splitting;

        public interface ICounter { int Count(); }

        public sealed class Tally : ICounter
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public int Count() => 41;
        }

        public sealed class Zero : ICounter
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public int Count() => 0;
        }

        public static class Counters
        {
            public static ICounter Current = new Zero();

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Make() { Current = new Tally(); return 1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Read() => Current.Count();
        }

        public static class EntryPoint
        {
            private static T Wait<T>(System.Threading.Tasks.Task<T> task) => task.GetAwaiter().GetResult();

            public static int Run(int input)
            {
                var made = Wait(LazyModule.LoadAsync("make", () => Counters.Make()));
                return Wait(LazyModule.LoadAsync("count", () => Counters.Read())) * 10 + made + input;
            }
        }
        """;

    // What the host or the runtime calls stays in the main module even when only a piece's code reaches it: a module
    // initializer, an [UnmanagedCallersOnly] method whose address only the piece takes, and the import and delegate
    // Invoke of a JavaScript callback only the piece subscribes. A JavaScript import only the piece calls has no function
    // of its own to move.
    private const string PinnedSource = """
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using System.Runtime.InteropServices.JavaScript;
        using NetWasm.Splitting;

        public delegate int Transform(int value);

        public static class Host
        {
            [JSImport("subscribe", "consumer.callbacks")]
            public static extern JSSubscription Subscribe(Transform callback);

            [JSImport("note", "consumer.notes")]
            public static extern void Note(int value);
        }

        public static class Native
        {
            [UnmanagedCallersOnly]
            public static int Twice(int value) => value * 2;
        }

        public static class Startup
        {
            public static int Ready;

            [ModuleInitializer]
            internal static void Initialize() => Ready = 1;
        }

        public static unsafe class Tools
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Use(int input)
            {
                delegate* unmanaged<int, int> twice = &Native.Twice;
                using var subscription = Host.Subscribe(Triple);
                Host.Note(input);
                return twice(input) + Startup.Ready;
            }

            private static int Triple(int value) => value * 3;
        }

        public static class EntryPoint
        {
            public static int Run(int input) =>
                LazyModule.LoadAsync("tools", () => Tools.Use(input)).GetAwaiter().GetResult();
        }
        """;

    // Split calls in a generic method: C# caches their static lambda in a field of a generic class, which the call's IL
    // names through the method's instance. A split call in code the build drops never runs.
    private const string GenericSource = """
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;
        using NetWasm.Splitting;

        public delegate int Pick(int value);

        public static class Charts
        {
            // 2 + 4 + 3, through a delegate type and a generic delegate only the piece invokes, and an intrinsic.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Fixed() =>
                Apply(static value => value + 1, 1) + (int)Twice(static value => value * 2, 2L) +
                System.Numerics.BitOperations.PopCount(7u);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Apply(Pick pick, int value) => pick(value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static T Twice<T>(System.Func<T, T> twice, T value) => twice(value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Never() => 13;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Open<T>() =>
                LazyModule.LoadAsync("charts", () => Charts.Fixed() + (default(T) is null ? 100 : 200)).GetAwaiter().GetResult();

            public static int Run(int input)
            {
                if (RuntimeFeature.IsDynamicCodeSupported)
                    return LazyModule.LoadAsync("dropped", () => Charts.Never()).GetAwaiter().GetResult();
                return Open<int>() + Open<string>() + input;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O2)]
    public void CodeOnlyTwoPiecesReachTogetherStaysInTheMainModule(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var whole = Compile(assets, "SplitTogetherWhole", TwoPiecesTogetherSource, split: false, optimization: optimization);
        var split = Compile(assets, "SplitTogether", TwoPiecesTogetherSource, split: true, optimization: optimization);
        Assert.Equal(["count", "make"], split.Pieces.Select(piece => piece.Name));
        var count = split.Pieces.Single(piece => piece.Name == "count");
        var make = split.Pieces.Single(piece => piece.Name == "make");
        Assert.Contains(make.Methods, method => method.Contains("Counters::Make", StringComparison.Ordinal));
        Assert.Contains(count.Methods, method => method.Contains("Counters::Read", StringComparison.Ordinal));
        Assert.DoesNotContain(split.Pieces.SelectMany(piece => piece.Methods),
            method => method.Contains("Tally::Count", StringComparison.Ordinal));
        // 41 * 10 + 1 + 4.
        Assert.Equal(415, CompilerTestSupport.ExecuteWithStandardWasiNode(
            whole.ApplicationModule, assets.Directory, 4, WasmTarget.Wasm32, whole.StaticDataEnd));
        Assert.Equal(415, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [.. split.Pieces.Select(piece => piece.Module)], assets.Directory, 4,
            WasmTarget.Wasm32, split.StaticDataEnd));
    }

    [Fact]
    public void WhatTheHostOrRuntimeCallsStaysInTheMainModule()
    {
        using var assets = TestAssets.Create();
        var split = Compile(assets, "SplitPinned", PinnedSource, split: true);
        var tools = Assert.Single(split.Pieces);
        Assert.Contains(tools.Methods, method => method.Contains("Tools::Use", StringComparison.Ordinal));
        Assert.DoesNotContain(tools.Methods, method =>
            method.Contains("Native::", StringComparison.Ordinal) || method.Contains("Host::", StringComparison.Ordinal) ||
            method.Contains("Startup::", StringComparison.Ordinal) || method.Contains("Transform::", StringComparison.Ordinal));
    }

    [Fact]
    public void SplitCallsInAGenericMethodSplit()
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var split = Compile(assets, "SplitGeneric", GenericSource, split: true, logs: logs);
        var charts = Assert.Single(split.Pieces);
        Assert.Equal("charts", charts.Name);
        Assert.Contains(charts.Methods, method => method.Contains("Charts::Fixed", StringComparison.Ordinal));
        Assert.Empty(logs.Entries);
        // 209 + 109 + 4.
        Assert.Equal(322, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [.. split.Pieces.Select(piece => piece.Module)], assets.Directory, 4,
            WasmTarget.Wasm32, split.StaticDataEnd));
    }

    // IL can pass one lambda to split calls for two pieces (C# writes each lambda at one call). The lambda stays in the
    // main module, and so does what only it reaches, which neither piece's analysis then reaches; a piece left with
    // nothing is reported, and the program runs as it does unsplit.
    [Fact]
    public void ALambdaTwoPiecesNameStaysInTheMainModule()
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();
        var split = Compile(assets, "SplitShared", TwoPieceSource, split: true, logs: logs,
            configure: services => services
                .AddSingleton<CodeSplittingRootFinder>()
                .AddSingleton<ICodeSplittingRootFinder>(provider =>
                    new SharingRootFinder(provider.GetRequiredService<CodeSplittingRootFinder>())));
        var editor = split.Pieces.Single(piece => piece.Name == "editor");
        var reports = split.Pieces.Single(piece => piece.Name == "reports");
        Assert.Empty(editor.Methods);
        Assert.Contains(reports.Methods, method => method.Contains("Reports::Make", StringComparison.Ordinal));
        Assert.DoesNotContain(reports.Methods, method => method.Contains("Editor::", StringComparison.Ordinal));
        var warning = Assert.Single(logs.Entries, entry => entry.Id.Name == "NW1022");
        Assert.Equal("Lazily loaded piece 'editor' is empty: the main module or another piece reaches all of its code, " +
            "so it stays in the main module.", warning.Message);
        Assert.Equal(255, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [.. split.Pieces.Select(piece => piece.Module)], assets.Directory, 4,
            WasmTarget.Wasm32, split.StaticDataEnd));
    }

    // A piece's analysis is the compile's own over a program it analyzed already, so its failure is the compiler's: the
    // build fails naming the first piece, in piece order, whose analysis failed, whichever finished first.
    [Fact]
    public void APieceWhoseAnalysisFailsFailsTheBuild()
    {
        using var assets = TestAssets.Create();
        var exception = Assert.Throws<CompilerException>(() => Compile(assets, "SplitUnanalyzed", TwoPieceSource,
            split: true, configure: services => services
                .AddSingleton<IBeforeLoadAnalyzer>(static _ => new FailingBeforeLoadAnalyzer())));
        Assert.Equal(DiagnosticCode.CompilerInvariant, exception.Diagnostic.Code);
        Assert.Equal("code splitting: lazily loaded piece 'editor' could not be analyzed on its own: no piece analysis",
            exception.Diagnostic.Message);
        Assert.IsType<CompilerException>(exception.InnerException);
    }

    // Names the editor's lambdas for the reports piece too.
    private sealed class SharingRootFinder(ICodeSplittingRootFinder inner) : ICodeSplittingRootFinder
    {
        public ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> Find(
            MetadataCompilationSnapshot metadata, ReachableProgram program, CodeSplittingApi api)
        {
            var roots = inner.Find(metadata, program, api);
            return roots.SetItem("reports", roots["reports"].Union(roots["editor"]));
        }
    }

    // Fails every piece's analysis.
    private sealed class FailingBeforeLoadAnalyzer : IBeforeLoadAnalyzer
    {
        public MethodsBeforeLoad Analyze(MetadataCompilationSnapshot metadata, CompilationPreparation preparation,
            SettledProgram program, IReadOnlySet<EntityKey> lambdas, MethodInstanceModel unknown) =>
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, "no piece analysis"));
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

    private sealed class CapturingLoggerProvider(LogLevel minimum = LogLevel.Warning) : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<(LogLevel Level, EventId Id, string Message)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= minimum;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                Entries.Enqueue((logLevel, eventId, formatter(state, exception)));
        }
        public void Dispose() { }
    }
}
