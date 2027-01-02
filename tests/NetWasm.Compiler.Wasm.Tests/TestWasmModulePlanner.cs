// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

namespace NetWasm.Compiler.Wasm.Tests;

// The planner with the actors the compiler composes it from, and the parts a test replaces.
internal static class TestWasmModulePlanner
{
    public static WasmModulePlanner Create<TProgram>(
        TProgram program,
        IRuntimeIntrinsicRegistry intrinsics,
        IRuntimeImportResolver runtimeImports,
        IStackTraceMethodPlanBuilder stackTraceMethods,
        IFinalizationPlanBuilder finalizationPlans)
        where TProgram : ITypeRepository, IMethodRepository, ITypeClassifier =>
        new(
            new SharedVirtualDispatchPlanner(new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(intrinsics))),
            new CalledIntrinsicReader(intrinsics),
            finalizationPlans,
            new RuntimeImportSelector(),
            runtimeImports,
            new InteropImportPlanner(new InteropImportNeedsReader(new RequestedExportMethodSelector()), new InteropImportPlacer()),
            new FunctionImportPlacer(
                new NativeImportPlanner(NativeAbiTestSupport.ScalarPlanner()),
                NativeAbiTestSupport.CallbackPlanner(),
                NativeAbiTestSupport.CallSitePlanner()),
            new ManagedDefinitionOrderer(),
            new StackTraceFramePlanner(stackTraceMethods),
            new DelegateInvokeFinder(new InvokedDelegateReader(program, program, program)),
            new FunctionIndexAllocator(),
            new InteropConversionBinder(),
            new WasmModulePlanInvariantValidator());
}
