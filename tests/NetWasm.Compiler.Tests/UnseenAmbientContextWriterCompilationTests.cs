// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// AmbientContextWriterFinder decides how runtime-async methods compile by the types a program names, so it can miss a
// write that the program reaches: here every write is in a library's type that only accessors' signatures name. The
// program then has separate bodies, and must still give each caller its own contexts back: a write before the first
// await, in the middle of a chain of direct awaits, in one that is suspended, in a library, before an exception, and
// through every API the finder looks for, an AsyncLocal's change notifications included. Expected is what desktop .NET
// 11.0.1 logs for the same sources compiled with runtime-async=on, in Debug and in Release.
public sealed class UnseenAmbientContextWriterCompilationTests
{
    private const string Library = """
        #nullable enable
        using System;
        using System.Diagnostics;
        using System.Globalization;
        using System.Runtime.Loader;
        using System.Security.Principal;
        using System.Threading;
        using System.Threading.Tasks;

        namespace HiddenWriters;

        // The members are private and the program takes them through accessors, whose signatures alone name the type.
        public sealed class Writers
        {
            private static void Set(AsyncLocal<string?> local, string? value) => local.Value = value;
            private static AsyncFlowControl Suppress() => ExecutionContext.SuppressFlow();
            private static void Restore() => ExecutionContext.RestoreFlow();
            private static void Install(SynchronizationContext? context) => SynchronizationContext.SetSynchronizationContext(context);
            private static void Culture(CultureInfo culture) => CultureInfo.CurrentCulture = culture;
            private static void UICulture(CultureInfo culture) => Thread.CurrentThread.CurrentUICulture = culture;
            private static void Principal(IPrincipal? principal) => Thread.CurrentPrincipal = principal;
            private static IDisposable Reflection() => AssemblyLoadContext.Default.EnterContextualReflection();
            private static Activity Begin(string name) => new Activity(name).Start();
            private static void End(Activity activity) => activity.Stop();

            private static async Task<string> Work(AsyncLocal<string?> local, Task gate)
            {
                local.Value += "+library";
                await gate;
                local.Value += "+resumed";
                return local.Value!;
            }
        }
        """;

    private const string Program = """
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Diagnostics;
        using System.Globalization;
        using System.Runtime.CompilerServices;
        using System.Runtime.Loader;
        using System.Security.Principal;
        using System.Threading;
        using System.Threading.Tasks;
        using HiddenWriters;

        // Runs what is posted to it when the program asks.
        public sealed class QueueContext : SynchronizationContext
        {
            private readonly Queue<(SendOrPostCallback, object?)> _posted = new();

            public int Posts { get; private set; }

            public override void Post(SendOrPostCallback callback, object? state)
            {
                Posts++;
                _posted.Enqueue((callback, state));
            }

            public override SynchronizationContext CreateCopy() => this;

            public void RunPosted()
            {
                while (_posted.TryDequeue(out var posted)) posted.Item1(posted.Item2);
            }
        }

        public sealed class Named(string name) : IPrincipal, IIdentity
        {
            public string Name => name;
            public string AuthenticationType => "test";
            public bool IsAuthenticated => true;
            public IIdentity Identity => this;
            public bool IsInRole(string role) => false;
        }

        public static class EntryPoint
        {
            private static readonly AsyncLocal<string?> s_value = new();
            private static readonly AsyncLocal<string?> s_noticed = new(static change =>
                Log($"{change.PreviousValue ?? "-"}>{change.CurrentValue ?? "-"}{(change.ThreadContextChanged ? "*" : "")}"));

            private static string s_log = "";
            private static TaskCompletionSource<int> s_gate = new();
            private static QueueContext s_context = new();

            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
            private static extern void Set(Writers? owner, AsyncLocal<string?> local, string? value);
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
            private static extern AsyncFlowControl Suppress(Writers? owner);
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
            private static extern void Restore(Writers? owner);
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
            private static extern void Install(Writers? owner, SynchronizationContext? context);
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
            private static extern void Culture(Writers? owner, CultureInfo culture);
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
            private static extern void UICulture(Writers? owner, CultureInfo culture);
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
            private static extern void Principal(Writers? owner, IPrincipal? principal);
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
            private static extern IDisposable Reflection(Writers? owner);
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
            private static extern Activity Begin(Writers? owner, string name);
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
            private static extern void End(Writers? owner, Activity activity);
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
            private static extern Task<string> Work(Writers? owner, AsyncLocal<string?> local, Task gate);

            private static void Log(string text) => s_log += text + ";";

            // FNV-1a over what the scenario logged.
            public static int Run(int input)
            {
                var hash = 2166136261;
                foreach (var letter in Scenario(input)) hash = (hash ^ letter) * 16777619;
                return (int)hash;
            }

            public static string Scenario(int scenario)
            {
                s_log = "";
                s_gate = new();
                s_context = new();
                var work = scenario switch
                {
                    0 => AtTheFirstAwait(),
                    1 => InTheMiddleOfAChain(),
                    2 => InADirectAwaitInProgress(),
                    3 => Notifications(),
                    4 => SuppressedFlow(),
                    5 => OnAContext(),
                    6 => ThroughAnException(),
                    7 => InALibrary(),
                    8 => Cultures(),
                    9 => Principals(),
                    10 => ContextualReflection(),
                    _ => Activities(),
                };
                Log(work.IsCompleted ? "done" : "waiting");
                s_gate.TrySetResult(7);
                s_context.RunPosted();
                Log(work.IsCompletedSuccessfully ? "ran" : work.Exception?.InnerException?.ToString() ?? "stuck");
                return s_log;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<int> WritesFirst(string value)
            {
                Set(null, s_value, value);
                await Task.CompletedTask;
                Log(s_value.Value!);
                return 1;
            }

            private static async Task AtTheFirstAwait()
            {
                Log(s_value.Value ?? "-");
                await WritesFirst("first");
                Log(s_value.Value ?? "-");
                Set(null, s_value, "caller");
                await WritesFirst("second");
                Log(s_value.Value ?? "-");
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<int> Leaf()
            {
                Log("leaf " + s_value.Value);
                return await s_gate.Task;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<int> Middle()
            {
                var before = await WritesFirst("under the middle");
                Set(null, s_value, "middle");
                var value = await Leaf();
                Log("middle " + s_value.Value);
                return before + value;
            }

            private static async Task InTheMiddleOfAChain()
            {
                Set(null, s_value, "top");
                var value = await Middle();
                Log("top " + s_value.Value + value);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<int> WritesAfterwards()
            {
                var value = await s_gate.Task;
                Set(null, s_value, "after " + s_value.Value);
                await Task.CompletedTask;
                Log(s_value.Value!);
                return value;
            }

            private static async Task InADirectAwaitInProgress()
            {
                Set(null, s_value, "outer");
                for (var index = 0; index < 2; index++)
                {
                    var value = await WritesAfterwards();
                    Log(s_value.Value! + value);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<string> Noticing(bool waits)
            {
                Set(null, s_noticed, "a");
                if (waits) await s_gate.Task;
                Set(null, s_noticed, "b");
                return s_noticed.Value!;
            }

            private static async Task Notifications()
            {
                Log(await Noticing(false));
                Log(s_noticed.Value ?? "-");
                Log(await Noticing(true));
                Log(s_noticed.Value ?? "-");
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<bool> SuppressesInACallee()
            {
                Suppress(null);
                await Task.CompletedTask;
                return ExecutionContext.IsFlowSuppressed();
            }

            private static async Task SuppressedFlow()
            {
                Set(null, s_value, "kept");
                using (Suppress(null)) Log(ExecutionContext.IsFlowSuppressed().ToString());
                Log(ExecutionContext.IsFlowSuppressed().ToString());
                Suppress(null);
                Restore(null);
                Log((await SuppressesInACallee()).ToString() + ExecutionContext.IsFlowSuppressed());
                await s_gate.Task;
                Log(s_value.Value! + ExecutionContext.IsFlowSuppressed());
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<string> Installs()
            {
                Install(null, s_context);
                var value = await s_gate.Task;
                return value + (SynchronizationContext.Current == s_context ? " on it" : " elsewhere");
            }

            private static async Task OnAContext()
            {
                Log(SynchronizationContext.Current is null ? "none" : "some");
                Log(await Installs());
                Log((SynchronizationContext.Current is null ? "none" : "some") + s_context.Posts);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<int> Throws(bool waits)
            {
                Set(null, s_value, "thrower");
                if (waits) await s_gate.Task;
                throw new InvalidOperationException(s_value.Value);
            }

            private static async Task ThroughAnException()
            {
                Set(null, s_value, "catcher");
                foreach (var waits in new[] { false, true })
                {
                    try
                    {
                        await Throws(waits);
                    }
                    catch (InvalidOperationException error)
                    {
                        Log(error.Message + "/" + s_value.Value);
                    }
                    finally
                    {
                        Log("finally " + s_value.Value);
                    }
                }
            }

            private static async Task InALibrary()
            {
                Set(null, s_value, "program");
                Log(await Work(null, s_value, Task.CompletedTask));
                Log(s_value.Value!);
                Log(await Work(null, s_value, s_gate.Task));
                Log(s_value.Value!);
            }

            private static CultureInfo Marked(string separator)
            {
                var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                culture.NumberFormat.NumberDecimalSeparator = separator;
                return culture;
            }

            private static string Separators() => CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator +
                CultureInfo.CurrentUICulture.NumberFormat.NumberDecimalSeparator;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<string> ChangesCultures()
            {
                Culture(null, Marked("#"));
                UICulture(null, Marked("~"));
                await s_gate.Task;
                return Separators();
            }

            private static async Task Cultures()
            {
                Culture(null, Marked("!"));
                UICulture(null, Marked("?"));
                Log(await ChangesCultures());
                Log(Separators());
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<string?> ChangesPrincipal()
            {
                Principal(null, new Named("callee"));
                await s_gate.Task;
                return Thread.CurrentPrincipal?.Identity?.Name;
            }

            private static async Task Principals()
            {
                Principal(null, new Named("caller"));
                Log((await ChangesPrincipal())!);
                Log(Thread.CurrentPrincipal?.Identity?.Name ?? "-");
            }

            private static string Reflecting() => AssemblyLoadContext.CurrentContextualReflectionContext is null ? "none" : "entered";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<string> Enters()
            {
                Reflection(null);
                await s_gate.Task;
                return Reflecting();
            }

            private static async Task ContextualReflection()
            {
                Log(Reflecting());
                Log(await Enters());
                Log(Reflecting());
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<string> Tracks()
            {
                var activity = Begin(null, "callee");
                await s_gate.Task;
                var name = Activity.Current?.OperationName;
                End(null, activity);
                return name + "/" + (Activity.Current?.OperationName ?? "-");
            }

            private static async Task Activities()
            {
                var activity = Begin(null, "caller");
                Log(await Tracks());
                Log(Activity.Current?.OperationName ?? "-");
                End(null, activity);
                Log(Activity.Current?.OperationName ?? "-");
            }
        }
        """;

    private static readonly string[] Expected =
    [
        "-;first;-;second;caller;done;ran;",
        "under the middle;leaf middle;waiting;middle middle;top top8;ran;",
        "waiting;after outer;outer7;after outer;outer7;ran;",
        "->a;a>b;b>-*;b;-;->a;a>-*;waiting;->a*;a>b;b>-*;b;-;ran;",
        "True;False;TrueFalse;waiting;keptFalse;ran;",
        "none;waiting;7 elsewhere;none1;ran;",
        "thrower/catcher;finally catcher;waiting;thrower/catcher;finally catcher;ran;",
        "program+library+resumed;program;waiting;program+library+resumed;program;ran;",
        "waiting;#~;!?;ran;",
        "waiting;callee;caller;ran;",
        "none;waiting;entered;none;ran;",
        "waiting;callee/caller;caller;-;ran;",
    ];

    [Theory]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32, true)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm64, true)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32, false)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32, true)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64, true)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32, false)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32, true)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64, true)]
    public void CallersKeepTheirContextsAsOnDesktop(FinalWasmOptimization optimization, WasmTarget target, bool optimizedIl)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSourceWithCompiler("HiddenWriters", Library, TestAssets.RepositorySdkVersion, "latest",
            optimizedIl, features: ["runtime-async=on"]);
        var program = assets.CompileSourceWithCompiler("UnseenWriters", Program, TestAssets.RepositorySdkVersion, "latest",
            optimizedIl, features: ["runtime-async=on"], references: library);
        using (var lease = MetadataCompilationTestFactory.Load(program, [assets.CoreLib, library]))
            Assert.False(AmbientContextWriterFinderFactory.Create().Finds(lease.Snapshot));

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            program, [assets.CoreLib, library], "EntryPoint", "Run", [new("run", "EntryPoint", "Run")], Target: target, Optimization: optimization,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"), WitWorld: "netwasm:platform/platform@1.0.0"));

        Assert.All(Expected, (log, scenario) => Assert.Equal(Hash(log), ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, scenario, target, result.StaticDataEnd)));
    }

    // FNV-1a, as the program's Run.
    private static int Hash(string text) =>
        unchecked((int)text.Aggregate(2166136261, static (hash, letter) => (hash ^ letter) * 16777619));
}
