// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A program no JavaScript host runs (a WASI component) compiles whatever JavaScript interop it reaches, as .NET runs
// it off the browser: the core library's members that need a host, a library's JSImport whose body .NET's generator
// wrote, and NetWasm's own JSImport, which has no body, each throw PlatformNotSupportedException when called, and the
// build warns NW1023 once for each, naming what the program calls and never the core library's own imports behind
// it. The warnings are the same at every optimization level. With a JavaScript host none of it warns, and
// NetWasmJavaScriptInteropAsError makes the interop an error naming every reached method. Its world provides no
// netwasm.host.v1, so the program imports nothing from the host whatever the import's shape, and an import NetWasm's
// interop does not take still stops the build, as it does with a host.
public sealed class JavaScriptInteropWithoutHostCompilationTests
{
    // NetWasm's own imports in each shape its interop takes, a delegate made from one, a module no build declares, a
    // global function, and the binding .NET's browser binding generator writes for a library built for the browser
    // (reduced to its binding call). Each call throws the message JSHost.GlobalThis throws.
    private const string ImportSource = """
        using System;
        using System.Diagnostics;
        using System.Runtime.InteropServices.JavaScript;
        using System.Threading.Tasks;

        namespace JavaScriptImportsWithoutHost;

        public static class Imports
        {
            [JSImport("answer", "Lib.m")]
            public static extern int Answer();

            [JSImport("label", "Lib.m")]
            public static extern string Label(string name, int value);

            [JSImport("report", "Undeclared.m")]
            public static extern void Report(string value);

            [JSImport("fetch", "Lib.m")]
            public static extern Task<int> FetchAsync();

            [JSImport("subscribe", "Lib.m")]
            public static extern JSSubscription Subscribe(Func<int, int> callback);

            [JSImportPromise("begin", "Lib.m")]
            public static extern JSSubscription Begin(int input, Action<int> resolve, Action reject);

            [JSImport("globalThis.console.log")]
            public static extern void Log(string message);
        }

        public static class Generated
        {
            [JSImport("generated", "Lib.m")]
            [DebuggerNonUserCode]
            public static int Answer()
            {
                JSFunctionBinding.BindJSFunction("generated", "Lib.m", []);
                return 0;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                string? expected = null;
                try { _ = JSHost.GlobalThis; } catch (PlatformNotSupportedException error) { expected = error.Message; }
                Func<int> answer = Imports.Answer;
                Action[] calls =
                [
                    () => Imports.Answer(),
                    () => answer(),
                    () => Imports.Label("name", input),
                    () => Imports.Report("value"),
                    () => Imports.FetchAsync(),
                    () => Imports.Subscribe(value => value + input),
                    () => Imports.Begin(input, _ => { }, () => { }),
                    () => Imports.Log("message"),
                    () => Generated.Answer(),
                ];
                var thrown = 0;
                foreach (var call in calls)
                {
                    try { call(); }
                    catch (PlatformNotSupportedException error) when (error.Message == expected) { thrown++; }
                }
                return expected is not null && thrown == calls.Length ? input + 1 : -1 - thrown;
            }
        }
        """;

    private const string Source = """
        using System;
        using System.Diagnostics;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices.JavaScript;

        public static class OwnImports
        {
            [JSImport("globalThis.console.log")]
            public static extern void Log(string message);

            [JSImport("globalThis.console.error")]
            public static extern void NeverCalled(string message);
        }

        public static class GeneratedImports
        {
            private static JSFunctionBinding? s_log;

            // What .NET's JSImport generator writes for [JSImport("globalThis.console.log")] static partial void Log(string).
            [JSImport("globalThis.console.log")]
            [DebuggerNonUserCode]
            public static void Log(string message)
            {
                s_log ??= JSFunctionBinding.BindJSFunction("globalThis.console.log", null!,
                    [JSMarshalerType.Discard, JSMarshalerType.String]);
                Span<JSMarshalerArgument> arguments = stackalloc JSMarshalerArgument[3];
                ref var exception = ref arguments[0];
                exception.Initialize();
                ref var result = ref arguments[1];
                result.Initialize();
                arguments[2].ToJS(message);
                JSFunctionBinding.InvokeJS(s_log, arguments);
            }
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Own() => OwnImports.Log("own");

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Generated() => GeneratedImports.Log("generated");

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Core() => JSHost.GlobalThis.HasProperty("console");

            private static int Score(Action call, int weight)
            {
                try
                {
                    call();
                    return 0;
                }
                catch (PlatformNotSupportedException error)
                {
                    return error.Message.Contains("NetWasmRawWasm=true") ? weight : weight * 5;
                }
            }

            public static int Run(int input) =>
                input + Score(Own, 1) + Score(Generated, 10) + Score(() => Core(), 100);
        }
        """;

    // Each kind throws the host-less message (1 + 10 + 100) and warns once for each method the program reaches,
    // JSHost.GlobalThis and the JSObject.HasProperty called on it both; the import nothing calls does not.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void EachKindWarnsOnceAndThrowsWithoutAHost(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();

        var result = Compile(Options(assets, hostless: true) with { Optimization = optimization }, logs);

        Assert.Equal(4, logs.Warnings.Length);
        Assert.All(logs.Warnings, static warning => Assert.Equal("NW1023", warning.Id.Name));
        Assert.Single(logs.Warnings, warning => warning.Message.Contains("OwnImports", StringComparison.Ordinal) &&
            warning.Message.Contains("Log", StringComparison.Ordinal));
        Assert.Single(logs.Warnings, warning => warning.Message.Contains("GeneratedImports", StringComparison.Ordinal));
        Assert.Single(logs.Warnings, warning => warning.Message.Contains("JSHost", StringComparison.Ordinal) &&
            warning.Message.Contains("GlobalThis", StringComparison.Ordinal));
        Assert.Single(logs.Warnings, warning => warning.Message.Contains("JSObject::HasProperty", StringComparison.Ordinal));
        Assert.All(logs.Warnings, warning =>
        {
            Assert.Contains("PlatformNotSupportedException", warning.Message, StringComparison.Ordinal);
            Assert.Contains("NetWasmJavaScriptInteropAsError", warning.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("JSHostModule", warning.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("NeverCalled", warning.Message, StringComparison.Ordinal);
        });
        Assert.Equal(111, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }

    // The same program for a JavaScript host binds its interop and warns nothing.
    [Fact]
    public void AJavaScriptHostWarnsNothing()
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();

        _ = Compile(Options(assets, hostless: false), logs);

        Assert.Empty(logs.Warnings);
    }

    [Fact]
    public void TheProjectCanMakeItAnErrorNamingEveryMethod()
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();

        var error = Assert.Throws<CompilerException>(() =>
            Compile(Options(assets, hostless: true) with { JavaScriptInteropAsError = true }, logs));

        Assert.Equal(DiagnosticCode.JavaScriptInteropWithoutHost, error.Diagnostic.Code);
        Assert.Contains("OwnImports", error.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("GeneratedImports", error.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("GlobalThis", error.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("NetWasmRawWasm=true", error.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Empty(logs.Warnings);
    }

    // One unit store serves both worlds without mixing them: a JavaScript host's compile after a host-less one restores
    // none of its units and warns nothing, a host-less compile after it restores none either, and the next host-less
    // compile restores its units and still warns and throws as a clean one does. The store keeps the last compile.
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    public void OneUnitStoreKeepsTheWorldsApart(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var store = Path.Combine(assets.Directory, "obj");
        CompilerOptions InStore(bool hostless) => Options(assets, hostless) with
        {
            Optimization = optimization,
            IntermediateOutputPath = store,
            CompiledUnits = true,
        };
        (CapturingLoggerProvider Logs, CompilationResult Result, int Restored) Build(bool hostless)
        {
            var logs = new CapturingLoggerProvider();
            var result = Compile(InStore(hostless), logs);
            var summary = File.ReadAllText(Directory.EnumerateFiles(store, "last-compile.txt",
                SearchOption.AllDirectories).Single());
            return (logs, result, int.Parse(System.Text.RegularExpressions.Regex.Match(summary, @"restored (\d+)").Groups[1]
                .Value, System.Globalization.CultureInfo.InvariantCulture));
        }

        var clean = Build(hostless: true);
        var host = Build(hostless: false);
        var after = Build(hostless: true);
        var reused = Build(hostless: true);

        Assert.Equal((0, 0), (host.Restored, after.Restored));
        Assert.True(reused.Restored > 0);
        Assert.Equal(4, clean.Logs.Warnings.Length);
        Assert.Empty(host.Logs.Warnings);
        Assert.All(new[] { after, reused }, build => Assert.Equal(clean.Logs.Warnings.Select(static warning =>
            warning.Message), build.Logs.Warnings.Select(static warning => warning.Message)));
        Assert.Equal(111, ExecuteWithStandardWasiNode(reused.Result.ApplicationModule, assets.Directory, 0,
            WasmTarget.Wasm32, reused.Result.StaticDataEnd));
    }

    private static CompilerOptions Options(TestAssets assets, bool hostless)
    {
        var application = assets.CompileUnsafeSource("JavaScriptInteropWithoutHost", Source);
        return hostless
            ? new(application, [assets.CoreLib], "EntryPoint", "Run", [new("run", "EntryPoint", "Run")],
                WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
                WitWorld: "netwasm:platform/platform@1.0.0")
            : new(application, [assets.CoreLib], "EntryPoint", "Run", []);
    }

    private static CompilationResult Compile(CompilerOptions options, CapturingLoggerProvider logs)
    {
        options = options with
        {
            ReferencePaths = [.. TestAssets.WithFrameworkReferences(options.EntryAssemblyPath, options.ReferencePaths)],
        };
        using var services = new ServiceCollection()
            .AddNetWasmCompiler()
            .AddSingleton<ILoggerProvider>(logs)
            .BuildServiceProvider();
        return services.GetRequiredService<INetWasmCompiler>().Compile(options);
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        private readonly ConcurrentQueue<(LogLevel Level, EventId Id, string Message)> _entries = new();

        public (LogLevel Level, EventId Id, string Message)[] Warnings =>
            [.. _entries.Where(static entry => entry.Level == LogLevel.Warning).OrderBy(static entry => entry.Message,
                StringComparer.Ordinal)];

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                _entries.Enqueue((logLevel, eventId, formatter(state, exception)));
        }
        public void Dispose() { }
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void JavaScriptImportsWithoutAHostThrowAndImportNothing(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("JavaScriptImportsWithoutHost", ImportSource);

        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "JavaScriptImportsWithoutHost.EntryPoint", "Run", target));

        Assert.Empty(result.InteropManifest.Imports);
        Assert.DoesNotContain(result.FunctionImports, import =>
            import.Module is RuntimeAbi.HostModule or "Lib.m" or "Undeclared.m" || import.Name.Contains("console"));
        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
        Assert.Equal(42, CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule,
            assets.Directory, 41, target, result.StaticDataEnd));
    }

    // Where a JavaScript host runs the program the same imports are host imports; one without a module calls a global
    // function through the host's module.
    [Fact]
    public void AJavaScriptHostBindsTheSameImports()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("JavaScriptImportsWithoutHost", ImportSource);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "JavaScriptImportsWithoutHost.EntryPoint", "Run", []));

        Assert.Equal(
            ["Lib.m:answer", "Lib.m:begin", "Lib.m:fetch", "Lib.m:generated", "Lib.m:label", "Lib.m:subscribe",
                "Undeclared.m:report", $"{RuntimeAbi.HostModule}:globalThis.console.log"],
            result.InteropManifest.Imports
                .Where(import => import.Module != RuntimeAbi.HostModule ||
                    import.Name.StartsWith("globalThis.", StringComparison.Ordinal))
                .Select(import => $"{import.Module}:{import.Name}").Order(StringComparer.Ordinal));
    }

    // An import is declared the same way whether or not a JavaScript host binds it: one NetWasm's interop does not take
    // stops a component's build as it stops a browser program's.
    [Theory]
    [InlineData("[JSImport(\"each\", \"Lib.m\")] public static extern void Each(Action<ArraySegment<byte>> visit);",
        "JSImport callbacks support")]
    [InlineData("[JSImport(\"each\", \"Lib.m\")] public static extern void Each(Delegate visit);",
        "JSImport callback delegate has no Invoke method")]
    [InlineData("[JSImport(\"answer\")] public static extern int Answer();", "must name a global function")]
    [InlineData("[JSImport(\"answer\", \"Lib.m\")] public extern int Answer();", "bodyless static method")]
    public void AnImportNetWasmsInteropDoesNotTakeStopsAComponentsBuild(string declaration, string reason)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("InvalidImportWithoutHost", $$"""
            using System;
            using System.Runtime.InteropServices.JavaScript;

            public class Imports
            {
                {{declaration}}
            }

            public static class EntryPoint
            {
                public static int Run(int input) => input + 1;
            }
            """);

        var error = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run")));

        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
    }
}
