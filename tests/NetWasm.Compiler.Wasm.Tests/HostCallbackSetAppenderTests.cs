// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class HostCallbackSetAppenderTests
{
    [Fact]
    public void AppendsCallbacksInOrdinalExportOrder()
    {
        var leaf = new RecordingHostCallbackAppender();
        var appender = CreateAppender(leaf);
        var program = new FakeProgram();
        var target = EmitterTestSupport.CreateInstructionModuleTarget(program);
        var functions = new List<WasmFunctionDefinition>();
        var indices = new Dictionary<string, int>();
        var boundaries = new List<ManagedBoundaryPlanEntry>();

        appender.Append(functions, 3, indices,
            EmitterTestSupport.CreateEmissionRequest(program) with { HostCallbacks = [CreateCallback(program, 0), CreateCallback(program, 1)] },
            target.FunctionIndices, TestRuntimeInitialization.Create(256), target.InteropImports, CoreImports, boundaries);

        Assert.Equal(["alpha", "zeta"], leaf.ExportNames);
        Assert.Equal([1, 0], leaf.Parameters);
        Assert.All(leaf.ImportCounts, count => Assert.Equal(3, count));
        Assert.All(leaf.StaticDataEnds, value => Assert.Equal(256, value));
    }

    [Fact]
    public void SupportsEmptySetAndRejectsInvalidCollaborativeInputs()
    {
        var appender = CreateAppender(new RecordingHostCallbackAppender());
        var target = EmitterTestSupport.CreateInstructionModuleTarget();
        var request = EmitterTestSupport.CreateEmissionRequest();
        var functions = new List<WasmFunctionDefinition>();
        var indices = new Dictionary<string, int>();
        var boundaries = new List<ManagedBoundaryPlanEntry>();

        appender.Append(functions, 0, indices, request, target.FunctionIndices, TestRuntimeInitialization.Create(0),
            target.InteropImports, CoreImports, boundaries);
        Assert.Throws<ArgumentNullException>(() => appender.Append(null!, 0, indices, request,
            target.FunctionIndices, TestRuntimeInitialization.Create(0), target.InteropImports, CoreImports, boundaries));
        Assert.Throws<ArgumentOutOfRangeException>(() => appender.Append(functions, -1,
            indices, request, target.FunctionIndices, TestRuntimeInitialization.Create(0), target.InteropImports, CoreImports, boundaries));
        Assert.Throws<ArgumentNullException>(() => appender.Append(functions, 0, null!, request,
            target.FunctionIndices, TestRuntimeInitialization.Create(0), target.InteropImports, CoreImports, boundaries));
        Assert.Throws<ArgumentNullException>(() => appender.Append(functions, 0, indices, null!,
            target.FunctionIndices, TestRuntimeInitialization.Create(0), target.InteropImports, CoreImports, boundaries));
        Assert.Throws<ArgumentNullException>(() => appender.Append(functions, 0, indices, request,
            null!, TestRuntimeInitialization.Create(0), target.InteropImports, CoreImports, boundaries));
        Assert.Throws<ArgumentOutOfRangeException>(() => appender.Append(functions, 0,
            indices, request, target.FunctionIndices, TestRuntimeInitialization.Create(-1), target.InteropImports, CoreImports, boundaries));
        Assert.Throws<ArgumentNullException>(() => appender.Append(functions, 0, indices, request,
            target.FunctionIndices, TestRuntimeInitialization.Create(0), null!, CoreImports, boundaries));
        Assert.Throws<ArgumentNullException>(() => appender.Append(functions, 0, indices, request,
            target.FunctionIndices, TestRuntimeInitialization.Create(0), target.InteropImports, CoreImports, null!));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>("callbacks", () => new HostCallbackSetAppender(null!, new Names()));
        Assert.Throws<ArgumentNullException>("names", () => new HostCallbackSetAppender(new RecordingHostCallbackAppender(), null!));
    }

    private static IHostCallbackSetAppender CreateAppender(
        IHostCallbackFunctionAppender leaf) => new[]
    {
        new HostCallbackSetAppender(leaf, new Names()),
    }.Cast<IHostCallbackSetAppender>().Single();

    private static RuntimeImportSelection CoreImports =>
        new(WasmModuleProfile.CoreApplication, true);

    private static HostCallbackDeclaration CreateCallback(
        FakeProgram program,
        int parameterIndex)
    {
        var method = program.GetMethod(EmitterTestSupport.EntryKey);
        var instance = new MethodInstanceModel(method,
            CliTypeIdentity.Named(EmitterTestSupport.Assembly, "Tests", "Callback",
                isValueType: false), [], method.Signature);
        return new(method.Key, parameterIndex, instance);
    }

    private sealed class Names : IHostCallbackExportNamer
    {
        public ImmutableDictionary<(EntityKey Method, int ParameterIndex), string> Name(
            ImmutableArray<MethodDefinitionModel> importMethods, ImmutableArray<HostCallbackDeclaration> callbacks) =>
            callbacks.ToImmutableDictionary(callback => (callback.ImportMethod, callback.ParameterIndex),
                callback => callback.ParameterIndex == 0 ? "zeta" : "alpha");
    }

    private sealed class RecordingHostCallbackAppender :
        IHostCallbackFunctionAppender
    {
        public List<string> ExportNames { get; } = [];
        public List<int> Parameters { get; } = [];
        public List<int> ImportCounts { get; } = [];
        public List<int> StaticDataEnds { get; } = [];

        public void Append(IList<WasmFunctionDefinition> functions, int importCount,
            IDictionary<string, int> callbackIndices,
            HostCallbackDeclaration callback, string exportName, FunctionIndexMap functionIndices,
            RuntimeInitializationPlan initialization,
            InteropImportPlan interopImports,
            RuntimeImportSelection runtimeImportSelection,
            ICollection<ManagedBoundaryPlanEntry> boundaryEntries)
        {
            ExportNames.Add(exportName);
            Parameters.Add(callback.ParameterIndex);
            ImportCounts.Add(importCount);
            StaticDataEnds.Add(initialization.StaticDataEnd);
        }
    }
}
