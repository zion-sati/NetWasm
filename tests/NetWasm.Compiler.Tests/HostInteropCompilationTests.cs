// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

public sealed class HostInteropCompilationTests
{
    [Fact]
    public void CompilerBuildsIdiomaticTaskAndValueTaskImports()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "AsyncHostInteropFixture",
            """
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class Host
            {
                [JSImport("task_value", "consumer.async")]
                public static extern Task<int> TaskValue(int input);

                [JSImport("value_task_value", "consumer.async")]
                public static extern ValueTask<int> ValueTaskValue(int input);
            }

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var task = Host.TaskValue(input);
                    var valueTask = Host.ValueTaskValue(input);
                    return task.IsCompleted || valueTask.IsCompleted ? 1 : 0;
                }
            }
            """);

        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets,
            assembly,
            "EntryPoint",
            "Run") with
        { UseJavaScriptExportBoundary = true });

        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);

        Assert.Collection(
            CompilerTestSupport.ProgramImports(result.InteropManifest.Imports),
            import =>
            {
                Assert.Equal("task_value", import.Name);
                Assert.Equal("task", import.AsyncReturn);
                Assert.Equal("i32", import.Result);
                Assert.NotNull(import.ResolveExport);
                Assert.NotNull(import.RejectExport);
            },
            import =>
            {
                Assert.Equal("value_task_value", import.Name);
                Assert.Equal("value-task", import.AsyncReturn);
                Assert.Equal("i32", import.Result);
                Assert.NotNull(import.ResolveExport);
                Assert.NotNull(import.RejectExport);
            });
    }

    // DateTime and DateTimeOffset cross every JavaScript boundary as a Date: imports,
    // async import results, exports, async export results and callbacks.
    [Fact]
    public void CompilerMarshalsDatesAtEveryJavaScriptBoundary()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "DateInteropFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class EntryPoint
            {
                [JSImport("next_day", "dates.host")]
                private static extern DateTime NextDay(DateTime value);

                [JSImport("next_hour", "dates.host")]
                private static extern DateTimeOffset NextHour(DateTimeOffset value, string label);

                [JSImport("later", "dates.host")]
                private static extern Task<DateTime> Later(DateTime value);

                [JSImport("shift", "dates.host")]
                private static extern JSSubscription OnShift(Func<DateTime, DateTimeOffset> shift);

                public static int Run(int input) => input;

                [JSExport("tomorrow")]
                public static DateTime Tomorrow(DateTime value, int days) => NextDay(value).AddDays(days);

                [JSExport("hour_later")]
                public static long HourLater(string label, DateTimeOffset value) =>
                    NextHour(value, label).ToUnixTimeMilliseconds();

                [JSExport("later_date")]
                public static async Task<DateTime> LaterDate(DateTime value) => await Later(value);

                [JSExport("offset_later")]
                public static async ValueTask<DateTimeOffset> OffsetLater(DateTimeOffset value)
                {
                    await Task.Yield();
                    return value;
                }

                [JSExport("shift_once")]
                public static void ShiftOnce()
                {
                    using (OnShift(value => new DateTimeOffset(value))) { }
                }
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
                assets,
                assembly,
                "EntryPoint",
                "Run",
                target) with
            { UseJavaScriptExportBoundary = true });

            CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
            var imports = result.InteropManifest.Imports.ToDictionary(import => import.Name);
            Assert.Equal(["date"], imports["next_day"].Parameters.ToArray());
            Assert.Equal("date", imports["next_day"].Result);
            Assert.Equal(["date", "string"], imports["next_hour"].Parameters.ToArray());
            Assert.Equal("date", imports["next_hour"].Result);
            Assert.Equal("task", imports["later"].AsyncReturn);
            Assert.Equal("date", imports["later"].Result);
            var exports = result.InteropManifest.Exports.ToDictionary(export => export.Name);
            Assert.Equal(["date", "i32"], exports["tomorrow"].Parameters.ToArray());
            Assert.Equal("date", exports["tomorrow"].Result);
            Assert.Equal(["string", "date"], exports["hour_later"].Parameters.ToArray());
            Assert.Equal("date", exports["later_date"].Result);
            Assert.Equal("date", exports["offset_later"].Result);
            var callback = Assert.Single(result.InteropManifest.Callbacks);
            Assert.Equal(["date"], callback.Parameters.ToArray());
            Assert.Equal("date", callback.Result);
        }
    }

    // A nullable scalar or date crosses every JavaScript boundary as the value or null.
    [Fact]
    public void CompilerMarshalsNullablesAtEveryJavaScriptBoundary()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "NullableInteropFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class EntryPoint
            {
                [JSImport("half", "nullables.host")]
                private static extern double? Half(int? value, string label);

                [JSImport("later", "nullables.host")]
                private static extern Task<long?> Later(bool? present);

                [JSImport("pick", "nullables.host")]
                private static extern JSSubscription OnPick(Func<int?, DateTime?, bool?> pick);

                public static int Run(int input) => input;

                [JSExport("maybe_add")]
                public static int? MaybeAdd(int? left, int right) => left + right;

                [JSExport("half_of")]
                public static double? HalfOf(string label, int? value) => Half(value, label);

                [JSExport("maybe_day")]
                public static DateTime? MaybeDay(DateTime? value) => value?.AddDays(1);

                [JSExport("later_sum")]
                public static async Task<long?> LaterSum(bool? present) => await Later(present) + 1;

                [JSExport("offset_later")]
                public static async ValueTask<DateTimeOffset?> OffsetLater(DateTimeOffset? value)
                {
                    await Task.Yield();
                    return value;
                }

                [JSExport("pick_once")]
                public static void PickOnce()
                {
                    using (OnPick((value, date) => value is null ? null : date is not null)) { }
                }
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
                assets,
                assembly,
                "EntryPoint",
                "Run",
                target) with
            { UseJavaScriptExportBoundary = true });

            CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
            var imports = result.InteropManifest.Imports.ToDictionary(import => import.Name);
            Assert.Equal(["i32?", "string"], imports["half"].Parameters.ToArray());
            Assert.Equal("f64?", imports["half"].Result);
            Assert.Equal(["bool?"], imports["later"].Parameters.ToArray());
            Assert.Equal("i64?", imports["later"].Result);
            var exports = result.InteropManifest.Exports.ToDictionary(export => export.Name);
            Assert.Equal(["i32?", "i32"], exports["maybe_add"].Parameters.ToArray());
            Assert.Equal("i32?", exports["maybe_add"].Result);
            Assert.Equal(["string", "i32?"], exports["half_of"].Parameters.ToArray());
            Assert.Equal("date?", exports["maybe_day"].Result);
            Assert.Equal("i64?", exports["later_sum"].Result);
            Assert.Equal("date?", exports["offset_later"].Result);
            var callback = Assert.Single(result.InteropManifest.Callbacks);
            Assert.Equal(["i32?", "date?"], callback.Parameters.ToArray());
            Assert.Equal("bool?", callback.Result);
        }
    }

    // An object, exception or array of references crosses every JavaScript boundary
    // as a handle to its JavaScript value, which CoreLib converts.
    [Fact]
    public void CompilerMarshalsObjectsExceptionsAndReferenceArraysAtEveryJavaScriptBoundary()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "HandleValueInteropFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class EntryPoint
            {
                [JSImport("echo", "values.host")]
                private static extern object? Echo(object? value, string[] labels);

                [JSImport("fail", "values.host")]
                private static extern Exception? Fail(Exception? error);

                [JSImport("later", "values.host")]
                private static extern Task<object?[]?> Later(JSObject?[]? elements);

                [JSImport("visit", "values.host")]
                private static extern JSSubscription OnVisit(Func<object?, string?[]?, Exception?> visit);

                public static int Run(int input) => input;

                [JSExport("round_trip")]
                public static object? RoundTrip(object? value, string?[]? labels) => Echo(value, labels ?? []);

                [JSExport("wrap")]
                public static Exception? Wrap(Exception? error) => Fail(error);

                [JSExport("elements")]
                public static JSObject?[]? Elements(JSObject?[]? elements) => elements;

                [JSExport("later_values")]
                public static async Task<object?[]?> LaterValues(JSObject?[]? elements) => await Later(elements);

                [JSExport("visit_once")]
                public static void VisitOnce()
                {
                    using (OnVisit((value, labels) => value is null ? null : new InvalidOperationException("seen"))) { }
                }
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
                assets,
                assembly,
                "EntryPoint",
                "Run",
                target) with
            { UseJavaScriptExportBoundary = true });

            CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
            var imports = result.InteropManifest.Imports.ToDictionary(import => import.Name);
            Assert.Equal(["any", "string[]"], imports["echo"].Parameters.ToArray());
            Assert.Equal("any", imports["echo"].Result);
            Assert.Equal(["error"], imports["fail"].Parameters.ToArray());
            Assert.Equal("error", imports["fail"].Result);
            Assert.Equal(["object[]"], imports["later"].Parameters.ToArray());
            Assert.Equal("any[]", imports["later"].Result);
            // CoreLib reads and builds JavaScript values through the runtime's own module.
            Assert.Contains(result.InteropManifest.Imports,
                import => import.Module == "netwasm.host.v1" && import.Name == "value_kind");
            var exports = result.InteropManifest.Exports.ToDictionary(export => export.Name);
            Assert.Equal(["any", "string[]"], exports["round_trip"].Parameters.ToArray());
            Assert.Equal("any", exports["round_trip"].Result);
            Assert.Equal("error", exports["wrap"].Result);
            Assert.Equal("object[]", exports["elements"].Result);
            Assert.Equal("any[]", exports["later_values"].Result);
            var callback = Assert.Single(result.InteropManifest.Callbacks);
            Assert.Equal(["any", "string[]"], callback.Parameters.ToArray());
            Assert.Equal("error", callback.Result);
        }
    }

    // .NET's JSObject property API reaches the runtime's own module, one import per typed getter or setter, and a
    // program imports only those it calls.
    [Fact]
    public void CompilerImportsTheJSObjectPropertyAccessAProgramCalls()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "JSObjectPropertyFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("touch")]
                public static int Touch(JSObject target)
                {
                    target.SetProperty("label", "seen");
                    target.SetProperty("bytes", new byte[] { 1 });
                    return target.HasProperty("count") && !target.IsDisposed ? target.GetPropertyAsInt32("count") : -1;
                }
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
                assets,
                assembly,
                "EntryPoint",
                "Run",
                target) with
            { UseJavaScriptExportBoundary = true });

            CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
            var properties = result.InteropManifest.Imports
                .Where(import => import.Module == RuntimeAbi.HostModule && import.Name.StartsWith("object_", StringComparison.Ordinal))
                .ToDictionary(import => import.Name);
            Assert.Equal(
                ["object_get_int32", "object_has_property", "object_set_bytes", "object_set_string"],
                properties.Keys.Order(StringComparer.Ordinal).ToArray());
            Assert.Equal(["object", "string"], properties["object_has_property"].Parameters.ToArray());
            Assert.Equal("bool", properties["object_has_property"].Result);
            Assert.Equal("i32", properties["object_get_int32"].Result);
            Assert.Equal(["object", "string", "string"], properties["object_set_string"].Parameters.ToArray());
            Assert.Equal(["object", "string", "bytes"], properties["object_set_bytes"].Parameters.ToArray());
            Assert.Equal("void", properties["object_set_bytes"].Result);
        }
    }

    // JSHost.GlobalThis and JSHost.ImportAsync read the global object and the modules the host bound from the
    // runtime's own module.
    [Fact]
    public void CompilerImportsTheHostModulesJSHostReads()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "JSHostFixture",
            """
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("kinds")]
                public static async Task<string> Kinds()
                {
                    using var module = await JSHost.ImportAsync("app.module", "./module.mjs");
                    using var global = JSHost.GlobalThis;
                    return module.GetTypeOfProperty("run") + global.GetTypeOfProperty("document");
                }
            }
            """);

        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets,
            assembly,
            "EntryPoint",
            "Run",
            WasmTarget.Wasm32) with
        { UseJavaScriptExportBoundary = true });

        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
        var host = result.InteropManifest.Imports
            .Where(import => import.Module == RuntimeAbi.HostModule && import.Name.StartsWith("host_", StringComparison.Ordinal))
            .ToDictionary(import => import.Name);
        Assert.Equal(["host_global_this", "host_module"], host.Keys.Order(StringComparer.Ordinal).ToArray());
        Assert.Equal("object", host["host_global_this"].Result);
        Assert.Equal(["string"], host["host_module"].Parameters.ToArray());
        Assert.Equal("object", host["host_module"].Result);
    }

    // CoreLib's conversions stay out of a program whose boundaries pass only what
    // crosses as it is. A failed import's JSException takes only the error the host holds for it.
    [Fact]
    public void CompilerLeavesJavaScriptValueConversionsOutOfProgramsThatPassNone()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "PlainInteropFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                [JSImport("label", "plain.host")]
                private static extern string Label(int value, DateTime? when);

                public static int Run(int input) => input;

                [JSExport("labeled")]
                public static string Labeled(int value)
                {
                    try
                    {
                        return Label(value, null);
                    }
                    catch (JSException)
                    {
                        return "failed";
                    }
                }
            }
            """);

        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets,
            assembly,
            "EntryPoint",
            "Run",
            WasmTarget.Wasm32) with
        { UseJavaScriptExportBoundary = true });

        Assert.DoesNotContain(CompilerTestSupport.ProgramImports(result.InteropManifest.Imports), import => import.Module == RuntimeAbi.HostModule);
    }

    // Mono's [JSMarshalAs<T>] markers are optional: a long marked JSType.Number
    // crosses as Int52, and every other marker is checked against its type.
    [Fact]
    public void CompilerHonorsJSMarshalAsMarkers()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "MarshalAsInteropFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class EntryPoint
            {
                [JSImport("count", "markers.host")]
                [return: JSMarshalAs<JSType.Number>]
                private static extern long Count([JSMarshalAs<JSType.Number>] long start, [JSMarshalAs<JSType.BigInt>] long exact);

                [JSImport("later", "markers.host")]
                [return: JSMarshalAs<JSType.Promise<JSType.Number>>]
                private static extern Task<long> Later([JSMarshalAs<JSType.Number>] long? start);

                [JSImport("each", "markers.host")]
                private static extern JSSubscription OnEach(
                    [JSMarshalAs<JSType.Function<JSType.Number, JSType.String, JSType.Number>>] Func<long, string, long> each);

                [JSImport("note", "markers.host")]
                [return: JSMarshalAs<JSType.Discard>]
                private static extern void Note(
                    [JSMarshalAs<JSType.Date>] DateTime when,
                    [JSMarshalAs<JSType.Any>] object? value,
                    [JSMarshalAs<JSType.Array<JSType.Number>>] double[] values,
                    [JSMarshalAs<JSType.MemoryView>] Span<byte> bytes,
                    [JSMarshalAs<JSType.Error>] Exception? error);

                public static int Run(int input) => input;

                [JSExport("total")]
                [return: JSMarshalAs<JSType.Number>]
                public static long Total([JSMarshalAs<JSType.Number>] long first, long second)
                {
                    using (OnEach((value, label) => value + label.Length)) { }
                    Note(DateTime.UnixEpoch, null, [], [], null);
                    return Count(first, second);
                }

                [JSExport("total_later")]
                [return: JSMarshalAs<JSType.Promise<JSType.Number>>]
                public static async Task<long> TotalLater([JSMarshalAs<JSType.Number>] long? start) => await Later(start);
            }
            """);

        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets,
            assembly,
            "EntryPoint",
            "Run",
            WasmTarget.Wasm32) with
        { UseJavaScriptExportBoundary = true });

        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
        var imports = result.InteropManifest.Imports.ToDictionary(import => import.Name);
        Assert.Equal(["i52", "i64"], imports["count"].Parameters.ToArray());
        Assert.Equal("i52", imports["count"].Result);
        Assert.Equal(["i52?"], imports["later"].Parameters.ToArray());
        Assert.Equal("i52", imports["later"].Result);
        var exports = result.InteropManifest.Exports.ToDictionary(export => export.Name);
        Assert.Equal(["i52", "i64"], exports["total"].Parameters.ToArray());
        Assert.Equal("i52", exports["total"].Result);
        Assert.Equal(["i52?"], exports["total_later"].Parameters.ToArray());
        Assert.Equal("i52", exports["total_later"].Result);
        var callback = Assert.Single(result.InteropManifest.Callbacks);
        Assert.Equal(["i52", "string"], callback.Parameters.ToArray());
        Assert.Equal("i52", callback.Result);
    }

    [Theory]
    [InlineData("[JSMarshalAs<JSType.Number>] string value", "void", "parameter 1, which takes JSType.String")]
    [InlineData("int value", "[return: JSMarshalAs<JSType.Promise<JSType.String>>] Task<int>",
        "result, which takes JSType.Promise<JSType.Number>")]
    [InlineData("[JSMarshalAs<JSType.Array<JSType.String>>] double[] values", "void",
        "parameter 1, which takes JSType.Array<JSType.Number>")]
    public void CompilerRejectsJSMarshalAsMarkersThatDoNotFit(string parameter, string result, string message)
    {
        using var assets = TestAssets.Create();
        var returns = result.StartsWith("[return:", StringComparison.Ordinal)
            ? result[..(result.IndexOf(']') + 1)] + "\n                public static async " + result[(result.IndexOf(']') + 2)..]
            : "public static " + result;
        var body = result == "void" ? "{ }" : "{ await Task.Yield(); return 0; }";
        var assembly = assets.CompileSource(
            "MarshalAsMismatchFixture",
            $$"""
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("marked")]
                {{returns}} Marked({{parameter}}) {{body}}
            }
            """);

        var error = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run", WasmTarget.Wasm32) with
            { UseJavaScriptExportBoundary = true }));

        Assert.Contains("does not fit the " + message, error.Diagnostic.Message, StringComparison.Ordinal);
    }

    // .NET's browser runtime declares imports static partial. The SDK's generator
    // supplies each implementing declaration, so they compile and bind unchanged.
    [Fact]
    public void CompilerBindsStaticPartialJSImportsTheSdkGeneratorImplements()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithAnalyzers(
            "PartialImportFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            namespace Consumer
            {
                public static partial class Host
                {
                    [JSImport("add", "partial.host")]
                    internal static partial int Add(int left, int right);

                    public static partial class Nested
                    {
                        [JSImport("label", "partial.host")]
                        internal static partial string? Label([JSMarshalAs<JSType.Number>] long value);
                    }
                }
            }

            public static class EntryPoint
            {
                public static int Run(int input) =>
                    Consumer.Host.Add(input, 1) + (Consumer.Host.Nested.Label(input)?.Length ?? 0);
            }
            """,
            [GeneratorAssembly]);

        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", []));

        var imports = CompilerTestSupport.ProgramImports(result.InteropManifest.Imports).ToDictionary(import => import.Name);
        Assert.Equal(["add", "label"], imports.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["i52"], imports["label"].Parameters.ToArray());
        Assert.Equal("string", imports["label"].Result);
    }

    // C# drops a call to a partial method without an implementation, so an import
    // the generator cannot implement is an error rather than a silent no-op.
    [Fact]
    public void SdkGeneratorRefusesAStaticPartialJSImportWithoutAccessibility()
    {
        using var assets = TestAssets.Create();

        var error = Assert.Throws<RoslynCompilationException>(() => assets.CompileSourceWithAnalyzers(
            "PartialImportWithoutAccessibilityFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static partial class Host
            {
                [JSImport("notify", "partial.host")]
                static partial void Notify(int value);

                public static void Run() => Notify(1);
            }
            """,
            [GeneratorAssembly]));

        Assert.Contains("NWJS001", error.DiagnosticCodes);
    }

    private static string GeneratorAssembly =>
        typeof(NetWasm.JSImportGenerator.JSImportPartialGenerator).Assembly.Location;

    [Fact]
    public void CompilerRejectsOtherStructsAtJavaScriptBoundaries()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "TimeSpanExportFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("wait")]
                public static int Wait(TimeSpan value) => value.Seconds;
            }
            """);

        var error = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run", WasmTarget.Wasm32) with
            { UseJavaScriptExportBoundary = true }));

        Assert.Contains("DateTime, DateTimeOffset", error.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompilerBuildsIdiomaticTaskAndValueTaskExports()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "AsyncHostExportFixture",
            """
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("task_value")]
                public static Task<int> TaskValue(int input) =>
                    Task<int>.FromResult(input + 1);

                [JSExport("value_task_value")]
                public static ValueTask<int> ValueTaskValue(int input) =>
                    new(input + 2);
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
                assets,
                assembly,
                "EntryPoint",
                "Run",
                target) with
            { UseJavaScriptExportBoundary = true });

            CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);

            Assert.Collection(
                result.InteropManifest.Exports,
                export =>
                {
                    Assert.Equal("task_value", export.Name);
                    Assert.Equal(["input"], export.ParameterNames.ToArray());
                    Assert.Equal("task", export.AsyncReturn);
                    Assert.Equal("i32", export.Result);
                    Assert.NotNull(export.StatusExport);
                    Assert.NotNull(export.ResultExport);
                    Assert.NotNull(export.CompleteExport);
                    Assert.Equal("exception-handle-v1", export.CompletionResult);
                },
                export =>
                {
                    Assert.Equal("value_task_value", export.Name);
                    Assert.Equal("value-task", export.AsyncReturn);
                    Assert.Equal("i32", export.Result);
                    Assert.NotNull(export.StatusExport);
                    Assert.NotNull(export.ResultExport);
                    Assert.NotNull(export.CompleteExport);
                    Assert.Equal("exception-handle-v1", export.CompletionResult);
                });
        }
    }

    // Issue #127: an asynchronous export settles with the values a synchronous one
    // returns, read from the completed task as the synchronous result is.
    [Fact]
    public void CompilerBuildsAsynchronousExportsWithReferenceResults()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "AsyncReferenceExportFixture",
            """
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("text")]
                public static async Task<string?> Text(string input)
                {
                    await Task.Yield();
                    return input + "!";
                }

                [JSExport("doubles")]
                public static ValueTask<double[]> Doubles(int count) => new(new double[count]);

                [JSExport("host_object")]
                public static Task<JSObject?> HostObject(JSObject? value) => Task.FromResult(value);
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
                assets,
                assembly,
                "EntryPoint",
                "Run",
                target) with
            { UseJavaScriptExportBoundary = true });

            CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
            var exports = result.InteropManifest.Exports.ToDictionary(export => export.Name);
            foreach (var (name, asyncReturn, type) in new[]
            {
                ("text", "task", "string"),
                ("doubles", "value-task", "f64[]"),
                ("host_object", "task", "object"),
            })
            {
                var export = exports[name];
                Assert.Equal(asyncReturn, export.AsyncReturn);
                Assert.Equal(type, export.Result);
                Assert.NotNull(export.StatusExport);
                Assert.NotNull(export.ResultExport);
                Assert.NotNull(export.CompleteExport);
            }
        }
    }

    [Fact]
    public void CompilerRecordsExportParameterNamesAndNullability()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "ExportNullabilityFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

            #nullable enable
                [JSExport("greet")]
                public static string Greet(string name, string? title, int count) => name;

                [JSExport("maybe")]
                public static string? Maybe(byte[] data) => null;
            #nullable disable

                [JSExport("oblivious")]
                public static string Oblivious(string value) => value;
            }
            """);

        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "EntryPoint", "Run", WasmTarget.Wasm32) with
        { UseJavaScriptExportBoundary = true });

        var exports = result.InteropManifest.Exports.ToDictionary(export => export.Name);
        Assert.Equal(["name", "title", "count"], exports["greet"].ParameterNames.ToArray());
        Assert.Equal([true, false, true], exports["greet"].NonNullableParameters.ToArray());
        Assert.True(exports["greet"].NonNullableResult);
        Assert.Equal([true], exports["maybe"].NonNullableParameters.ToArray());
        Assert.False(exports["maybe"].NonNullableResult);
        // Without nullable annotations a reference stays nullable.
        Assert.Equal([false], exports["oblivious"].NonNullableParameters.ToArray());
        Assert.False(exports["oblivious"].NonNullableResult);
    }

    // Issue #120: as in .NET, a JSExport in a referenced library is exported,
    // so a framework library can ship the callbacks its JavaScript host calls.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void CompilerExportsJSExportsDeclaredInReferencedLibraries(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource(
            "ExportLibrary",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static partial class LibraryExports
            {
                [JSExport("libraryCallback")]
                public static void LibraryCallback(float width, float height)
                {
                }

                [JSExport]
                public static int Twice(int value) => value * 2;
            }
            """);
        var assembly = assets.CompileSource(
            "ExportApplication",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("appCallback")]
                public static int AppCallback(int value) => value + 1;
            }
            """,
            library);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run", target);

        var result = NetWasmCompiler.Compile(options with
        {
            ReferencePaths = [.. options.ReferencePaths, library],
            UseJavaScriptExportBoundary = true,
        });

        var exports = result.InteropManifest.Exports.ToDictionary(export => export.Name);
        Assert.Equal(["Twice", "appCallback", "libraryCallback"], exports.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["width", "height"], exports["libraryCallback"].ParameterNames.ToArray());
    }

    [Fact]
    public void CompilerRejectsAJSExportNameDeclaredByTwoAssemblies()
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource(
            "ResizeLibrary",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static partial class LibraryExports
            {
                [JSExport("resize")]
                public static void OnResize(int width) { }
            }
            """);
        var assembly = assets.CompileSource(
            "ResizeApplication",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("resize")]
                public static void Resize(int width) { }
            }
            """,
            library);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run");

        var error = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(options with
        {
            ReferencePaths = [.. options.ReferencePaths, library],
            UseJavaScriptExportBoundary = true,
        }));

        Assert.Contains("duplicate JSExport name 'resize'", error.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("in ResizeApplication", error.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("in ResizeLibrary", error.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CompilerBuildsPromiseImportWithSuccessAndFailureCallbacks()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "PromiseHostInteropFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                [JSImportPromise("value_async", "consumer.async")]
                private static extern JSSubscription Begin(
                    int input,
                    Action<int> resolve,
                    Action reject);

                public static int Run(int input)
                {
                    var subscription = Begin(input, Resolve, Reject);
                    subscription.Dispose();
                    return input;
                }

                private static void Resolve(int value) { }
                private static void Reject() { }
            }
            """);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            []));

        var import = Assert.Single(CompilerTestSupport.ProgramImports(result.InteropManifest.Imports));
        Assert.Equal("promise", import.Result);
        Assert.True(import.Parameters.AsSpan().SequenceEqual(
            ["i32", "callback", "callback"]));
        Assert.Equal(2, result.InteropManifest.Callbacks.Length);
        Assert.Contains(result.InteropManifest.Callbacks,
            callback => callback.Parameters.AsSpan().SequenceEqual(["i32"]));
        Assert.Contains(result.InteropManifest.Callbacks,
            callback => callback.Parameters.IsEmpty);
    }

    [Fact]
    public void CompilerEmitsCompleteBrowserHostFixtureForBothTargets()
    {
        using var assets = TestAssets.Create();
        var source = File.ReadAllText(Path.Combine(
            assets.Root,
            "tests",
            "end-to-end",
            "host-interop",
            "javascript",
            "ScalarInterop.cs"));
        var assembly = assets.CompileSource("CompleteHostInteropFixture", source);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(new CompilerOptions(
                assembly,
                [assets.CoreLib],
                "EntryPoint",
                "Run",
                [],
                target));

            Assert.NotEmpty(result.ApplicationModule);
            Assert.Equal(target == WasmTarget.Wasm32 ? "wasm32" : "wasm64",
                result.InteropManifest.Target);
            Assert.Contains(result.InteropManifest.Imports,
                import => import.Result == "f64");
            Assert.Contains(result.InteropManifest.Imports,
                import => import.Result == "u64");
            Assert.Contains(result.InteropManifest.Imports,
                import => import.Result == "subscription");
            Assert.Contains(result.InteropManifest.Callbacks,
                callback => callback.Parameters.Contains("string"));
            Assert.Contains(result.InteropManifest.Callbacks,
                callback => callback.Parameters.Contains("bytes"));
        }
    }

    // A [WasmImportLinkage] declaration imports its entry point from the module
    // its library names, which the host supplies; no linked archive defines it.
    [Fact]
    public void CompilerImportsWasmImportLinkageDeclarationsFromTheHost()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "WasmImportLinkageFixture",
            """
            using System.Runtime.InteropServices;

            public static class HostUi
            {
                [DllImport("host_ui", EntryPoint = "create_node"), WasmImportLinkage]
                public static extern ulong CreateNode(uint type);
            }

            public static class EntryPoint
            {
                public static int Run(int input) => (int)HostUi.CreateNode((uint)input);
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [])
        {
            ImportModules = ["host_gl"],
        });

        var import = Assert.Single(result.FunctionImports, candidate => candidate.Name == "create_node");
        Assert.Equal("host_ui", import.Module);
        Assert.Equal(CliValueKind.I8, import.Type.Result);
        Assert.Equal([CliValueKind.I4], import.Type.Parameters.ToArray());
        Assert.Equal(["host_gl", "host_ui"], result.InteropManifest.ImportModules.ToArray());
        Assert.DoesNotContain(result.NativeImports, native => native.EntryPoint == "create_node");
        Assert.Empty(result.InteropManifest.Imports);
    }

    [Theory]
    [InlineData("netwasm.runtime.v1")]
    [InlineData("wasi:io/streams@0.2.0")]
    [InlineData("wasi_snapshot_preview1")]
    public void CompilerRejectsReservedWasmImportLinkageModules(string module)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "ReservedWasmImportLinkageFixture",
            $$"""
            using System.Runtime.InteropServices;

            public static class Host
            {
                [DllImport("{{module}}", EntryPoint = "read"), WasmImportLinkage]
                public static extern int Read();
            }

            public static class EntryPoint
            {
                public static int Run(int input) => Host.Read();
            }
            """);

        var error = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [])));
        Assert.Contains("[WasmImportLinkage]", error.Message);
    }

    [Fact]
    public void CompilerBuildsDeterministicScalarHostInteropManifest()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "HostInteropFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class HostMath
            {
                [JSImport("add", "consumer.math")]
                public static extern int Add(int left, int right);

                [JSImport("report", "consumer.math")]
                public static extern void Report(int value);

                [JSImport("receive", "consumer.math")]
                public static extern void Receive(string? value);

                [JSImport("echo", "consumer.math")]
                public static extern string? Echo(string? value);
            }

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    HostMath.Report(input);
                    HostMath.Receive("a\0Ω\ud800");
                    return HostMath.Echo(null) is null ? HostMath.Add(input, 2) : 0;
                }

                [JSExport("twice")]
                public static int Twice(int input) => input * 2;
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [],
            WasmTarget.Wasm64));

        var programImports = CompilerTestSupport.ProgramImports(result.InteropManifest.Imports).ToArray();
        Assert.Equal(4, programImports.Length);
        var import = programImports[0];
        Assert.Equal("wasm64", result.InteropManifest.Target);
        Assert.Equal(0, result.InteropManifest.StatusAbi.SuccessStatus);
        Assert.Equal(1, result.InteropManifest.StatusAbi.HostFailureStatus);
        Assert.Equal(0, result.InteropManifest.StatusAbi.ScalarResultOffset);
        Assert.Equal(8, result.InteropManifest.TargetLayout.ManagedReferenceSize);
        Assert.Equal(8, result.InteropManifest.TargetLayout.StringLengthOffset);
        Assert.Equal(12, result.InteropManifest.TargetLayout.StringDataOffset);
        Assert.Equal("consumer.math", import.Module);
        Assert.Equal("add", import.Name);
        Assert.Equal(2, import.Parameters.Length);
        Assert.Equal("i32", import.Parameters[0]);
        Assert.Equal("i32", import.Parameters[1]);
        Assert.Equal("i32", import.Result);
        // A scalar import takes its arguments and returns its result directly.
        Assert.Equal(JavaScriptDirectImport.DirectCall, import.Call);
        var physicalImport = result.FunctionImports.Single(candidate =>
            candidate.Module == import.Module && candidate.Name == import.Name);
        Assert.Equal([CliValueKind.I4, CliValueKind.I4], physicalImport.Type.Parameters.ToArray());
        Assert.Equal(CliValueKind.I4, physicalImport.Type.Result);
        var echoImport = programImports[1];
        Assert.Equal(JavaScriptDirectImport.StatusCall, echoImport.Call);
        var echoPhysical = result.FunctionImports.Single(candidate =>
            candidate.Module == echoImport.Module && candidate.Name == echoImport.Name);
        Assert.Equal(CliValueKind.ManagedAddress, echoPhysical.Type.Parameters[^1]);
        Assert.Equal(CliValueKind.I4, echoPhysical.Type.Result);
        Assert.Equal("echo", echoImport.Name);
        Assert.Equal("string", Assert.Single(echoImport.Parameters));
        Assert.Equal("string", echoImport.Result);
        var receiveImport = programImports[2];
        Assert.Equal("receive", receiveImport.Name);
        Assert.Equal("void", receiveImport.Result);
        Assert.Equal("string", Assert.Single(receiveImport.Parameters));
        var reportImport = programImports[3];
        Assert.Equal("report", reportImport.Name);
        Assert.Equal("void", reportImport.Result);
        Assert.Equal(JavaScriptDirectImport.DirectCall, reportImport.Call);
        Assert.Equal(CliValueKind.Void, result.FunctionImports.Single(candidate =>
            candidate.Module == reportImport.Module && candidate.Name == reportImport.Name).Type.Result);
        var export = Assert.Single(result.InteropManifest.Exports);
        Assert.Equal("twice", export.Name);
        Assert.Equal("i32", Assert.Single(export.Parameters));
        Assert.Equal("i32", export.Result);
    }

    // .NET's JSImport generator gives a JSImport a body that binds it through JSFunctionBinding and marks it
    // [DebuggerNonUserCode], as Microsoft.Testing.Platform's browser console has: NetWasm compiles it as ordinary code,
    // and the binding throws PlatformNotSupportedException, as on .NET's platforms without a browser.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void GeneratedJSImportBodiesCompileAndTheirBindingIsUnsupported(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileUnsafeSource(
            "GeneratedJSImportFixture",
            """
            using System;
            using System.Diagnostics;
            using System.Runtime.InteropServices.JavaScript;

            public static class BrowserConsole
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
                public static int Run(int input)
                {
                    try
                    {
                        BrowserConsole.Log("hello");
                        return -1;
                    }
                    catch (PlatformNotSupportedException)
                    {
                        return input + 1;
                    }
                }
            }
            """);

        var result = NetWasmCompiler.Compile(new(assembly, [assets.CoreLib], "EntryPoint", "Run",
            [new("run", "EntryPoint", "Run")], Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        Assert.Equal(42, CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule,
            assets.Directory, 41, target, result.StaticDataEnd));
    }

    [Fact]
    public void CompilerRejectsJSImportWithManagedBody()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "InvalidHostInteropFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                [JSImport("bad", "consumer.math")]
                public static int Bad(int input) => input;

                public static int Run(int input) => Bad(input);
            }
            """);

        var exception = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            new CompilerOptions(
                assembly,
                [assets.CoreLib],
                "EntryPoint",
                "Run",
                [])));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, exception.Diagnostic.Code);
        Assert.Contains("JSImport must be a bodyless static method", exception.Message);
    }

    [Fact]
    public void CompilerRejectsInstanceJSExport()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "InvalidHostExportFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public sealed class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("bad")]
                public int Bad(int input) => input;
            }
            """);

        var exception = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [])));

        Assert.Contains("JSExport must be a static method with a CIL body", exception.Message);
    }

    [Fact]
    public void CompilerBuildsSynchronousStringJSExport()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "StringHostExportSignatureFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("echo")]
                public static string Echo(string left, string right) => left + right;

                [JSExport("value")]
                public static string Value() => "result";
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(new CompilerOptions(
                assembly,
                [assets.CoreLib],
                "EntryPoint",
                "Run",
                [],
                target));

            var export = Assert.Single(result.InteropManifest.Exports,
                candidate => candidate.Name == "echo");
            Assert.Equal("echo", export.Name);
            Assert.Equal(["string", "string"], export.Parameters.ToArray());
            Assert.Equal("string", export.Result);
            var resultOnly = Assert.Single(result.InteropManifest.Exports,
                candidate => candidate.Name == "value");
            Assert.Empty(resultOnly.Parameters);
            Assert.Equal("string", resultOnly.Result);
            Assert.Contains(result.FunctionImports,
                import => import.Module == "netwasm.host.v1" &&
                    import.Name == "interop_string_length");
            Assert.Contains(result.FunctionImports,
                import => import.Module == "netwasm.host.v1" &&
                    import.Name == "interop_copy_string_utf16");
        }
    }

    [Fact]
    public void CompilerEmitsByteArrayJavaScriptExportBoundary()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "ByteArrayHostExportSignatureFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("echo_bytes")]
                public static byte[] EchoBytes(byte[] input) => input;
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(new CompilerOptions(
                assembly,
                [assets.CoreLib],
                "EntryPoint",
                "Run",
                [],
                target));

            var export = Assert.Single(result.InteropManifest.Exports,
                candidate => candidate.Name == "echo_bytes");
            Assert.Equal(["bytes"], export.Parameters.ToArray());
            Assert.Equal("bytes", export.Result);
            // A number array enters managed code staged in linear memory: no host service reads it, and the
            // export frees the staged block through the runtime.
            Assert.DoesNotContain(result.FunctionImports,
                import => import.Module == "netwasm.host.v1" && import.Name.StartsWith("interop_byte", StringComparison.Ordinal));
            Assert.Contains(result.FunctionImports,
                import => import.Module == "netwasm.runtime.v1" && import.Name == "native_free");
        }
    }

    [Fact]
    public void CompilerEmitsJSObjectJavaScriptExportBoundary()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "HostObjectExportFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("pick")]
                public static JSObject? Pick(JSObject? first, JSObject? second) => first ?? second;
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(new CompilerOptions(
                assembly,
                [assets.CoreLib],
                "EntryPoint",
                "Run",
                [],
                target,
                UseJavaScriptExportBoundary: true));

            var export = Assert.Single(result.InteropManifest.Exports,
                candidate => candidate.Name == "pick");
            Assert.Equal(["object", "object"], export.Parameters.ToArray());
            Assert.Equal("object", export.Result);
            Assert.Contains(result.FunctionImports,
                import => import.Module == "netwasm.host.v1" &&
                    import.Name == "interop_release_handle");
        }
    }

    [Fact]
    public void CompilerEmitsTypedArrayJavaScriptBoundaries()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "TypedArrayHostBoundaryFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;

            public delegate int SampleCallback(ushort[] samples);

            public static class Host
            {
                [JSImport("scale", "consumer.arrays")]
                public static extern long[] Scale(float[] values);

                [JSImport("watch", "consumer.arrays")]
                public static extern JSSubscription Watch(SampleCallback callback);
            }

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    using var subscription = Host.Watch(samples => samples.Length);
                    return Host.Scale([1f, 2f]).Length + input;
                }

                [JSExport("average")]
                public static double[] Average(int[] values, sbyte[] signs, uint[] flags, ulong[] ids, short[] deltas) =>
                    [values.Length + signs.Length + flags.Length + ids.Length + deltas.Length];
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(new CompilerOptions(
                assembly,
                [assets.CoreLib],
                "EntryPoint",
                "Run",
                [],
                target));

            CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
            var export = Assert.Single(result.InteropManifest.Exports, candidate => candidate.Name == "average");
            Assert.Equal(["i32[]", "i8[]", "u32[]", "u64[]", "i16[]"], export.Parameters.ToArray());
            Assert.Equal("f64[]", export.Result);
            var scale = Assert.Single(result.InteropManifest.Imports, candidate => candidate.Name == "scale");
            Assert.Equal(["f32[]"], scale.Parameters.ToArray());
            Assert.Equal("i64[]", scale.Result);
            Assert.Equal(["u16[]"], Assert.Single(result.InteropManifest.Callbacks).Parameters.ToArray());
            // A number array enters managed code staged in linear memory: no host service reads it, and the
            // export frees the staged block through the runtime.
            Assert.DoesNotContain(result.FunctionImports,
                import => import.Module == "netwasm.host.v1" && import.Name.StartsWith("interop_byte", StringComparison.Ordinal));
            Assert.Contains(result.FunctionImports,
                import => import.Module == "netwasm.runtime.v1" && import.Name == "native_free");
        }
    }

    [Fact]
    public void CompilerPassesSpanJSImportParametersAsMemoryViews()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "SpanViewHostBoundaryFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;

            public static class Host
            {
                [JSImport("upload", "consumer.views")]
                public static extern int Upload(Span<byte> pixels, ReadOnlySpan<double> samples, Span<long> ids, int count);
            }

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    Span<long> ids = stackalloc long[2];
                    return Host.Upload(new byte[input], new[] { 1.5, 2.5 }, ids, input);
                }
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(new CompilerOptions(
                assembly,
                [assets.CoreLib],
                "EntryPoint",
                "Run",
                [],
                target));

            CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
            var upload = Assert.Single(result.InteropManifest.Imports, candidate => candidate.Name == "upload");
            Assert.Equal(["u8-view", "f64-view", "i64-view", "i32"], upload.Parameters.ToArray());
            Assert.Equal("i32", upload.Result);
            Assert.Equal(0, result.InteropManifest.TargetLayout.SpanReferenceOffset);
            Assert.Equal(target == WasmTarget.Wasm32 ? 4 : 8, result.InteropManifest.TargetLayout.SpanLengthOffset);
            // Each span passes the address of its copy; the value frame comes last.
            var import = Assert.Single(result.FunctionImports, candidate => candidate.Module == "consumer.views");
            Assert.Equal(
                [CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.ManagedAddress,
                    CliValueKind.I4, CliValueKind.ManagedAddress],
                import.Type.Parameters.ToArray());
        }
    }

    [Fact]
    public void CompilerRejectsSpanParametersOnAsynchronousJSImport()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "AsyncSpanImportFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class Host
            {
                [JSImport("upload", "consumer.views")]
                public static extern Task<int> Upload(ReadOnlySpan<byte> pixels);
            }

            public static class EntryPoint
            {
                public static int Run(int input) => Host.Upload(new byte[input]).Result;
            }
            """);

        var exception = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [])));

        Assert.Contains("an asynchronous JSImport cannot take them", exception.Message);
    }

    [Fact]
    public void CompilerRejectsSpanJSExportParameters()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "SpanExportFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("measure")]
                public static int Measure(Span<byte> pixels) => pixels.Length;
            }
            """);

        var exception = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [])));

        Assert.Contains("JSExport currently supports", exception.Message);
    }

    // .NET's MemoryView of an ArraySegment: CoreLib gives JavaScript a view that keeps the array alive until
    // JavaScript disposes or collects it, so an asynchronous import can take one, with or without the marker.
    [Fact]
    public void CompilerPassesArraySegmentsAsMemoryViews()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "ArraySegmentFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class Host
            {
                [JSImport("write", "consumer.stream")]
                public static extern Task WriteAsync(JSObject stream, [JSMarshalAs<JSType.MemoryView>] ArraySegment<byte> data);

                [JSImport("sum", "consumer.stream")]
                public static extern double Sum(ArraySegment<double> values);
            }

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("save")]
                public static async Task<double> Save(JSObject stream)
                {
                    var bytes = new byte[] { 1, 2, 3, 4 };
                    await Host.WriteAsync(stream, new ArraySegment<byte>(bytes, 1, 2));
                    return Host.Sum(new ArraySegment<double>([0.5, 1.5]));
                }
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
                assets,
                assembly,
                "EntryPoint",
                "Run",
                target) with
            { UseJavaScriptExportBoundary = true });

            CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
            var imports = result.InteropManifest.Imports.ToDictionary(import => import.Name);
            Assert.Equal(["object", "memory-view"], imports["write"].Parameters.ToArray());
            Assert.Equal(["memory-view"], imports["sum"].Parameters.ToArray());
            Assert.Contains(result.InteropManifest.Imports,
                import => import.Module == RuntimeAbi.HostModule && import.Name == "value_from_memory_view");
        }
    }

    // The view only goes to JavaScript: no result, export or callback takes an ArraySegment.
    [Theory]
    [InlineData("[JSImport(\"made\", \"consumer.stream\")] public static extern ArraySegment<byte> Made();", "JSImport currently supports")]
    [InlineData("[JSExport(\"take\")] public static int Take(ArraySegment<byte> data) => data.Count;", "JSExport currently supports")]
    [InlineData("[JSImport(\"each\", \"consumer.stream\")] public static extern void Each(Action<ArraySegment<byte>> visit);", "JSImport callbacks support")]
    public void CompilerKeepsArraySegmentsToImportParameters(string member, string message)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "ArraySegmentRejectionFixture",
            $$"""
            using System;
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                {{member}}

                public static int Run(int input) => input;
            }
            """);

        var exception = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [])));

        Assert.Contains(message, exception.Message);
    }

    // A JSSubscription releases the one callback it owns, so it cannot own two.
    [Fact]
    public void CompilerRejectsASubscriptionOwningTwoCallbacks()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "InvalidCallbackResultFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;

            public static class Host
            {
                [JSImport("bad", "consumer.callback")]
                public static extern JSSubscription Bad(Func<int, int> first, Action second);
            }

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    using (Host.Bad(value => value * 2, () => { })) { }
                    return input;
                }
            }
            """);

        var exception = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [])));

        Assert.Contains("JSSubscription takes exactly one delegate parameter", exception.Message);
    }

    // As on .NET, an import with any other result takes callbacks, which belong to JavaScript.
    [Fact]
    public void CompilerPassesCallbacksToImportsWithAnyResult()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "CallbackResultFixture",
            """
            using System;
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class Host
            {
                [JSImport("onBack", "consumer.callback")]
                public static extern void OnBack(Func<bool> handler);

                [JSImport("both", "consumer.callback")]
                public static extern int Both(Func<int, int> transform, string label, Action done);

                [JSImport("later", "consumer.callback")]
                public static extern Task<int> Later(Func<int, int> transform);
            }

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("wire")]
                public static async Task<int> Wire(int input)
                {
                    Host.OnBack(() => input > 0);
                    var both = Host.Both(value => value + input, "x", () => { });
                    return both + await Host.Later(value => value * input);
                }
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
                assets,
                assembly,
                "EntryPoint",
                "Run",
                target) with
            { UseJavaScriptExportBoundary = true });

            CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
            var imports = result.InteropManifest.Imports.ToDictionary(import => import.Name);
            Assert.Equal(["callback"], imports["onBack"].Parameters.ToArray());
            Assert.Equal("void", imports["onBack"].Result);
            Assert.Equal(["callback", "string", "callback"], imports["both"].Parameters.ToArray());
            Assert.Equal(["callback"], imports["later"].Parameters.ToArray());
            Assert.Equal(
                ["both:0", "both:2", "later:0", "onBack:0"],
                result.InteropManifest.Callbacks
                    .Select(callback => callback.ImportName + ":" + callback.ParameterIndex)
                    .Order(StringComparer.Ordinal)
                    .ToArray());
        }
    }

    [Fact]
    public void CompilerRejectsJSImportWithoutExplicitConsumerModule()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "ImplicitModuleHostInteropFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                [JSImport("bad")]
                public static extern int Bad(int input);

                public static int Run(int input) => Bad(input);
            }
            """);

        var exception = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            new CompilerOptions(
                assembly,
                [assets.CoreLib],
                "EntryPoint",
                "Run",
                [])));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, exception.Diagnostic.Code);
        Assert.Contains("must name a global function, as \"globalThis.<path>\"", exception.Message);
    }

    // As on .NET's browser runtime, an import without a module calls the global function its name gives; the host
    // resolves the name from globalThis, and the module is NetWasm's own.
    [Fact]
    public void CompilerBuildsGlobalFunctionImportsWithoutAModule()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "GlobalFunctionHostInteropFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                [JSImport("globalThis.Math.max")]
                public static extern double Max(double left, double right);

                public static int Run(int input) => (int)Max(input, 7);
            }
            """);

        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets,
            assembly,
            "EntryPoint",
            "Run") with
        { UseJavaScriptExportBoundary = true });

        var import = Assert.Single(CompilerTestSupport.ProgramImports(result.InteropManifest.Imports));
        Assert.Equal(("netwasm.host.v1", "globalThis.Math.max"), (import.Module, import.Name));
    }

    [Theory]
    [InlineData("globalThis.")]
    [InlineData("Math.max")]
    public void CompilerRejectsAModuleLessImportOfNoGlobalFunction(string name)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "ModuleLessHostInteropFixture",
            $$"""
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                [JSImport("{{name}}")]
                public static extern double Max(double left, double right);

                public static int Run(int input) => (int)Max(input, 7);
            }
            """);

        var exception = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run") with
            { UseJavaScriptExportBoundary = true }));

        Assert.Contains("must name a global function", exception.Message);
    }

    [Fact]
    public void CompilerBuildsOpaqueJSObjectImports()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "HostObjectInteropFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class HostObjects
            {
                [JSImport("create", "consumer.objects")]
                public static extern JSObject? Create();

                [JSImport("value", "consumer.objects")]
                public static extern int Value(JSObject? value);
            }

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var value = HostObjects.Create();
                    if (value is null)
                    {
                        return 0;
                    }
                    var result = HostObjects.Value(value);
                    value.Dispose();
                    return result;
                }
            }
            """);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            []));

        var create = result.InteropManifest.Imports.Single(import => import.Name == "create");
        Assert.Equal("object", create.Result);
        var value = result.InteropManifest.Imports.Single(import => import.Name == "value");
        Assert.Equal("object", Assert.Single(value.Parameters));
        Assert.Equal("i32", value.Result);
    }

    [Fact]
    public void CompilerBuildsManagedCallbackSubscriptionThunk()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "HostCallbackInteropFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public delegate int Transform(int value);

            public static class HostCallbacks
            {
                [JSImport("subscribe", "consumer.callbacks")]
                public static extern JSSubscription Subscribe(Transform callback);
            }

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var subscription = HostCallbacks.Subscribe(Double);
                    subscription.Dispose();
                    return input;
                }

                private static int Double(int value) => value * 2;
            }
            """);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            []));

        var import = Assert.Single(CompilerTestSupport.ProgramImports(result.InteropManifest.Imports));
        Assert.Equal("callback", Assert.Single(import.Parameters));
        Assert.Equal("subscription", import.Result);
        var callback = Assert.Single(result.InteropManifest.Callbacks);
        Assert.Equal("consumer.callbacks", callback.Module);
        Assert.Equal("subscribe", callback.ImportName);
        Assert.Equal(0, callback.ParameterIndex);
        Assert.Equal("i32", Assert.Single(callback.Parameters));
        Assert.Equal("i32", callback.Result);
        Assert.Equal("netwasm.callback.0.consumer.callbacks#subscribe.0", callback.ExportName);
    }

    // A callback takes and returns what a synchronous export does: any number of
    // string, array and JSObject arguments, and the same results.
    [Fact]
    public void CompilerBuildsCallbacksWithTheExportValueTypes()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "RichCallbackInteropFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public delegate string? Describe(string? name, string? title, JSObject? element, double[]? values);

            public delegate JSObject? Choose(JSObject? first, int[]? order);

            public static class HostCallbacks
            {
                [JSImport("describe", "consumer.callbacks")]
                public static extern JSSubscription OnDescribe(Describe callback);

                [JSImport("choose", "consumer.callbacks")]
                public static extern JSSubscription OnChoose(Choose callback);
            }

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    using var describing = HostCallbacks.OnDescribe((name, title, element, values) =>
                        name + title + (element is null ? "" : "!") + values?.Length);
                    using var choosing = HostCallbacks.OnChoose((first, order) => order is null ? null : first);
                    return input;
                }
            }
            """);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            var result = NetWasmCompiler.Compile(new CompilerOptions(
                assembly, [assets.CoreLib], "EntryPoint", "Run", [], target));

            CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
            var callbacks = result.InteropManifest.Callbacks.ToDictionary(callback => callback.ImportName);
            Assert.Equal(["string", "string", "object", "f64[]"], callbacks["describe"].Parameters.ToArray());
            Assert.Equal("string", callbacks["describe"].Result);
            Assert.Equal(["object", "i32[]"], callbacks["choose"].Parameters.ToArray());
            Assert.Equal("object", callbacks["choose"].Result);
        }
    }

    [Fact]
    public void CompilerMapsNativeIntegerInteropToTheSelectedTargetWidth()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "NativeIntegerInteropFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class NativeHost
            {
                [JSImport("round_trip", "consumer.native")]
                public static extern nint RoundTrip(nint value);
            }

            public static class EntryPoint
            {
                public static int Run(int input) => (int)NativeHost.RoundTrip((nint)input);
            }
            """);

        var wasm32 = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [],
            WasmTarget.Wasm32));
        var wasm64 = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [],
            WasmTarget.Wasm64));

        var wasm32Import = Assert.Single(CompilerTestSupport.ProgramImports(wasm32.InteropManifest.Imports));
        var wasm64Import = Assert.Single(CompilerTestSupport.ProgramImports(wasm64.InteropManifest.Imports));
        Assert.Equal("i32", Assert.Single(wasm32Import.Parameters));
        Assert.Equal("i32", wasm32Import.Result);
        Assert.Equal("i64", Assert.Single(wasm64Import.Parameters));
        Assert.Equal("i64", wasm64Import.Result);
    }

    [Fact]
    public void CompilerRejectsDuplicateExportsAndUnsupportedHostSignaturesDeterministically()
    {
        using var assets = TestAssets.Create();
        var duplicateAssembly = assets.CompileSource(
            "DuplicateExportInteropFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public static class EntryPoint
            {
                public static int Run(int input) => input;

                [JSExport("duplicate")]
                public static int First(int input) => input;

                [JSExport("duplicate")]
                public static int Second(int input) => input;
            }
            """);
        var duplicate = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            new CompilerOptions(duplicateAssembly, [assets.CoreLib], "EntryPoint", "Run", [])));
        Assert.Equal(DiagnosticCode.UnsupportedMetadata, duplicate.Diagnostic.Code);
        Assert.Contains("duplicate JSExport name 'duplicate'", duplicate.Message);

        var unsupportedAssembly = assets.CompileSource(
            "UnsupportedInteropSignatureFixture",
            """
            using System.Runtime.InteropServices.JavaScript;

            public sealed class Widget;

            public static class Host
            {
                [JSImport("bad", "consumer.invalid")]
                public static extern Widget Bad(Widget value);
            }

            public static class EntryPoint
            {
                public static int Run(int input) => input;
            }
            """);
        var unsupported = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            new CompilerOptions(unsupportedAssembly, [assets.CoreLib], "EntryPoint", "Run", [])));
        Assert.Equal(DiagnosticCode.UnsupportedMetadata, unsupported.Diagnostic.Code);
        Assert.Contains("JSImport currently supports primitive scalars", unsupported.Message);
    }
}
