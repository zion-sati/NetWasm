// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class RuntimeImportCatalogTests
{
    [Fact]
    public void CatalogOwnsEveryRuntimeImportInStableAbiOrder()
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var expectedNames = new[]
        {
            RuntimeAbi.RuntimeInitialize,
            RuntimeAbi.RuntimeAllocate,
            RuntimeAbi.RuntimeCollect,
            RuntimeAbi.RuntimeRegisterTypes,
            RuntimeAbi.RuntimeRegisterStaticRoots,
            RuntimeAbi.RuntimeRootFrameEnter,
            RuntimeAbi.RuntimeRootFrameLeave,
            RuntimeAbi.RuntimeValueFrameEnter,
            RuntimeAbi.RuntimeValueFrameEnterMapped,
            RuntimeAbi.RuntimeValueFrameLeave,
            RuntimeAbi.RuntimeValueFrameLeaveMapped,
            RuntimeAbi.RuntimeBeginThrow,
            RuntimeAbi.RuntimeBeginRethrow,
            RuntimeAbi.RuntimeAllocateReferenceArray,
            RuntimeAbi.RuntimeAllocateString,
            RuntimeAbi.RuntimeIsAssignable,
            RuntimeAbi.RuntimeEndCatch,
            RuntimeAbi.RuntimeExceptionFrameEnter,
            RuntimeAbi.RuntimeExceptionFrameLeave,
            RuntimeAbi.RuntimeExceptionFrameUnwind,
            RuntimeAbi.RuntimeExceptionFrameTargetClause,
            RuntimeAbi.RuntimeTypeBaseId,
            RuntimeAbi.RuntimeAllocateValueArray,
            RuntimeAbi.RuntimeAllocateRectangularArray,
            RuntimeAbi.RuntimeAllocateBoundedRectangularArray,
            RuntimeAbi.RuntimeArrayRank,
            RuntimeAbi.RuntimeArrayGetLength,
            RuntimeAbi.RuntimeArrayGetLowerBound,
            RuntimeAbi.RuntimeArrayGetValue,
            RuntimeAbi.RuntimeArrayCopy,
            RuntimeAbi.RuntimeArrayClear,
            RuntimeAbi.RuntimeArrayClone,
            RuntimeAbi.RuntimeExceptionFrameSetEnvironment,
            RuntimeAbi.RuntimeGetTypeObject,
            RuntimeAbi.RuntimeHandleNew,
            RuntimeAbi.RuntimeHandleGet,
            RuntimeAbi.RuntimeHandleRelease,
            RuntimeAbi.RuntimeWeakHandleCreate,
            RuntimeAbi.RuntimeWeakHandleGet,
            RuntimeAbi.RuntimeWeakHandleSet,
            RuntimeAbi.RuntimeWeakHandleRelease,
            RuntimeAbi.RuntimeGcHandleCreate,
            RuntimeAbi.RuntimeGcHandleGet,
            RuntimeAbi.RuntimeGcHandleAddress,
            RuntimeAbi.RuntimeGcHandleSet,
            RuntimeAbi.RuntimeGcHandleRelease,
            RuntimeAbi.RuntimeGcGetMetric,
            RuntimeAbi.RuntimeGcMetricIsSupported,
            RuntimeAbi.RuntimeObjectIdentityHash,
            RuntimeAbi.RuntimeBoxedValueClone,
            RuntimeAbi.RuntimeHelpersEquals,
            RuntimeAbi.RuntimeNativeAlloc,
            RuntimeAbi.RuntimeNativeRealloc,
            RuntimeAbi.RuntimeNativeFree,
            RuntimeAbi.RuntimeNativeAlignedAlloc,
            RuntimeAbi.RuntimeNativeAlignedRealloc,
            RuntimeAbi.RuntimeNativeAlignedFree,
            RuntimeAbi.RuntimeComponentReallocate,
            RuntimeAbi.RuntimeComponentFree,
            RuntimeAbi.RuntimeReportTerminalException,
            RuntimeAbi.RuntimeRaiseTerminalException,
            RuntimeAbi.RuntimeStackTraceFrameEnter,
            RuntimeAbi.RuntimeStackTraceFrameLocation,
            RuntimeAbi.RuntimeStackTraceFrameLeave,
            RuntimeAbi.RuntimeStackTraceInitialize,
            RuntimeAbi.RuntimeStackTraceRegisterSymbol,
            RuntimeAbi.RuntimeCaptureManagedException,
            RuntimeAbi.RuntimeEphemeronHandleCreate,
            RuntimeAbi.RuntimeEphemeronHandleGetKey,
            RuntimeAbi.RuntimeEphemeronHandleGetValue,
            RuntimeAbi.RuntimeEphemeronHandleSetTargetToNull,
            RuntimeAbi.RuntimeEphemeronHandleSetValue,
            RuntimeAbi.RuntimeEphemeronHandleRelease,
            RuntimeAbi.RuntimeSuppressFinalize,
            RuntimeAbi.RuntimeReRegisterForFinalize,
            RuntimeAbi.RuntimeFinalizerSafepoint,
            RuntimeAbi.RuntimeGcWaitForPendingFinalizers,
            RuntimeAbi.RuntimeInitializeFinalization,
            RuntimeAbi.RuntimeAllocateFinalizable,
            RuntimeAbi.RuntimeRandomSeed,
            RuntimeAbi.RuntimeRegisterTypeObjects,
            RuntimeAbi.RuntimeTypeObjectCache,
            RuntimeAbi.RuntimeObjectContainsReferences,
            RuntimeAbi.RuntimeArraySetValue,
            RuntimeAbi.RuntimeReportUnhandledException,
            RuntimeAbi.RuntimeObjectClone,
            RuntimeAbi.RuntimeAllocateObject,
            RuntimeAbi.RuntimeAllocationRun,
            RuntimeAbi.RuntimeAllocationSlot,
            RuntimeAbi.RuntimeAllocationRunsEnabled,
            RuntimeAbi.RuntimeAllocateObjectFallback,
            RuntimeAbi.RuntimeAllocateStringFromRun,
            RuntimeAbi.RuntimeAllocateStringFallback,
            RuntimeAbi.RuntimeTypeIsAssignable,
            RuntimeAbi.RuntimeAllocateUninitializedValueArray,
            RuntimeAbi.RuntimeFrameMarkRoot,
            RuntimeAbi.RuntimeFrameMarkValueCursor,
            RuntimeAbi.RuntimeFrameMarkStackTrace,
            RuntimeAbi.RuntimeFrameMarksRewind,
            RuntimeAbi.RuntimeFramesUnwind,
            RuntimeAbi.RuntimeExceptionCellEnter,
            RuntimeAbi.RuntimeExceptionCellLeave,
            RuntimeAbi.RuntimeExceptionFilterFramesLive,
            RuntimeAbi.RuntimeExceptionCatchSelect,
            RuntimeAbi.RuntimeRecordReferenceWrite,
            RuntimeAbi.RuntimeRecordReferenceWrites,
            RuntimeAbi.RuntimeGcObjectGeneration,
            RuntimeAbi.RuntimeCollectWhenIdle,
            RuntimeAbi.RuntimeCollectWhenQuiet,
            RuntimeAbi.RuntimeGcCollectYoung,
            RuntimeAbi.RuntimeRegisterSharedArrays,
            RuntimeAbi.RuntimeIsAssignableShared,
            RuntimeAbi.RuntimeArrayCopyShared,
            RuntimeAbi.RuntimeArraySetValueShared,
            RuntimeAbi.RuntimeReportDispatchMiss,
            RuntimeAbi.RuntimeStartupSnapshotBegin,
            RuntimeAbi.RuntimeStartupSnapshotResume,
            RuntimeAbi.RuntimeCheckedAccess,
            RuntimeAbi.RuntimeStackTraceRenameSymbol,
            RuntimeAbi.RuntimeExtendTypes,
            RuntimeAbi.RuntimeIsInitialized,
            RuntimeAbi.RuntimeStartupSnapshotWaiting,
            RuntimeAbi.RuntimeFinalizersWaiting,
            RuntimeAbi.RuntimeTypeSharesNumber,
            RuntimeAbi.RuntimeReportUnobservedTaskException,
        };

        Assert.Equal(expectedNames, catalog.Imports.Select(import => import.Name));
        foreach (var symbol in Enum.GetValues<RuntimeImportSymbol>())
        {
            Assert.Equal((int)symbol, catalog.Resolve(symbol));
        }
    }

    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void EphemeronImportsAreIncludedOnlyWhenSelected(WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(
            profile,
            IncludeTerminalExceptionReporter: false);
        var enabled = disabled with { IncludeEphemeronHandles = true };

        Assert.DoesNotContain(
            catalog.Resolve(disabled),
            import => import.Name == RuntimeAbi.RuntimeEphemeronHandleCreate);
        Assert.Throws<InvalidOperationException>(() =>
            catalog.Resolve(RuntimeImportSymbol.EphemeronHandleCreate, disabled));
        var imports = catalog.Resolve(enabled);
        Assert.Equal(
            RuntimeAbi.RuntimeEphemeronHandleCreate,
            imports[catalog.Resolve(RuntimeImportSymbol.EphemeronHandleCreate, enabled)].Name);
        Assert.Equal(
            RuntimeAbi.RuntimeEphemeronHandleRelease,
            imports[catalog.Resolve(RuntimeImportSymbol.EphemeronHandleRelease, enabled)].Name);
    }

    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void FinalizationImportsAreIncludedOnlyWhenSelected(
        WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(
            profile,
            IncludeTerminalExceptionReporter: false);
        var enabled = disabled with { IncludeFinalization = true };
        var finalizationNames = new[]
        {
            RuntimeAbi.RuntimeInitializeFinalization,
            RuntimeAbi.RuntimeAllocateFinalizable,
            RuntimeAbi.RuntimeSuppressFinalize,
            RuntimeAbi.RuntimeReRegisterForFinalize,
            RuntimeAbi.RuntimeFinalizerSafepoint,
            RuntimeAbi.RuntimeGcWaitForPendingFinalizers,
        };

        Assert.DoesNotContain(
            catalog.Resolve(disabled),
            import => finalizationNames.Contains(import.Name));
        Assert.Throws<InvalidOperationException>(() => catalog.Resolve(
            RuntimeImportSymbol.AllocateFinalizable,
            disabled));
        var imports = catalog.Resolve(enabled);
        Assert.All(
            finalizationNames,
            name => Assert.Contains(imports, import => import.Name == name));
        Assert.Equal(
            RuntimeAbi.RuntimeAllocateFinalizable,
            imports[catalog.Resolve(
                RuntimeImportSymbol.AllocateFinalizable,
                enabled)].Name);
    }

    // Only the checked mode's memory layer imports the check.
    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void CheckedAccessImportIsIncludedOnlyWhenSelected(WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(profile, IncludeTerminalExceptionReporter: false);
        var enabled = disabled with { IncludeCheckedAccess = true };

        Assert.DoesNotContain(catalog.Resolve(disabled), import => import.Name == RuntimeAbi.RuntimeCheckedAccess);
        Assert.Throws<InvalidOperationException>(() => catalog.Resolve(RuntimeImportSymbol.CheckedAccess, disabled));
        Assert.Equal(
            RuntimeAbi.RuntimeCheckedAccess,
            catalog.Resolve(enabled)[catalog.Resolve(RuntimeImportSymbol.CheckedAccess, enabled)].Name);
    }

    // Only a hot-reload build with stack traces has patches that name lines again.
    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void StackTraceRenamingImportIsIncludedOnlyWhenSelected(WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(profile, IncludeTerminalExceptionReporter: false, IncludeStackTrace: true);
        var enabled = disabled with { IncludeStackTraceRenaming = true };

        Assert.DoesNotContain(catalog.Resolve(disabled), import => import.Name == RuntimeAbi.RuntimeStackTraceRenameSymbol);
        Assert.Throws<InvalidOperationException>(() => catalog.Resolve(RuntimeImportSymbol.StackTraceRenameSymbol, disabled));
        Assert.Equal(
            RuntimeAbi.RuntimeStackTraceRenameSymbol,
            catalog.Resolve(enabled)[catalog.Resolve(RuntimeImportSymbol.StackTraceRenameSymbol, enabled)].Name);
    }

    // Only a hot-reload build has patches that add types, and code that asks the runtime about them.
    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication, (int)RuntimeImportSymbol.ExtendTypes, RuntimeAbi.RuntimeExtendTypes)]
    [InlineData(WasmModuleProfile.ComponentCoreModule, (int)RuntimeImportSymbol.ExtendTypes, RuntimeAbi.RuntimeExtendTypes)]
    [InlineData(WasmModuleProfile.CoreApplication, (int)RuntimeImportSymbol.TypeSharesNumber, RuntimeAbi.RuntimeTypeSharesNumber)]
    [InlineData(WasmModuleProfile.ComponentCoreModule, (int)RuntimeImportSymbol.TypeSharesNumber, RuntimeAbi.RuntimeTypeSharesNumber)]
    public void TypeExtensionImportsAreIncludedOnlyWhenSelected(WasmModuleProfile profile, int symbol, string name)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(profile, IncludeTerminalExceptionReporter: false, IncludeStackTrace: true);
        var enabled = disabled with { IncludeTypeExtension = true };

        Assert.DoesNotContain(catalog.Resolve(disabled), import => import.Name == name);
        Assert.Throws<InvalidOperationException>(() => catalog.Resolve((RuntimeImportSymbol)symbol, disabled));
        Assert.Equal(name, catalog.Resolve(enabled)[catalog.Resolve((RuntimeImportSymbol)symbol, enabled)].Name);
    }

    // A program that cannot reach a dispatch miss imports no report for one.
    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void DispatchMissReportImportIsIncludedOnlyWhenSelected(WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(
            profile,
            IncludeTerminalExceptionReporter: false);
        var enabled = disabled with { IncludeDispatchMissReport = true };

        Assert.DoesNotContain(
            catalog.Resolve(disabled),
            import => import.Name == RuntimeAbi.RuntimeReportDispatchMiss);
        Assert.Throws<InvalidOperationException>(() =>
            catalog.Resolve(RuntimeImportSymbol.ReportDispatchMiss, disabled));
        Assert.Equal(
            RuntimeAbi.RuntimeReportDispatchMiss,
            catalog.Resolve(enabled)[catalog.Resolve(RuntimeImportSymbol.ReportDispatchMiss, enabled)].Name);
    }

    // Only a module whose entries ask before they call the runtime imports what they ask, each with the feature it is about.
    [Theory]
    [InlineData(RuntimeImportSymbol.IsInitialized, false, false)]
    [InlineData(RuntimeImportSymbol.StartupSnapshotWaiting, true, false)]
    [InlineData(RuntimeImportSymbol.FinalizersWaiting, false, true)]
    internal void EntryTestImportsAreIncludedOnlyWhenSelected(RuntimeImportSymbol symbol, bool snapshot, bool finalization)
    {
        var plain = new RuntimeImportSelection(WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: false);
        var feature = plain with { IncludeStartupSnapshot = snapshot, IncludeFinalization = finalization };

        Assert.False(feature.Includes(symbol));
        Assert.True((feature with { IncludeEntryTests = true }).Includes(symbol));
        Assert.Equal(!snapshot && !finalization, (plain with { IncludeEntryTests = true }).Includes(symbol));
    }

    // Much of the compiler resolves an import that every program has without the program's selection, so none that a
    // program can lack comes before one of those: leaving it out would make their calls name other functions.
    [Fact]
    public void NoImportThatAProgramCanLackChangesTheIndexOfOneThatEveryProgramHas()
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var least = new RuntimeImportSelection(
            WasmModuleProfile.ComponentCoreModule, IncludeTerminalExceptionReporter: false, IncludeTerminalExceptionRaise: false);
        var core = catalog.Resolve(RuntimeImportSymbol.ComponentFree) + 1;

        Assert.Equal(catalog.Imports.Take(core), catalog.Resolve(least).Take(core));
        // Only the two at their end are a component's alone.
        Assert.Equal(
            catalog.Imports.Take(core - 2),
            catalog.Resolve(least with { ModuleProfile = WasmModuleProfile.CoreApplication }).Take(core - 2));
    }

    // A program that finalizes no failed task imports no report for one.
    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void UnobservedTaskReportImportIsIncludedOnlyWhenSelected(WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(profile, IncludeTerminalExceptionReporter: false);
        var enabled = disabled with { IncludeUnobservedTaskReport = true };

        Assert.DoesNotContain(
            catalog.Resolve(disabled),
            import => import.Name == RuntimeAbi.RuntimeReportUnobservedTaskException);
        Assert.Throws<InvalidOperationException>(() =>
            catalog.Resolve(RuntimeImportSymbol.ReportUnobservedTaskException, disabled));
        Assert.Equal(
            RuntimeAbi.RuntimeReportUnobservedTaskException,
            catalog.Resolve(enabled)[catalog.Resolve(RuntimeImportSymbol.ReportUnobservedTaskException, enabled)].Name);
    }

    // Only a module that starts from a snapshot imports the runtime's two snapshot functions.
    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void StartupSnapshotImportsAreIncludedOnlyWhenSelected(WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(profile, IncludeTerminalExceptionReporter: false);
        var enabled = disabled with { IncludeStartupSnapshot = true };

        foreach (var (symbol, name) in new[]
                 {
                     (RuntimeImportSymbol.StartupSnapshotBegin, RuntimeAbi.RuntimeStartupSnapshotBegin),
                     (RuntimeImportSymbol.StartupSnapshotResume, RuntimeAbi.RuntimeStartupSnapshotResume),
                 })
        {
            Assert.DoesNotContain(catalog.Resolve(disabled), import => import.Name == name);
            Assert.Throws<InvalidOperationException>(() => catalog.Resolve(symbol, disabled));
            Assert.Equal(name, catalog.Resolve(enabled)[catalog.Resolve(symbol, enabled)].Name);
        }
    }

    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void RandomSeedImportIsIncludedOnlyWhenSelected(WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(
            profile,
            IncludeTerminalExceptionReporter: false);
        var enabled = disabled with { IncludeRandomSeed = true };

        Assert.DoesNotContain(
            catalog.Resolve(disabled),
            import => import.Name == RuntimeAbi.RuntimeRandomSeed);
        Assert.Throws<InvalidOperationException>(() =>
            catalog.Resolve(RuntimeImportSymbol.RandomSeed, disabled));
        Assert.Equal(
            RuntimeAbi.RuntimeRandomSeed,
            catalog.Resolve(enabled)[catalog.Resolve(RuntimeImportSymbol.RandomSeed, enabled)].Name);
    }

    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void BoxedValueRuntimeImportsAreIncludedOnlyWhenSelected(WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(
            profile,
            IncludeTerminalExceptionReporter: false);
        var arraySetValue = disabled with { IncludeArraySetValue = true };
        var objectClone = disabled with { IncludeObjectClone = true };

        Assert.DoesNotContain(catalog.Resolve(disabled), import =>
            import.Name is RuntimeAbi.RuntimeArraySetValue or RuntimeAbi.RuntimeObjectClone);
        Assert.Throws<InvalidOperationException>(() =>
            catalog.Resolve(RuntimeImportSymbol.ArraySetValue, disabled));
        Assert.Throws<InvalidOperationException>(() =>
            catalog.Resolve(RuntimeImportSymbol.ObjectClone, disabled));
        Assert.Equal(
            RuntimeAbi.RuntimeArraySetValue,
            catalog.Resolve(arraySetValue)[catalog.Resolve(RuntimeImportSymbol.ArraySetValue, arraySetValue)].Name);
        Assert.DoesNotContain(catalog.Resolve(arraySetValue), import => import.Name == RuntimeAbi.RuntimeObjectClone);
        Assert.Equal(
            RuntimeAbi.RuntimeObjectClone,
            catalog.Resolve(objectClone)[catalog.Resolve(RuntimeImportSymbol.ObjectClone, objectClone)].Name);
    }

    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void UnhandledExceptionHintIsIncludedOnlyWhenSelected(WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(
            profile,
            IncludeTerminalExceptionReporter: false);
        var enabled = disabled with { IncludeUnhandledExceptionHint = true };

        Assert.DoesNotContain(
            catalog.Resolve(disabled),
            import => import.Name == RuntimeAbi.RuntimeReportUnhandledException);
        Assert.Throws<InvalidOperationException>(() =>
            catalog.Resolve(RuntimeImportSymbol.ReportUnhandledException, disabled));
        Assert.Equal(
            RuntimeAbi.RuntimeReportUnhandledException,
            catalog.Resolve(enabled)[catalog.Resolve(RuntimeImportSymbol.ReportUnhandledException, enabled)].Name);
    }

    // MemberwiseClone's runtime copy is imported only by a program that clones.
    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void ObjectCloneImportIsIncludedOnlyWhenSelected(WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(
            profile,
            IncludeTerminalExceptionReporter: false);
        var enabled = disabled with { IncludeObjectClone = true };

        Assert.DoesNotContain(
            catalog.Resolve(disabled),
            import => import.Name == RuntimeAbi.RuntimeObjectClone);
        Assert.Throws<InvalidOperationException>(() =>
            catalog.Resolve(RuntimeImportSymbol.ObjectClone, disabled));
        Assert.Equal(
            RuntimeAbi.RuntimeObjectClone,
            catalog.Resolve(enabled)[catalog.Resolve(RuntimeImportSymbol.ObjectClone, enabled)].Name);
    }

    [Theory]
    [InlineData(WasmModuleProfile.CoreApplication)]
    [InlineData(WasmModuleProfile.ComponentCoreModule)]
    public void ExceptionCaptureIsIncludedOnlyWhenSelected(WasmModuleProfile profile)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var disabled = new RuntimeImportSelection(profile, IncludeTerminalExceptionReporter: false);
        var enabled = disabled with { IncludeExceptionCapture = true };

        Assert.DoesNotContain(catalog.Resolve(disabled),
            import => import.Name == RuntimeAbi.RuntimeCaptureManagedException);
        Assert.Throws<InvalidOperationException>(() =>
            catalog.Resolve(RuntimeImportSymbol.ManagedExceptionCapture, disabled));
        var imports = catalog.Resolve(enabled);
        var captureIndex = catalog.Resolve(
            RuntimeImportSymbol.ManagedExceptionCapture,
            enabled);
        Assert.Equal(RuntimeAbi.RuntimeCaptureManagedException,
            imports[captureIndex].Name);
        Assert.Equal(
            catalog.Resolve(disabled).ToArray(),
            imports.RemoveAt(captureIndex).ToArray());
    }

    [Fact]
    public void CoreModulesOmitComponentAllocatorsAndDisabledStackTraceImports()
    {
        var catalog = WasmRuntimeImports.CreateCatalog();

        var imports = catalog.Resolve(WasmModuleProfile.CoreApplication);

        Assert.DoesNotContain(imports, import => import.Name == RuntimeAbi.RuntimeComponentReallocate);
        Assert.DoesNotContain(imports, import => import.Name == RuntimeAbi.RuntimeComponentFree);
        Assert.Contains(imports, import => import.Name == RuntimeAbi.RuntimeReportTerminalException);
        Assert.DoesNotContain(imports,
            import => import.Name == RuntimeAbi.RuntimeStackTraceFrameEnter);
        Assert.DoesNotContain(imports,
            import => import.Name == RuntimeAbi.RuntimeStackTraceFrameLocation);
        Assert.DoesNotContain(imports,
            import => import.Name == RuntimeAbi.RuntimeStackTraceFrameLeave);
        Assert.DoesNotContain(imports,
            import => import.Name == RuntimeAbi.RuntimeStackTraceInitialize);
    }

    [Fact]
    public void StackTraceSelectionIncludesEveryTraceImportWithProfileLocalIndices()
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var selection = new RuntimeImportSelection(
            WasmModuleProfile.CoreApplication,
            IncludeTerminalExceptionReporter: true,
            IncludeStackTrace: true);

        var imports = catalog.Resolve(selection);

        Assert.Equal(
            RuntimeAbi.RuntimeStackTraceFrameEnter,
            imports[catalog.Resolve(
                RuntimeImportSymbol.StackTraceFrameEnter,
                selection)].Name);
        Assert.Equal(
            RuntimeAbi.RuntimeStackTraceFrameLeave,
            imports[catalog.Resolve(
                RuntimeImportSymbol.StackTraceFrameLeave,
                selection)].Name);
        Assert.Equal(
            RuntimeAbi.RuntimeStackTraceInitialize,
            imports[catalog.Resolve(
                RuntimeImportSymbol.StackTraceInitialize,
                selection)].Name);
        Assert.Equal(
            RuntimeAbi.RuntimeStackTraceRegisterSymbol,
            imports[catalog.Resolve(
                RuntimeImportSymbol.StackTraceRegisterSymbol,
                selection)].Name);
    }

    [Fact]
    public void DuplicateAndMissingSymbolsAreRejected()
    {
        var import = new WasmFunctionImport(
            "test",
            "duplicate",
            WasmFunctionType.Create(CliValueKind.Void));
        var duplicate = Enum.GetValues<RuntimeImportSymbol>()
            .Select(symbol => new RuntimeImportBinding(symbol, import))
            .Append(new RuntimeImportBinding(RuntimeImportSymbol.Initialize, import));
        var missing = Enum.GetValues<RuntimeImportSymbol>()
            .Where(symbol => symbol != RuntimeImportSymbol.HandleRelease)
            .Select(symbol => new RuntimeImportBinding(symbol, import));

        var duplicateError = Assert.Throws<InvalidOperationException>(
            () => new RuntimeImportCatalog(duplicate));
        var missingError = Assert.Throws<InvalidOperationException>(
            () => new RuntimeImportCatalog(missing));

        Assert.Contains("registered more than once", duplicateError.Message);
        Assert.Contains(nameof(RuntimeImportSymbol.HandleRelease), missingError.Message);
    }
    [Fact]
    public void ImportProfilesUseProfileLocalIndices()
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var coreImports = catalog.Resolve(WasmModuleProfile.CoreApplication);
        var componentImports = catalog.Resolve(WasmModuleProfile.ComponentCoreModule);
        var reporterIndex = catalog.Resolve(
            RuntimeImportSymbol.ManagedTerminalExceptionReport,
            WasmModuleProfile.CoreApplication);

        Assert.Equal(RuntimeAbi.RuntimeReportTerminalException, coreImports[reporterIndex].Name);
        Assert.DoesNotContain(componentImports, import => import.Name == RuntimeAbi.RuntimeReportTerminalException);
        Assert.Contains(componentImports, import => import.Name == RuntimeAbi.RuntimeComponentReallocate);
        Assert.Contains(componentImports, import => import.Name == RuntimeAbi.RuntimeComponentFree);
        Assert.Throws<InvalidOperationException>(() =>
            catalog.Resolve(
                RuntimeImportSymbol.ManagedTerminalExceptionReport,
                WasmModuleProfile.ComponentCoreModule));
    }

    [Fact]
    public void ComponentProfileCanIncludeTerminalReporterForHostCallbacks()
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var selection = new RuntimeImportSelection(
            WasmModuleProfile.ComponentCoreModule,
            IncludeTerminalExceptionReporter: true);

        var imports = catalog.Resolve(selection);
        var reporterIndex = catalog.Resolve(
            RuntimeImportSymbol.ManagedTerminalExceptionReport,
            selection);

        Assert.Equal(RuntimeAbi.RuntimeReportTerminalException,
            imports[reporterIndex].Name);
        Assert.Contains(imports,
            import => import.Name == RuntimeAbi.RuntimeComponentReallocate);
        Assert.Contains(imports,
            import => import.Name == RuntimeAbi.RuntimeComponentFree);
    }

    [Fact]
    public void SelectionDefaultsForwardToTheProfileActions()
    {
        IRuntimeImportResolver resolver = new ProfileOnlyRuntimeImportResolver();
        var selection = new RuntimeImportSelection(
            WasmModuleProfile.ComponentCoreModule,
            IncludeTerminalExceptionReporter: true);

        Assert.Equal(17, resolver.Resolve(RuntimeImportSymbol.Allocate, selection));
        Assert.Empty(resolver.Resolve(selection));
    }

    private sealed class ProfileOnlyRuntimeImportResolver : IRuntimeImportResolver
    {
        public int Resolve(RuntimeImportSymbol symbol) => 17;

        public int Resolve(RuntimeImportSymbol symbol, WasmModuleProfile profile)
        {
            Assert.Equal(WasmModuleProfile.ComponentCoreModule, profile);
            return 17;
        }

        public ImmutableArray<WasmFunctionImport> Resolve(WasmModuleProfile profile)
        {
            Assert.Equal(WasmModuleProfile.ComponentCoreModule, profile);
            return [];
        }
    }
}
