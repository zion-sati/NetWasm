// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Text.RegularExpressions;
using NetWasm.Compiler.Core;
using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Tests.TestSupport;

namespace NetWasm.Runtime.Pack.Tests.Materialization;

public sealed class RuntimeLinkExportPlanBuilderTests
{
    [Fact]
    public void KeepsPublicRuntimeExportsOutOfTheNativeRemovalPlan()
    {
        var capability = Assert.IsAssignableFrom<IRuntimeLinkExportPlanBuilder>(new RuntimeLinkExportPlanBuilder());
        var plan = capability.Build(new(["initialize", "native", "__heap_base"],
            [Binding("native"), Binding("other"), Binding("other"), Binding("emscripten_stack_get_current"), Binding("__start_em_asm")]));
        Assert.Contains("--export=native", plan.Arguments);
        Assert.Contains("--export=other", plan.Arguments);
        Assert.Contains("--export-if-defined=__start_em_asm", plan.Arguments);
        Assert.Equal([new("__global_base", 3), new("__data_end", 3), new("__stack_low", 3), new("__stack_high", 3),
            new RuntimeLinkExport("other", 0)], plan.InternalExports.ToArray());
    }

    // Each of the runtime's own lines on standard error is linked only for a program that can cause what it reports.
    [Theory]
    [InlineData("dispatch-miss-report", "report_dispatch_miss")]
    [InlineData("unhandled-exception-report", "report_unhandled_exception")]
    [InlineData("unobserved-task-report", "report_unobserved_task_exception")]
    [InlineData("random-seed", null)]
    public void ExportsOnlyTheReportsTheProgramCanCause(string feature, string? report)
    {
        var plan = new RuntimeLinkExportPlanBuilder().Build(new(
            ["initialize", "report_dispatch_miss", "report_unhandled_exception", "report_unobserved_task_exception"], [])
        {
            RuntimeFeatures = [feature],
        });

        Assert.Contains("--export=initialize", plan.Arguments);
        Assert.Equal(
            report is null ? [] : ["--export=" + report],
            plan.Arguments.Where(argument => argument.StartsWith("--export=report_", StringComparison.Ordinal)));
    }

    [Fact]
    public void NonNativePlanPreservesExistingExportOrderWithoutTemporaryRoots()
    {
        var plan = new RuntimeLinkExportPlanBuilder().Build(new(["initialize", "allocate"], [])
        {
            RuntimeFeatures = [],
        });
        Assert.Equal(["--export=emscripten_stack_get_current", "--export=_emscripten_stack_restore",
            "--export-if-defined=__start_em_asm", "--export-if-defined=__stop_em_asm",
            "--export-if-defined=__start_em_lib_deps", "--export-if-defined=__stop_em_lib_deps",
            "--export-if-defined=__start_em_js", "--export-if-defined=__stop_em_js",
            "--export=initialize", "--export=allocate"], plan.Arguments.ToArray());
        Assert.Empty(plan.InternalExports);
    }

    // A program without a startup snapshot keeps neither the runtime's snapshot functions nor what only they reach.
    [Fact]
    public void ExportsTheSnapshotFunctionsOnlyForAProgramThatStartsFromOne()
    {
        var builder = new RuntimeLinkExportPlanBuilder();
        ImmutableArray<string> exports = ["initialize", "startup_snapshot_begin", "startup_snapshot_resume", "startup_snapshot_waiting"];

        var ordinary = builder.Build(new(exports, []) { RuntimeFeatures = [] });
        var snapshot = builder.Build(new(exports, []) { RuntimeFeatures = ["startup-snapshot"] });

        Assert.Contains("--export=initialize", ordinary.Arguments);
        Assert.DoesNotContain(ordinary.Arguments, argument => argument.Contains("startup_snapshot", StringComparison.Ordinal));
        Assert.Contains("--export=startup_snapshot_begin", snapshot.Arguments);
        Assert.Contains("--export=startup_snapshot_resume", snapshot.Arguments);
        Assert.Contains("--export=startup_snapshot_waiting", snapshot.Arguments);
    }

    // The recorder's state is written only through these functions, so a link without them drops what reads it.
    [Theory]
    [InlineData(RuntimeAbi.RuntimeStackTraceFrameEnter)]
    [InlineData(RuntimeAbi.RuntimeStackTraceFrameLocation)]
    [InlineData(RuntimeAbi.RuntimeStackTraceFrameLeave)]
    [InlineData(RuntimeAbi.RuntimeStackTraceInitialize)]
    [InlineData(RuntimeAbi.RuntimeStackTraceRegisterSymbol)]
    public void ExportsTheStackTraceRecorderOnlyForAProgramThatRecordsStackTraces(string export)
    {
        var builder = new RuntimeLinkExportPlanBuilder();
        ImmutableArray<string> exports = ["initialize", export, "begin_throw"];

        var ordinary = builder.Build(new(exports, []) { RuntimeFeatures = [] });
        var others = builder.Build(new(exports, [])
        {
            RuntimeFeatures = NetWasmRuntimeFeatureIds.All.Remove(NetWasmRuntimeFeatureIds.StackTrace),
        });
        var recording = builder.Build(new(exports, []) { RuntimeFeatures = [NetWasmRuntimeFeatureIds.StackTrace] });
        var everything = builder.Build(new(exports, []) { RuntimeFeatures = NetWasmRuntimeFeatureIds.All });

        Assert.All([ordinary, others], plan =>
        {
            Assert.DoesNotContain("--export=" + export, plan.Arguments);
            Assert.Contains("--export=initialize", plan.Arguments);
            Assert.Contains("--export=begin_throw", plan.Arguments);
        });
        Assert.All([recording, everything], plan => Assert.Contains("--export=" + export, plan.Arguments));
    }

    // Unwinding asks for the mark in every program, and it turns no recording on.
    [Fact]
    public void KeepsTheStackTraceMarkForEveryProgram() =>
        Assert.Contains(
            "--export=" + RuntimeAbi.RuntimeFrameMarkStackTrace,
            new RuntimeLinkExportPlanBuilder()
                .Build(new([RuntimeAbi.RuntimeFrameMarkStackTrace], []) { RuntimeFeatures = [] }).Arguments);

    [Fact]
    public void AJavaScriptHostKeepsOnlyTheRuntimeExportsItCalls()
    {
        var builder = new RuntimeLinkExportPlanBuilder();
        var request = new RuntimeLinkExportPlanRequest(["initialize", "handle_release", "collect_when_idle"], [])
        {
            SystemExports = ["sin"],
        };
        var otherHost = builder.Build(request);
        var javaScriptHost = builder.Build(request with { JavaScriptHost = true });

        // The program imports the runtime's functions by these exports, so the runtime links the same way.
        Assert.Equal(otherHost.Arguments.ToArray(), javaScriptHost.Arguments.ToArray());
        Assert.Equal([new("sin", 0)], otherHost.InternalExports.ToArray());
        Assert.Equal([new("sin", 0), new("emscripten_stack_get_current", 0), new("_emscripten_stack_restore", 0),
            new RuntimeLinkExport("initialize", 0)], javaScriptHost.InternalExports.ToArray());
    }

    // The runtime exports the rare half of entering and leaving a root frame only to carry an inline intent, so every
    // program drops it.
    [Theory]
    [InlineData("root_frame_enter_slow", false, false)]
    [InlineData("root_frame_enter_slow", false, true)]
    [InlineData("root_frame_enter_slow", true, false)]
    [InlineData("root_frame_enter_slow", true, true)]
    [InlineData("root_frame_leave_slow", false, false)]
    [InlineData("root_frame_leave_slow", false, true)]
    [InlineData("root_frame_leave_slow", true, false)]
    [InlineData("root_frame_leave_slow", true, true)]
    public void NoProgramKeepsTheExportOfARareHalfOfARootFrame(string export, bool javaScriptHost, bool nativeLibrary)
    {
        var plan = new RuntimeLinkExportPlanBuilder().Build(
            new(["handle_release", export], nativeLibrary ? [Binding("other")] : [])
            {
                JavaScriptHost = javaScriptHost,
                RuntimeFeatures = [],
            });

        Assert.Contains("--export=" + export, plan.Arguments);
        Assert.Single(plan.InternalExports, internalExport => internalExport == new RuntimeLinkExport(export, 0));
        Assert.DoesNotContain(plan.InternalExports, internalExport => internalExport.Name == "handle_release");
    }

    // The runtime exports the function that runs finalizers only to carry an inline intent, so every program drops it.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NoProgramKeepsTheExportOfTheFunctionThatRunsFinalizers(bool javaScriptHost, bool nativeLibrary)
    {
        const string export = "collector_invoke_finalizers";
        var request = new RuntimeLinkExportPlanRequest(["handle_release", export], nativeLibrary ? [Binding("other")] : [])
        {
            JavaScriptHost = javaScriptHost,
            RuntimeFeatures = [NetWasmRuntimeFeatureIds.Finalization],
        };
        var builder = new RuntimeLinkExportPlanBuilder();

        var finalizing = builder.Build(request);
        var others = builder.Build(request with { RuntimeFeatures = NetWasmRuntimeFeatureIds.All.Remove(NetWasmRuntimeFeatureIds.Finalization) });

        Assert.Contains("--export=" + export, finalizing.Arguments);
        Assert.Single(finalizing.InternalExports, internalExport => internalExport == new RuntimeLinkExport(export, 0));
        Assert.DoesNotContain("--export=" + export, others.Arguments);
        Assert.DoesNotContain(others.InternalExports, internalExport => internalExport.Name == export);
        Assert.All([finalizing, others], plan =>
            Assert.DoesNotContain(plan.InternalExports, internalExport => internalExport.Name == "handle_release"));
    }

    [Fact]
    public void AJavaScriptHostDropsANativeLibrarysRuntimeImportOnce()
    {
        var plan = new RuntimeLinkExportPlanBuilder().Build(new(["initialize", "native_free"],
            [Binding("initialize"), Binding("native_free"), Binding("other")])
        {
            JavaScriptHost = true,
        });
        Assert.Single(plan.InternalExports, export => export.Name == "initialize");
        Assert.Single(plan.InternalExports, export => export.Name == "other");
        Assert.DoesNotContain(plan.InternalExports, export => export.Name == "native_free");
        Assert.Equal(plan.InternalExports.Length, plan.InternalExports.DistinctBy(export => export.Name).Count());
    }

    // Each name the linked program drops must be one the runtime was asked to export: the raw link refuses a
    // selection that names a missing export.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AJavaScriptHostDropsOnlyExportsTheRuntimeLinkAsksFor(bool everyFeature)
    {
        var plan = new RuntimeLinkExportPlanBuilder().Build(new(
            ["initialize", "initialize", "startup_snapshot_begin", "allocate_finalizable", "random_seed", "handle_release"],
            [])
        {
            RuntimeFeatures = everyFeature ? [.. NetWasmRuntimeFeatureIds.All] : [],
            JavaScriptHost = true,
        });

        Assert.All(plan.InternalExports, export => Assert.Contains("--export=" + export.Name, plan.Arguments));
        Assert.Equal(plan.InternalExports.Length, plan.InternalExports.Distinct().Count());
        Assert.All(plan.InternalExports, export => Assert.Equal(0, export.Kind));
        var names = plan.InternalExports.Select(export => export.Name).ToHashSet();
        Assert.DoesNotContain("handle_release", names);
        Assert.Equal(everyFeature, names.Contains("startup_snapshot_begin"));
        Assert.Equal(everyFeature, names.Contains("allocate_finalizable"));
        Assert.Equal(everyFeature, names.Contains("random_seed"));
    }

    private static readonly string[] HostProjects =
        ["NetWasm.Hosting", "NetWasm.Hosting.Build", "NetWasm.Hosting.Generation"];

    // The kept list is what NetWasm's hosts call by name. A host that starts calling another runtime function
    // would otherwise find it missing only when a built program runs.
    [Fact]
    public void AJavaScriptHostKeepsExactlyTheRuntimeExportsTheHostsNameInSource()
    {
        var root = RepositoryRoot();
        var runtime = Directory.GetFiles(Path.Combine(root, "src", "NetWasm.Runtime"), "*.c", SearchOption.AllDirectories)
            .SelectMany(path => Regex.Matches(File.ReadAllText(path),
                "(?:export_name|NETWASM_EXPORT|NETWASM_FINALIZATION_EXPORT)\\(\"(\\w+)\"\\)"))
            .Select(match => match.Groups[1].Value)
            .ToHashSet();
        // The bundled hosts, and the writers that generate a program's host.
        var hosts = HostProjects
            .SelectMany(project => Directory.GetFiles(Path.Combine(root, "src", project), "*", SearchOption.AllDirectories))
            .Where(path => (path.EndsWith(".mjs", StringComparison.Ordinal) || path.EndsWith(".cs", StringComparison.Ordinal)) &&
                !Path.GetFileName(path).Contains(".test", StringComparison.Ordinal) &&
                !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .SelectMany(path => Regex.Matches(File.ReadAllText(path), @"\b(?:exports|functions)\??\.(\w+)"))
            .Select(match => match.Groups[1].Value)
            .Where(runtime.Contains)
            .ToHashSet();

        var plan = new RuntimeLinkExportPlanBuilder().Build(new([.. runtime], [])
        {
            RuntimeFeatures = [.. NetWasmRuntimeFeatureIds.All],
            JavaScriptHost = true,
        });

        Assert.Contains("handle_release", hosts);
        Assert.Equal(
            hosts.Order(StringComparer.Ordinal),
            runtime.Except(plan.InternalExports.Select(export => export.Name)).Order(StringComparer.Ordinal));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null &&
            !Directory.Exists(Path.Combine(directory.FullName, "src", "NetWasm.Runtime")))
        {
            directory = directory.Parent;
        }
        return directory?.FullName ?? throw new InvalidOperationException("This test requires the source checkout.");
    }

    // The state of value frames and handles is written only through these functions, so a link without them drops what
    // reads it.
    [Theory]
    [InlineData(RuntimeAbi.RuntimeHandleGet, NetWasmRuntimeFeatureIds.StrongHandles)]
    [InlineData(RuntimeAbi.RuntimeHandleNew, NetWasmRuntimeFeatureIds.StrongHandles)]
    [InlineData(RuntimeAbi.RuntimeFramesUnwind, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(RuntimeAbi.RuntimeValueFrameEnter, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(RuntimeAbi.RuntimeValueFrameEnterMapped, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(RuntimeAbi.RuntimeValueFrameLeave, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(RuntimeAbi.RuntimeValueFrameLeaveMapped, NetWasmRuntimeFeatureIds.ValueFrames)]
    public void ExportsValueFramesAndHandlesOnlyForAProgramThatUsesThem(string export, string feature)
    {
        var builder = new RuntimeLinkExportPlanBuilder();
        ImmutableArray<string> exports = ["initialize", export, "handle_release", "frame_marks_rewind"];

        var without = builder.Build(new(exports, []) { RuntimeFeatures = NetWasmRuntimeFeatureIds.All.Remove(feature) });
        var with = builder.Build(new(exports, []) { RuntimeFeatures = [feature] });

        Assert.DoesNotContain("--export=" + export, without.Arguments);
        Assert.Contains("--export=" + export, with.Arguments);
        // A host releases handles and every landing pad rewinds, whatever the program uses.
        Assert.All([without, with], plan =>
        {
            Assert.Contains("--export=handle_release", plan.Arguments);
            Assert.Contains("--export=frame_marks_rewind", plan.Arguments);
        });
    }

    [Fact]
    public void SelectsOptionalExportsFromCompilerRuntimeFeatures()
    {
        var builder = new RuntimeLinkExportPlanBuilder();
        var manifestExports = ImmutableArray.Create(
            "initialize",
            "ephemeron_handle_get_key",
            "ephemeron_handle_get_value",
            "ephemeron_handle_new",
            "ephemeron_handle_release",
            "ephemeron_handle_set_target_to_null",
            "ephemeron_handle_set_value",
            "allocate_finalizable",
            "finalizer_safepoint",
            "gc_wait_for_pending_finalizers",
            "initialize_finalization",
            "reregister_for_finalize",
            "suppress_finalize",
            "array_set_value",
            "object_clone",
            "random_seed",
            "allocate_uninitialized_value_array",
            "record_reference_write",
            "record_reference_writes",
            "gc_object_generation",
            "gc_collect_young",
            "extend_types",
            "type_shares_number",
            "stack_trace_rename_symbol");

        var ordinary = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = [],
        });
        Assert.DoesNotContain(ordinary.Arguments,
            argument => argument.Contains("record_reference", StringComparison.Ordinal));
        Assert.DoesNotContain("--export=gc_object_generation", ordinary.Arguments);
        Assert.DoesNotContain("--export=gc_collect_young", ordinary.Arguments);
        Assert.DoesNotContain("--export=extend_types", ordinary.Arguments);
        Assert.DoesNotContain("--export=type_shares_number", ordinary.Arguments);
        Assert.DoesNotContain("--export=stack_trace_rename_symbol", ordinary.Arguments);
        Assert.DoesNotContain(ordinary.Arguments,
            argument => argument.Contains("ephemeron_handle", StringComparison.Ordinal));
        Assert.DoesNotContain(ordinary.Arguments,
            argument => argument.Contains("command_exception", StringComparison.Ordinal));
        Assert.DoesNotContain(ordinary.Arguments,
            argument => argument.Contains("finaliz", StringComparison.Ordinal));
        Assert.DoesNotContain("--export=array_set_value", ordinary.Arguments);
        Assert.DoesNotContain("--export=object_clone", ordinary.Arguments);
        Assert.DoesNotContain("--export=random_seed", ordinary.Arguments);
        Assert.DoesNotContain("--export=allocate_uninitialized_value_array", ordinary.Arguments);

        var ephemerons = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = ["ephemeron-handles"],
        });
        Assert.Contains("--export=ephemeron_handle_new", ephemerons.Arguments);
        Assert.DoesNotContain(ephemerons.Arguments,
            argument => argument.Contains("command_exception", StringComparison.Ordinal));

        var diagnostics = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = ["structured-command-diagnostics"],
        });
        Assert.DoesNotContain(diagnostics.Arguments,
            argument => argument.Contains("ephemeron_handle", StringComparison.Ordinal));
        Assert.Contains("--export=command_exception_capture", diagnostics.Arguments);
        Assert.Contains("--export=command_exception_completion", diagnostics.Arguments);
        Assert.Contains("--export=command_exception_release", diagnostics.Arguments);
        Assert.Contains("--export=command_exception_write", diagnostics.Arguments);

        var finalization = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = ["finalization"],
        });
        Assert.Contains("--export=allocate_finalizable", finalization.Arguments);
        Assert.Contains("--export=finalizer_safepoint", finalization.Arguments);
        Assert.Contains("--export=gc_wait_for_pending_finalizers", finalization.Arguments);
        Assert.Contains("--export=initialize_finalization", finalization.Arguments);
        Assert.Contains("--export=reregister_for_finalize", finalization.Arguments);
        Assert.Contains("--export=suppress_finalize", finalization.Arguments);

        var boxedValues = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = ["array-set-value", "object-clone"],
        });
        Assert.Contains("--export=array_set_value", boxedValues.Arguments);
        Assert.Contains("--export=object_clone", boxedValues.Arguments);
        Assert.DoesNotContain(boxedValues.Arguments,
            argument => argument.Contains("finaliz", StringComparison.Ordinal));

        // MemberwiseClone's runtime copy and the hash seed, and the seed's wasi:random import,
        // only where the program clones or seeds a hash.
        var cloneAndSeed = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = ["object-clone", "random-seed"],
        });
        Assert.Contains("--export=object_clone", cloneAndSeed.Arguments);
        Assert.Contains("--export=random_seed", cloneAndSeed.Arguments);
        Assert.DoesNotContain("--export=array_set_value", cloneAndSeed.Arguments);
        Assert.DoesNotContain("--export=allocate_uninitialized_value_array", cloneAndSeed.Arguments);

        // GC.AllocateUninitializedArray's allocation only where the program calls it.
        var uninitialized = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = ["uninitialized-arrays"],
        });
        Assert.Contains("--export=allocate_uninitialized_value_array", uninitialized.Arguments);
        Assert.DoesNotContain("--export=random_seed", uninitialized.Arguments);

        // The write barrier of a collector with generations only where the program was compiled for one.
        var recording = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = ["reference-write-barrier"],
        });
        Assert.Contains("--export=record_reference_write", recording.Arguments);
        Assert.Contains("--export=record_reference_writes", recording.Arguments);
        Assert.DoesNotContain("--export=random_seed", recording.Arguments);
        Assert.DoesNotContain(uninitialized.Arguments,
            argument => argument.Contains("record_reference", StringComparison.Ordinal));

        // GC.GetGeneration's runtime function only where the program asks an object's generation.
        var generation = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = ["object-generation"],
        });
        Assert.Contains("--export=gc_object_generation", generation.Arguments);
        Assert.DoesNotContain(generation.Arguments,
            argument => argument.Contains("record_reference", StringComparison.Ordinal));
        Assert.DoesNotContain("--export=gc_collect_young", generation.Arguments);

        // GC.Collect(0)'s runtime function only where a program for a collector with generations collects young.
        var young = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = ["young-collection"],
        });
        Assert.Contains("--export=gc_collect_young", young.Arguments);
        Assert.DoesNotContain("--export=gc_object_generation", young.Arguments);

        // What an edit of the running program tells the runtime only in a hot-reload build, and names only with stack traces.
        var types = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = ["type-extension"],
        });
        Assert.Contains("--export=extend_types", types.Arguments);
        Assert.Contains("--export=type_shares_number", types.Arguments);
        Assert.DoesNotContain("--export=stack_trace_rename_symbol", types.Arguments);
        var names = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = ["stack-trace-renaming"],
        });
        Assert.Contains("--export=stack_trace_rename_symbol", names.Arguments);
        Assert.DoesNotContain("--export=extend_types", names.Arguments);
        Assert.DoesNotContain("--export=type_shares_number", names.Arguments);

        // Every feature, as the runtime pack's complete runtime lists them.
        var everything = builder.Build(new(manifestExports, [])
        {
            RuntimeFeatures = [.. NetWasmRuntimeFeatureIds.All],
        });
        Assert.Contains("--export=gc_object_generation", everything.Arguments);
        Assert.Contains("--export=gc_collect_young", everything.Arguments);
        Assert.Contains("--export=extend_types", everything.Arguments);
        Assert.Contains("--export=type_shares_number", everything.Arguments);
        Assert.Contains("--export=stack_trace_rename_symbol", everything.Arguments);
        Assert.Contains("--export=record_reference_write", everything.Arguments);
        Assert.Contains("--export=record_reference_writes", everything.Arguments);
        Assert.Contains("--export=ephemeron_handle_new", everything.Arguments);
        Assert.Contains("--export=command_exception_capture", everything.Arguments);
        Assert.Contains("--export=allocate_finalizable", everything.Arguments);
        Assert.Contains("--export=array_set_value", everything.Arguments);
        Assert.Contains("--export=object_clone", everything.Arguments);
        Assert.Contains("--export=random_seed", everything.Arguments);
        Assert.Contains("--export=allocate_uninitialized_value_array", everything.Arguments);
    }

    [Fact]
    public void CallbackOnlyPlanRootsGetterAndMarksItForRemoval()
    {
        var support = RuntimePackTestData.CallbackSupport();

        var plan = new RuntimeLinkExportPlanBuilder().Build(new(["initialize"], [])
        {
            NativeCallbackSupport = support,
        });

        Assert.Contains("--export=__netwasm_callback_address_0", plan.Arguments);
        Assert.Contains(new RuntimeLinkExport("__netwasm_callback_address_0", 0),
            plan.InternalExports);
        Assert.Contains(new RuntimeLinkExport("__global_base", 3),
            plan.InternalExports);
    }

    [Fact]
    public void RejectsInvalidOrContradictoryFacts()
    {
        var builder = new RuntimeLinkExportPlanBuilder();
        Assert.Throws<ArgumentNullException>(() => builder.Build(null!));
        foreach (var request in new RuntimeLinkExportPlanRequest[]
        {
            new(default, []), new([], default), new([null!], []), new(["\n"], []),
            new([], [null!]), new([], [Binding("native") with { Import = null! }]),
            new([], [Binding("")]), new([], [Binding("__heap_base")]),
            new([], []) { SystemExports = default }, new([], []) { SystemExports = [null!] },
            new([], []) { SystemExports = ["\n"] }, new(["initialize"], []) { SystemExports = ["initialize"] },
            new([], []) { SystemExports = ["memory"] },
            new([], [Binding("native")]) { SystemExports = ["__heap_base"] },
        }) Assert.ThrowsAny<InvalidOperationException>(() => builder.Build(request));
        // A C library function named like a public runtime export is the program's to rename, so it is deliberate.
        Assert.Throws<InvalidTaskInputException>(() =>
            builder.Build(new RuntimeLinkExportPlanRequest([], []) { SystemExports = ["memory"] }));
    }

    // The C library functions a program imports are exported for it alone, in name order, and removed again from the
    // linked program.
    [Fact]
    public void ExportsTheCLibraryFunctionsTheProgramImportsAsInternalExports()
    {
        var plan = new RuntimeLinkExportPlanBuilder().Build(new(["initialize"], [])
        {
            RuntimeFeatures = [],
            SystemExports = ["log10", "cbrt", "log10"],
        });

        Assert.Equal(["--export=initialize", "--export=cbrt", "--export=log10"],
            plan.Arguments.Skip(plan.Arguments.IndexOf("--export=initialize")).ToArray());
        Assert.Equal([new RuntimeLinkExport("cbrt", 0), new("log10", 0)], plan.InternalExports.ToArray());
    }

    [Fact]
    public void ExportsCLibraryFunctionsBesideNativeBindingsOnce()
    {
        var plan = new RuntimeLinkExportPlanBuilder().Build(new([], [Binding("native"), Binding("sin")])
        {
            SystemExports = ["sin", "cbrt"],
        });

        Assert.Single(plan.Arguments, argument => argument == "--export=sin");
        Assert.Contains("--export=cbrt", plan.Arguments);
        Assert.Equal([new("__global_base", 3), new("__data_end", 3), new("__stack_low", 3), new("__stack_high", 3),
            new("__heap_base", 3), new("native", 0), new("sin", 0), new RuntimeLinkExport("cbrt", 0)],
            plan.InternalExports.ToArray());
    }

    [Fact]
    public void RejectsACallbackGetterThatCollidesWithACLibraryFunction() =>
        Assert.Throws<InvalidOperationException>(() => new RuntimeLinkExportPlanBuilder().Build(new([], [])
        {
            NativeCallbackSupport = RuntimePackTestData.CallbackSupport() with { TemporaryRuntimeExports = ["cbrt"] },
            SystemExports = ["cbrt"],
        }));

    [Fact]
    public void RejectsCallbackGetterCollisionsBeforeBuildingArguments()
    {
        var builder = new RuntimeLinkExportPlanBuilder();
        var support = RuntimePackTestData.CallbackSupport();

        Assert.Throws<InvalidOperationException>(() => builder.Build(
            new(["initialize"], [])
            {
                NativeCallbackSupport = support with
                {
                    TemporaryRuntimeExports = ["initialize"],
                },
            }));
        Assert.Throws<InvalidOperationException>(() => builder.Build(
            new([], [Binding("native")])
            {
                NativeCallbackSupport = support with
                {
                    TemporaryRuntimeExports = ["native"],
                },
            }));
    }

    private static RuntimeNativeBinding Binding(string name) =>
        new(new("mule", name, ImmutableArray<RuntimeNativeValueType>.Empty, null), new("mule", "wasm32", "/native.a", new string('a', 64)));
}
