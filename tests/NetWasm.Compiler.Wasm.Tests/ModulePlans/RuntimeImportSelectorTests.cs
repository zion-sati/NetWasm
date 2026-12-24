// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.ModulePlans.ModulePlanFixtures;

namespace NetWasm.Compiler.Wasm.Tests.ModulePlans;

public sealed class RuntimeImportSelectorTests
{
    private static readonly FinalizationPlan NoFinalization = new(ImmutableHashSet<int>.Empty, false);

    // Each group of runtime functions is imported for any of the intrinsics that need it, and for no other's.
    [Theory]
    [InlineData(RuntimeIntrinsic.EphemeronHandleCreate, "IncludeEphemeronHandles")]
    [InlineData(RuntimeIntrinsic.EphemeronHandleGetKey, "IncludeEphemeronHandles")]
    [InlineData(RuntimeIntrinsic.EphemeronHandleGetValue, "IncludeEphemeronHandles")]
    [InlineData(RuntimeIntrinsic.EphemeronHandleSetTargetToNull, "IncludeEphemeronHandles")]
    [InlineData(RuntimeIntrinsic.EphemeronHandleSetValue, "IncludeEphemeronHandles")]
    [InlineData(RuntimeIntrinsic.EphemeronHandleRelease, "IncludeEphemeronHandles")]
    [InlineData(RuntimeIntrinsic.WeakHandleCreate, "IncludeWeakHandles")]
    [InlineData(RuntimeIntrinsic.WeakHandleGet, "IncludeWeakHandles")]
    [InlineData(RuntimeIntrinsic.WeakHandleSet, "IncludeWeakHandles")]
    [InlineData(RuntimeIntrinsic.WeakHandleRelease, "IncludeWeakHandles")]
    [InlineData(RuntimeIntrinsic.RandomSeed, "IncludeRandomSeed")]
    [InlineData(RuntimeIntrinsic.ArraySetValue, "IncludeArraySetValue")]
    [InlineData(RuntimeIntrinsic.ObjectClone, "IncludeObjectClone")]
    [InlineData(RuntimeIntrinsic.AllocateUninitializedArray, "IncludeUninitializedArrays")]
    [InlineData(RuntimeIntrinsic.GcObjectGeneration, "IncludeObjectGeneration")]
    [InlineData(RuntimeIntrinsic.GcCollectWhenIdle, "IncludeEventLoopCollection")]
    [InlineData(RuntimeIntrinsic.GcCollectWhenQuiet, "IncludeEventLoopCollection")]
    [InlineData(RuntimeIntrinsic.GcCollectYoung, "IncludeYoungCollection")]
    [InlineData(RuntimeIntrinsic.ReportDispatchMiss, "IncludeDispatchMissReport")]
    [InlineData(RuntimeIntrinsic.StringLength, null)]
    public void AnIntrinsicImportsWhatItCalls(RuntimeIntrinsic intrinsic, string? import)
    {
        var request = Quiet();
        var without = Imports(Select(request));

        Assert.Equal([], without);
        Assert.Equal(import is null ? [] : [import], Imports(Select(request, NoFinalization, intrinsic)));
    }

    [Fact]
    public void TheRequestSelectsTheRest()
    {
        Assert.Equal(["IncludeStackTrace"], Imports(Select(Quiet() with { EmitStackTrace = true })));
        Assert.Equal(["IncludeStartupSnapshot"], Imports(Select(Quiet() with { SnapshotStartup = true })));
        Assert.Equal(["IncludeReferenceWriteBarrier"], Imports(Select(Quiet() with { ReferenceWriteBarrier = true })));
        Assert.Equal(["IncludeSharedArrays"], Imports(Select(Quiet() with { SharedArrays = new([], Instance(0x06000050)) })));
        Assert.Equal(["IncludeFinalization"], Imports(Select(Quiet(), new(ImmutableHashSet.Create(3), false))));
        Assert.Equal(WasmModuleProfile.ComponentCoreModule, Select(Quiet()).ModuleProfile);
    }

    // A boundary that can end in an unhandled exception reports it: a callback, or an export JavaScript calls.
    [Theory]
    [InlineData("nothing", false)]
    [InlineData("host callback", true)]
    [InlineData("native callback", true)]
    [InlineData("component export", false)]
    [InlineData("JavaScript export", true)]
    [InlineData("core application export", true)]
    [InlineData("core application", false)]
    [InlineData("structured diagnostics without a process", false)]
    [InlineData("process with structured diagnostics", true)]
    public void ABoundaryThatReportsImportsTheReporterAndTheRaise(string boundary, bool reports)
    {
        var exports = ImmutableDictionary<string, EntityKey>.Empty.Add("run", EntryKey);
        var request = boundary switch
        {
            "host callback" => Quiet() with { HostCallbacks = [new(EntryKey, 0, Instance(0x06000050))] },
            "native callback" => Quiet() with
            {
                NativeCallbacks = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add("callback", Instance(0x06000050)),
            },
            "component export" => Quiet() with { RequestedExports = exports },
            "JavaScript export" => Quiet() with { RequestedExports = exports, UseJavaScriptExportBoundary = true },
            "core application export" => Quiet() with { RequestedExports = exports, ModuleProfile = WasmModuleProfile.CoreApplication },
            "core application" => Quiet() with { ModuleProfile = WasmModuleProfile.CoreApplication },
            "structured diagnostics without a process" => Quiet() with { StructuredDiagnostics = true },
            "process with structured diagnostics" => Quiet() with
            {
                StructuredDiagnostics = true,
                EntryPointProfile = WasmEntryPointProfile.Process,
            },
            _ => Quiet(),
        };

        Assert.Equal(reports ? ["IncludeTerminalExceptionReporter", "IncludeTerminalExceptionRaise"] : [], Imports(Select(request)));
    }

    [Fact]
    public void AProcessWithoutAReporterHintsAtItsUnhandledException() =>
        Assert.Equal(["IncludeUnhandledExceptionHint"], Imports(Select(Quiet() with { EntryPointProfile = WasmEntryPointProfile.Process })));

    [Fact]
    public void AModuleThatChecksItsAccessesImportsTheCheck() =>
        Assert.Equal(["IncludeCheckedAccess"], Imports(Select(Quiet() with { CheckAccesses = true })));

    // Only an async export's failure is captured, for its promise.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAsyncExportCapturesItsException(bool exported)
    {
        var instance = Instance(0x06000050);
        var selection = Select(Quiet() with
        {
            RequestedExports = ImmutableDictionary<string, EntityKey>.Empty.Add("run", exported ? EntryKey : ConstructorKey),
            JavaScriptAsyncBindings = ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding>.Empty.Add(
                EntryKey, new(EntryKey, new(JavaScriptAsyncReturnKind.Task, null), Owner, instance, instance, instance)),
        });

        Assert.Equal(exported, selection.IncludeExceptionCapture);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var selector = new RuntimeImportSelector();
        Assert.Throws<ArgumentNullException>(() => selector.Select(null!, NoFinalization, ImmutableHashSet<RuntimeIntrinsic>.Empty));
        Assert.Throws<ArgumentNullException>(() => selector.Select(Request(), null!, ImmutableHashSet<RuntimeIntrinsic>.Empty));
        Assert.Throws<ArgumentNullException>(() => selector.Select(Request(), NoFinalization, null!));
    }

    // A component without an entry point, which needs none of the optional imports.
    private static WasmEmissionRequest Quiet() => Request() with
    {
        ModuleProfile = WasmModuleProfile.ComponentCoreModule,
        EntryPointProfile = WasmEntryPointProfile.Internal,
    };

    private static RuntimeImportSelection Select(
        WasmEmissionRequest request, FinalizationPlan? finalization = null, params RuntimeIntrinsic[] called) =>
        new RuntimeImportSelector().Select(request, finalization ?? NoFinalization, called.ToImmutableHashSet());

    // The names of the selection's flags that are set.
    private static string[] Imports(RuntimeImportSelection selection) =>
    [
        .. typeof(RuntimeImportSelection).GetProperties()
            .Where(property => property.PropertyType == typeof(bool) && (bool)property.GetValue(selection)!)
            .Select(static property => property.Name),
    ];
}
