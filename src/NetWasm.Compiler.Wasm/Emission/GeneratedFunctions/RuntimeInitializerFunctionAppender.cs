// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class RuntimeInitializerFunctionAppender(
    IRuntimeInitializerFunctionEmitter initializer,
    IEntryInitializerFunctionEmitter entries,
    IStartupSnapshotFunctionEmitter snapshots,
    IAddedTypeObjectFunctionEmitter addedTypeObjects,
    IRuntimeImportResolver runtimeImports,
    IEntryTestPlanner entryTests) : IRuntimeInitializerFunctionAppender
{
    // The function that readies the runtime, whichever entry runs first, and the one that runs the module initializers too.
    private const string StateInitializer = "runtime.initialize", EntryInitializer = "runtime.initialize-entry";

    // What a hot-reload build's numbers call the first of them (ModulePartsReader). Every module has it once.
    internal const string StateInitializerSymbol = "generated:" + StateInitializer + "#1";

    // The function that registers the Type objects edits add. A program that takes edits calls it as its runtime is readied, so
    // that one that starts after an edit has them. A full compile registers all there are and leaves it empty.
    internal const string AddedTypeObjects = "runtime.register-added-type-objects";
    internal const string AddedTypeObjectsSymbol = "generated:" + AddedTypeObjects + "#1";

    private readonly IRuntimeInitializerFunctionEmitter _initializer = initializer ?? throw new ArgumentNullException(nameof(initializer));
    private readonly IEntryInitializerFunctionEmitter _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IStartupSnapshotFunctionEmitter _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));
    private readonly IAddedTypeObjectFunctionEmitter _addedTypeObjects = addedTypeObjects ?? throw new ArgumentNullException(nameof(addedTypeObjects));
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    private readonly IEntryTestPlanner _entryTests = entryTests ?? throw new ArgumentNullException(nameof(entryTests));

    // Whether the function of that name only readies the runtime as a program starts.
    internal static bool IsStartFunction(string name) => name == StateInitializer;

    // Whether the function of that name runs the program's module initializers.
    internal static bool RunsModuleInitializers(string name) => name == EntryInitializer;

    // Whether the function of that name registers the Type objects edits add.
    internal static bool RegistersAddedTypeObjects(string name) => name == AddedTypeObjects;

    public RuntimeInitializationPlan Append(IList<WasmFunctionDefinition> functions, int importCount, RuntimeInitializationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(importCount);
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.TypeCapacity is not null)
            plan = plan with { AddedTypeObjectsFunctionIndex = Add(AddedTypeObjects, _addedTypeObjects.Emit(new([], null), plan.RuntimeImportSelection)) };
        // Initialization runs once per entry and is cold; inlining would copy it into every entry.
        var state = Add(StateInitializer, _initializer.Emit(plan));
        int? snapshot = null;
        if (plan.RuntimeImportSelection.IncludeStartupSnapshot)
        {
            // The build runs the state initializer, so instances only resume from what it left: nothing else reaches it.
            snapshot = Add("runtime.startup-snapshot", _snapshots.Emit(state, plan.RuntimeImportSelection), clearsUnusedMemory: true);
            state = _runtimeImports.Resolve(RuntimeImportSymbol.StartupSnapshotResume, plan.RuntimeImportSelection);
        }
        // Without module initializers an entry needs only the state, so one function serves both.
        var entry = plan.ModuleInitializers.IsEmpty
            ? state
            : Add(EntryInitializer, _entries.Emit(state, plan.ModuleInitializers));
        return plan with
        {
            InitializerFunctionIndex = entry,
            StateInitializerFunctionIndex = state,
            StartupSnapshotFunctionIndex = snapshot,
            EntryTests = _entryTests.Plan(plan),
        };

        int Add(string name, byte[] body, bool clearsUnusedMemory = false)
        {
            var index = importCount + functions.Count;
            functions.Add(new(name, WasmFunctionType.Create(CliValueKind.Void), body)
            {
                IsNoInlining = true,
                ClearsUnusedMemory = clearsUnusedMemory,
            });
            return index;
        }
    }
}
