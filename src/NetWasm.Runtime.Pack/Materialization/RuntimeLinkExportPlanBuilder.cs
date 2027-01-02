// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Runtime.Pack.Materialization;

internal sealed class RuntimeLinkExportPlanBuilder : IRuntimeLinkExportPlanBuilder
{
    private const string ArraySetValueFeature = "array-set-value";
    private const string DispatchMissReportFeature = "dispatch-miss-report";
    private const string UnhandledExceptionReportFeature = "unhandled-exception-report";
    private const string UnobservedTaskReportFeature = "unobserved-task-report";
    private const string ObjectCloneFeature = "object-clone";
    private const string ObjectGenerationFeature = "object-generation";
    private const string ValueFramesFeature = "value-frames";
    private const string YoungCollectionFeature = "young-collection";
    private const string RandomSeedFeature = "random-seed";
    private const string ReferenceWriteBarrierFeature = "reference-write-barrier";
    private const string SharedArraysFeature = "shared-arrays";
    private const string StackTraceFeature = "stack-trace";
    private const string StackTraceRenamingFeature = "stack-trace-renaming";
    private const string StartupSnapshotFeature = "startup-snapshot";
    private const string StrongHandlesFeature = "strong-handles";
    private const string TypeExtensionFeature = "type-extension";
    private const string UninitializedArraysFeature = "uninitialized-arrays";
    private const string EphemeronHandlesFeature = "ephemeron-handles";
    private const string FinalizationFeature = "finalization";
    private const string StructuredCommandDiagnosticsFeature =
        "structured-command-diagnostics";
    private static readonly ImmutableArray<string> EphemeronExports =
    [
        "ephemeron_handle_get_key",
        "ephemeron_handle_get_value",
        "ephemeron_handle_new",
        "ephemeron_handle_release",
        "ephemeron_handle_set_target_to_null",
        "ephemeron_handle_set_value",
    ];
    private const string FinalizersRun = "collector_invoke_finalizers";
    // Exported by the runtime only to carry the policy's inline intent, so no linked program keeps them.
    private static readonly ImmutableArray<string> InlineIntentExports =
        [FinalizersRun, "root_frame_enter_slow", "root_frame_leave_slow"];
    private static readonly ImmutableArray<string> FinalizationExports =
    [
        "allocate_finalizable",
        FinalizersRun,
        "finalizer_safepoint",
        "finalizers_waiting",
        "gc_wait_for_pending_finalizers",
        "initialize_finalization",
        "reregister_for_finalize",
        "suppress_finalize",
    ];
    private static readonly ImmutableArray<string> StackTraceExports =
    [
        "stack_trace_frame_enter",
        "stack_trace_frame_leave",
        "stack_trace_frame_location",
        "stack_trace_initialize",
        "stack_trace_register_symbol",
    ];
    // handle_release stays for every program: a host calls it, and it does nothing where no handle was made.
    private static readonly ImmutableArray<string> StrongHandleExports = ["handle_get", "handle_new"];
    private static readonly ImmutableArray<string> ValueFrameExports =
    [
        "frames_unwind",
        "value_frame_enter",
        "value_frame_enter_mapped",
        "value_frame_leave",
        "value_frame_leave_mapped",
    ];
    // The functions of each feature, which the runtime exports only for a program that lists it: while one is exported,
    // the link has to keep what it does for a program that never calls it.
    private static readonly ImmutableArray<(string Feature, ImmutableArray<string> Names)> FeatureExports =
    [
        (EphemeronHandlesFeature, EphemeronExports),
        (FinalizationFeature, FinalizationExports),
        (ArraySetValueFeature, ["array_set_value"]),
        (ObjectCloneFeature, ["object_clone"]),
        (RandomSeedFeature, ["random_seed"]),
        (UninitializedArraysFeature, ["allocate_uninitialized_value_array"]),
        (ObjectGenerationFeature, ["gc_object_generation"]),
        (YoungCollectionFeature, ["gc_collect_young"]),
        // Only a program compiled for a collector with generations records its stores of references.
        (ReferenceWriteBarrierFeature, ["record_reference_write", "record_reference_writes"]),
        // Only a program that allocates shared arrays casts, copies and stores them.
        (SharedArraysFeature, ["register_shared_arrays", "is_assignable_shared", "array_copy_shared", "array_set_value_shared"]),
        // Only a program built with a startup snapshot begins and resumes one.
        (StartupSnapshotFeature, ["startup_snapshot_begin", "startup_snapshot_resume", "startup_snapshot_waiting"]),
        // Only a program that records stack traces turns the recorder on.
        (StackTraceFeature, StackTraceExports),
        // A program without a handle or a value frame needs neither the collector's nor the unwinder's handling of them.
        (StrongHandlesFeature, StrongHandleExports),
        (ValueFramesFeature, ValueFrameExports),
        // Only a hot-reload build is told of an edit's types and of the names it gives, and asks which number an enum is of.
        (TypeExtensionFeature, ["extend_types", "type_shares_number"]),
        (StackTraceRenamingFeature, ["stack_trace_rename_symbol"]),
        // The optimizer removes a report nothing calls, but not its text: only the linker leaves both out.
        (DispatchMissReportFeature, ["report_dispatch_miss"]),
        (UnhandledExceptionReportFeature, ["report_unhandled_exception"]),
        (UnobservedTaskReportFeature, ["report_unobserved_task_exception"]),
    ];
    private static readonly ImmutableArray<string> StructuredCommandDiagnosticsExports =
    [
        "command_exception_capture",
        "command_exception_completion",
        "command_exception_release",
        "command_exception_write",
    ];
    private static readonly ImmutableArray<string> RequiredRuntimeExports =
        ["emscripten_stack_get_current", "_emscripten_stack_restore"];
    private static readonly ImmutableArray<string> OptionalRuntimeExports =
        ["__start_em_asm", "__stop_em_asm", "__start_em_lib_deps", "__stop_em_lib_deps", "__start_em_js", "__stop_em_js"];
    // The runtime functions NetWasm's JavaScript host calls by name (NetWasm.Hosting/JavaScript), of which
    // docs/cli-build-deployment.md documents the two collections for any host. An export is a root for the optimizer,
    // so every other one would keep its code in a program that never calls it.
    private static readonly ImmutableArray<string> JavaScriptHostExports =
    [
        "collect_when_idle",
        "collect_when_quiet",
        "exception_clear_active",
        "exception_get_active",
        "exception_get_active_type_id",
        "handle_release",
        "native_alloc",
        "native_free",
    ];
    private static readonly ImmutableArray<RuntimeLinkExport> InspectionExports =
        [new("__global_base", 3), new("__data_end", 3), new("__stack_low", 3), new("__stack_high", 3), new("__heap_base", 3)];

    public RuntimeLinkExportPlan Build(RuntimeLinkExportPlanRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.PublicExports.IsDefault || request.NativeBindings.IsDefault || request.SystemExports.IsDefault ||
            request.PublicExports.Any(InvalidName) || request.SystemExports.Any(InvalidName) ||
            request.NativeBindings.Any(binding => binding?.Import is null || InvalidName(binding.Import.EntryPoint)) ||
            request.NativeCallbackSupport is { } callbackSupport &&
            (callbackSupport.TemporaryRuntimeExports.IsDefault ||
             callbackSupport.TemporaryRuntimeExports.Any(InvalidName)))
            throw new InvalidOperationException("The runtime export plan inputs are invalid.");
        var publicExports = SelectPublicExports(request);
        var required = RequiredRuntimeExports.AddRange(publicExports);
        var arguments = RequiredRuntimeExports.Select(name => "--export=" + name)
            .Concat(OptionalRuntimeExports.Select(name => "--export-if-defined=" + name))
            .Concat(publicExports.Select(name => "--export=" + name)).ToImmutableArray();
        var publicNames = required.Concat(OptionalRuntimeExports).Append("memory").Append("__indirect_function_table")
            .ToHashSet(StringComparer.Ordinal);
        if (request.SystemExports.Any(publicNames.Contains))
            throw new InvalidTaskInputException("A C library function collides with a public runtime export.");
        // The C library functions the program imports. The runtime links the C library, so it exports them for this
        // program only, and they are internal: the linked program drops the exports again.
        var systemExports = request.SystemExports.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select(name => new RuntimeLinkExport(name, 0)).ToImmutableArray();
        // The runtime still exports these for the program to import; the linked program drops them.
        var dropped = required
            .Where(name => request.JavaScriptHost ? !JavaScriptHostExports.Contains(name) : InlineIntentExports.Contains(name))
            .Distinct(StringComparer.Ordinal).Select(name => new RuntimeLinkExport(name, 0)).ToImmutableArray();
        if (request.NativeBindings.IsEmpty && request.NativeCallbackSupport is null)
            return new(arguments.AddRange(systemExports.Select(export => "--export=" + export.Name)),
                systemExports.AddRange(dropped));
        var callbackExports = request.NativeCallbackSupport?.TemporaryRuntimeExports ?? [];
        if (callbackExports.Any(publicNames.Contains))
            throw new InvalidOperationException("A native callback getter collides with a public runtime export.");
        var existing = InspectionExports
            .AddRange(request.NativeBindings.Select(binding =>
                new RuntimeLinkExport(binding.Import.EntryPoint, 0)))
            .AddRange(systemExports);
        if (callbackExports.Any(name => existing.Any(export => export.Name == name)))
            throw new InvalidOperationException("A native callback getter collides with another runtime export.");
        var added = existing
            .AddRange(callbackExports.Select(name => new RuntimeLinkExport(name, 0)))
            .Distinct().ToImmutableArray();
        if (added.GroupBy(export => export.Name, StringComparer.Ordinal)
            .Any(group => group.Select(export => export.Kind).Distinct().Count() != 1))
            throw new InvalidOperationException("The runtime export plan contains conflicting native export kinds.");
        return new(arguments.AddRange(added.Select(export => "--export=" + export.Name)),
            added.Where(export => !publicNames.Contains(export.Name)).Concat(dropped).ToImmutableArray());
    }

    private static ImmutableArray<string> SelectPublicExports(
        RuntimeLinkExportPlanRequest request)
    {
        var left = FeatureExports.Where(exported => !request.RuntimeFeatures.Contains(exported.Feature))
            .SelectMany(static exported => exported.Names).ToHashSet(StringComparer.Ordinal);
        ImmutableArray<string> exports = [.. request.PublicExports.Where(name => !left.Contains(name))];
        return request.RuntimeFeatures.Contains(StructuredCommandDiagnosticsFeature)
            ? exports.AddRange(StructuredCommandDiagnosticsExports.Where(name => !exports.Contains(name)))
            : exports;
    }

    private static bool InvalidName(string? name) =>
        string.IsNullOrWhiteSpace(name) || name.IndexOfAny(['\0', '\r', '\n']) >= 0;
}
