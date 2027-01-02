// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class RuntimeFunctionAppenderTests
{
    [Fact]
    public void EntrylessLibraryAppendsDispatchersWithoutAnEntryFunction()
    {
        var appender = CreateAppender();
        var functions = new List<WasmFunctionDefinition>();
        var boundaries = new List<ManagedBoundaryPlanEntry>();

        var result = appender.Append(functions, 4, [],
            ImmutableDictionary<int, int>.Empty, null,
            TestRuntimeInitialization.Create(256), WasmEntryPointProfile.None,
            false, null, new Dictionary<string, int>(), new FixedFunctionIndexResolver(), boundaries);

        Assert.Equal(2, functions.Count);
        Assert.Equal(4, result.FilterDispatcherIndex);
        Assert.Equal(5, result.FinalizerDispatcherIndex);
        Assert.Null(result.EntryPointIndex);
        Assert.Equal(2, boundaries.Count);
        Assert.DoesNotContain(functions, function => function.Name == "netwasm.entry");

        var before = functions.Count;
        Assert.Throws<ArgumentException>(() => appender.Append(functions, 4, [],
            ImmutableDictionary<int, int>.Empty,
            new FakeProgram().GetMethod(EmitterTestSupport.EntryKey),
            TestRuntimeInitialization.Create(256), WasmEntryPointProfile.None,
            false, null, new Dictionary<string, int>(), new FixedFunctionIndexResolver(), boundaries));
        Assert.Equal(before, functions.Count);
    }

    [Theory]
    [InlineData(WasmEntryPointProfile.Process, true, 3)]
    [InlineData(WasmEntryPointProfile.Internal, false, 2)]
    public void AppendsRuntimeDispatchersAndEntryPointSpecificBoundary(
        WasmEntryPointProfile entryPointProfile,
        bool hasFinalizers,
        int expectedBoundaryCount)
    {
        var descriptors = new FixedDescriptorSource(hasFinalizers);
        var finalizers = new RecordingFinalizerEmitter();
        var entries = new RecordingEntryPointEmitter();
        var functionTypes = new FixedFunctionTypeResolver();
        var boundariesBuilder = new FixedBoundaryBuilder();
        IRuntimeFunctionAppender appender = new[]
        {
            new RuntimeFunctionAppender(
                descriptors,
                new FixedFilterDispatcherEmitter(),
                finalizers,
                entries,
                functionTypes,
                CreateOutward(entries, functionTypes, boundariesBuilder),
                boundariesBuilder),
        }.Cast<IRuntimeFunctionAppender>().Single();
        var functions = new List<WasmFunctionDefinition>();
        var boundaries = new List<ManagedBoundaryPlanEntry>();
        var method = new FakeProgram().GetMethod(EmitterTestSupport.EntryKey);

        var result = appender.Append(
            functions,
            4,
            [],
            ImmutableDictionary<int, int>.Empty,
            method,
            TestRuntimeInitialization.Create(256),
            entryPointProfile,
            hasFinalizers,
            null,
            new Dictionary<string, int>(),
            new FixedFunctionIndexResolver(),
            boundaries);

        Assert.Equal(3, functions.Count);
        Assert.Equal((4, 5, 6), (
            result.FilterDispatcherIndex,
            result.FinalizerDispatcherIndex,
            result.EntryPointIndex));
        Assert.Equal(expectedBoundaryCount, boundaries.Count);
        Assert.Equal(hasFinalizers, entries.HasFinalizers);
        Assert.Equal(entryPointProfile == WasmEntryPointProfile.Process,
            entries.ReportTerminalExceptions);
        Assert.Equal(hasFinalizers ? [1, 3] : Array.Empty<int>(),
            finalizers.TypeIds);
    }

    [Fact]
    public void RejectsMissingInputsAndNegativeValues()
    {
        var appender = CreateAppender();
        var functions = new List<WasmFunctionDefinition>();
        var filters = ImmutableArray<FilterFunclet>.Empty;
        var filterIndices = ImmutableDictionary<int, int>.Empty;
        var method = new FakeProgram().GetMethod(EmitterTestSupport.EntryKey);
        var functionIndices = new FixedFunctionIndexResolver();
        var helpers = new Dictionary<string, int>();
        var boundaries = new List<ManagedBoundaryPlanEntry>();

        Assert.Throws<ArgumentNullException>(() => appender.Append(
            null!, 0, filters, filterIndices, method, TestRuntimeInitialization.Create(0),
            WasmEntryPointProfile.Process, false, null, helpers, functionIndices, boundaries));
        Assert.Throws<ArgumentOutOfRangeException>(() => appender.Append(
            functions, -1, filters, filterIndices, method, TestRuntimeInitialization.Create(0),
            WasmEntryPointProfile.Process, false, null, helpers, functionIndices, boundaries));
        Assert.Throws<ArgumentNullException>(() => appender.Append(
            functions, 0, filters, null!, method, TestRuntimeInitialization.Create(0),
            WasmEntryPointProfile.Process, false, null, helpers, functionIndices, boundaries));
        Assert.Throws<ArgumentNullException>(() => appender.Append(
            functions, 0, filters, filterIndices, null!, TestRuntimeInitialization.Create(0),
            WasmEntryPointProfile.Process, false, null, helpers, functionIndices, boundaries));
        Assert.Throws<ArgumentOutOfRangeException>(() => appender.Append(
            functions, 0, filters, filterIndices, method, TestRuntimeInitialization.Create(-1),
            WasmEntryPointProfile.Process, false, null, helpers, functionIndices, boundaries));
        Assert.Throws<ArgumentNullException>(() => appender.Append(
            functions, 0, filters, filterIndices, method, TestRuntimeInitialization.Create(0),
            WasmEntryPointProfile.Process, false, null, null!, functionIndices, boundaries));
        Assert.Throws<ArgumentNullException>(() => appender.Append(
            functions, 0, filters, filterIndices, method, TestRuntimeInitialization.Create(0),
            WasmEntryPointProfile.Process, false, null, helpers, null!, boundaries));
        Assert.Throws<ArgumentNullException>(() => appender.Append(
            functions, 0, filters, filterIndices, method, TestRuntimeInitialization.Create(0),
            WasmEntryPointProfile.Process, false, null, helpers, functionIndices, null!));
    }

    [Fact]
    // Only Task and Task<int> are entry point results, and both have the callback-lifted entry.
    public void AnAsynchronousProcessEntryWithoutTheCallbackEntryIsRejected()
    {
        var entries = new RecordingEntryPointEmitter();
        var wrapper = new FixedAsyncWrapperEmitter();
        var helpers = new FixedAsyncHelperAppender();
        var functionTypes = new FixedFunctionTypeResolver();
        var boundaryBuilder = new FixedBoundaryBuilder();
        IRuntimeFunctionAppender appender = new[]
        {
            new RuntimeFunctionAppender(
                new FixedDescriptorSource(false),
                new FixedFilterDispatcherEmitter(),
                new RecordingFinalizerEmitter(),
                entries,
                functionTypes,
                new OutwardMethodFunctionAppender(
                    wrapper,
                    helpers,
                    entries,
                    functionTypes,
                    boundaryBuilder,
                    WasmRuntimeImports.CreateCatalog()),
                boundaryBuilder),
        }.Cast<IRuntimeFunctionAppender>().Single();
        var method = new FakeProgram().GetMethod(EmitterTestSupport.EntryKey);
        var instance = new MethodInstanceModel(
            method,
            CliTypeIdentity.Named(
                EmitterTestSupport.Assembly,
                "Tests",
                "TaskSource",
                isValueType: false),
            [],
            method.Signature);
        var binding = new JavaScriptAsyncMethodBinding(
            method.Key,
            new(JavaScriptAsyncReturnKind.Task, null),
            instance.DeclaringType,
            instance,
            instance,
            instance)
        { GetVoidResult = instance, NotifyCompletion = instance };
        var helperIndices = new Dictionary<string, int>();
        var boundaries = new List<ManagedBoundaryPlanEntry>();

        Assert.Throws<InvalidOperationException>(() => appender.Append(
            [],
            0,
            [],
            ImmutableDictionary<int, int>.Empty,
            method,
            TestRuntimeInitialization.Create(0),
            WasmEntryPointProfile.Process,
            false,
            binding,
            helperIndices,
            new FixedFunctionIndexResolver(),
            boundaries));
        Assert.Equal(0, wrapper.Count);
        Assert.Equal(0, entries.Count);
    }

    [Fact]
    public void ProcessEntryRunsACommandWorldMainSynchronouslyThroughItsCompletion()
    {
        var entries = new RecordingEntryPointEmitter();
        var wrapper = new FixedAsyncWrapperEmitter();
        var helpers = new FixedAsyncHelperAppender();
        var functionTypes = new FixedFunctionTypeResolver();
        var boundaryBuilder = new FixedBoundaryBuilder();
        IRuntimeFunctionAppender appender = new[]
        {
            new RuntimeFunctionAppender(
                new FixedDescriptorSource(false),
                new FixedFilterDispatcherEmitter(),
                new RecordingFinalizerEmitter(),
                entries,
                functionTypes,
                new OutwardMethodFunctionAppender(
                    wrapper,
                    helpers,
                    entries,
                    functionTypes,
                    boundaryBuilder,
                    WasmRuntimeImports.CreateCatalog()),
                boundaryBuilder),
        }.Cast<IRuntimeFunctionAppender>().Single();
        var method = new FakeProgram().GetMethod(EmitterTestSupport.EntryKey);
        var instance = new MethodInstanceModel(
            method,
            CliTypeIdentity.Named(
                EmitterTestSupport.Assembly,
                "Tests",
                "TaskSource",
                isValueType: false),
            [],
            method.Signature);
        var run = instance with { Signature = MethodSignatureModel.Create(CliValueKind.Void) };
        var binding = new JavaScriptAsyncMethodBinding(
            method.Key,
            new(JavaScriptAsyncReturnKind.Task, null),
            instance.DeclaringType,
            instance,
            instance,
            instance)
        {
            GetVoidResult = instance,
            NotifyCompletion = instance,
            CommandEntry = new(run, instance, instance),
        };
        var functions = new List<WasmFunctionDefinition>();
        var boundaries = new List<ManagedBoundaryPlanEntry>();
        var helperIndices = new Dictionary<string, int>();

        var result = appender.Append(
            functions,
            0,
            [],
            ImmutableDictionary<int, int>.Empty,
            method,
            TestRuntimeInitialization.Create(0),
            WasmEntryPointProfile.Process,
            false,
            binding,
            helperIndices,
            new FixedFunctionIndexResolver(),
            boundaries);

        // The start initializes the runtime; the callback and the exit code export after it.
        Assert.Equal(2, result.EntryPointIndex);
        Assert.Equal(0, wrapper.Count);
        Assert.Equal(0, helpers.Count);
        Assert.Equal(3, entries.Count);
        Assert.Equal([true, false, false], entries.InitializesRuntime);
        Assert.Same(run, entries.Completion);
        Assert.Equal(CliValueKind.Void, functions[2].Type.Result);
        Assert.Equal(
            [("netwasm.entry.callback", 3), ("netwasm.entry.exit_code", 4)],
            helperIndices.OrderBy(pair => pair.Value).Select(pair => (pair.Key, pair.Value)));
        Assert.All(boundaries.TakeLast(3), boundary =>
            Assert.Equal(ManagedBoundaryKind.ProcessEntryPoint, boundary.Kind));
    }

    private static IRuntimeFunctionAppender CreateAppender() => new[]
    {
        CreateRuntimeAppender(),
    }.Cast<IRuntimeFunctionAppender>().Single();

    private static RuntimeFunctionAppender CreateRuntimeAppender()
    {
        var entries = new RecordingEntryPointEmitter();
        var functionTypes = new FixedFunctionTypeResolver();
        var boundaries = new FixedBoundaryBuilder();
        return new(
            new FixedDescriptorSource(false),
            new FixedFilterDispatcherEmitter(),
            new RecordingFinalizerEmitter(),
            entries,
            functionTypes,
            CreateOutward(entries, functionTypes, boundaries),
            boundaries);
    }

    private static OutwardMethodFunctionAppender CreateOutward(
        IEntryPointEmitter entries,
        IManagedMethodFunctionTypeResolver functionTypes,
        IManagedBoundaryPlanBuilder boundaries) =>
        new OutwardMethodFunctionAppender(
            new FixedAsyncWrapperEmitter(),
            new FixedAsyncHelperAppender(),
            entries,
            functionTypes,
            boundaries,
            WasmRuntimeImports.CreateCatalog());

    private sealed class FixedDescriptorSource(bool withFinalizers) :
        ITypeDescriptorSource
    {
        public ImmutableArray<TypeDescriptorLayout> TypeDescriptors => withFinalizers
            ?
            [
                new(EmitterTestSupport.TypeKey, 2, 0, 0, [], null),
                new(EmitterTestSupport.TypeKey, 1, 0, 0, [],
                    Finalizer(EmitterTestSupport.ConstructorKey)),
            ]
            : [];
        public ImmutableArray<ConstructedTypeDescriptorLayout>
            ConstructedTypeDescriptors => withFinalizers
                ?
                [
                    new(
                        CliTypeIdentity.Named(
                            EmitterTestSupport.Assembly,
                            "Test",
                            "ConstructedType",
                            false),
                        3,
                        0,
                        0,
                        [],
                        Finalizer(EmitterTestSupport.EntryKey)),
                ]
                : [];
        public ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors => [];

        private static MethodInstanceModel Finalizer(EntityKey methodKey)
        {
            var method = new FakeProgram().GetMethod(methodKey);
            return new MethodInstanceModel(
                method,
                CliTypeIdentity.Named(
                    EmitterTestSupport.Assembly,
                    "Test",
                    "Type",
                    false),
                [],
                method.Signature);
        }
    }

    private sealed class FixedFilterDispatcherEmitter : IFilterDispatcherEmitter
    {
        public byte[] Emit(
            ImmutableArray<FilterFunclet> filters,
            IReadOnlyDictionary<int, int> functionIndices,
            int? earlier) => [1];
    }

    private sealed class RecordingFinalizerEmitter : IFinalizerDispatcherEmitter
    {
        public int[] TypeIds { get; private set; } = [];

        public byte[] Emit(
            FinalizerDispatchPlan[] finalizableTypes,
            RuntimeImportSelection runtimeImports,
            IFunctionIndexResolver functionIndices)
        {
            TypeIds = [.. finalizableTypes.Select(type => type.TypeId)];
            return [2];
        }
    }

    private sealed class RecordingEntryPointEmitter : IEntryPointEmitter
    {
        public int Count { get; private set; }
        public List<bool> InitializesRuntime { get; } = [];
        public bool HasFinalizers { get; private set; }
        public bool ReportTerminalExceptions { get; private set; }
        public MethodInstanceModel? Completion { get; private set; }

        public byte[] Emit(
            MethodDefinitionModel entryPoint,
            RuntimeInitializationPlan initialization,
            bool hasFinalizers,
            IFunctionIndexResolver functionIndices,
            bool reportTerminalExceptions,
            EntityKey? argumentFactory,
            MethodInstanceModel? completion,
            ImmutableArray<EntityKey> startupPreflights,
            EntityKey? processExit,
            bool initializesRuntime)
        {
            Count++;
            InitializesRuntime.Add(initializesRuntime);
            HasFinalizers = hasFinalizers;
            ReportTerminalExceptions = reportTerminalExceptions;
            Completion ??= completion;
            return [3];
        }
    }

    private sealed class FixedAsyncWrapperEmitter : IAsyncJSExportWrapperEmitter
    {
        public int Count { get; private set; }

        public byte[] Emit(
            MethodDefinitionModel method,
            JavaScriptAsyncMethodBinding binding,
            RuntimeInitializationPlan initialization,
            bool hasFinalizers,
            IFunctionIndexResolver functionIndices,
            EntityKey? argumentFactory,
            InteropImportPlan? interopImports)
        {
            Count++;
            return [4];
        }
    }

    private sealed class FixedAsyncHelperAppender : IAsyncJSExportHelperAppender
    {
        public int Count { get; private set; }

        public void Append(
            IList<WasmFunctionDefinition> functions,
            int importCount,
            IDictionary<string, int> indices,
            JavaScriptAsyncMethodBinding binding,
            ManagedAsyncBoundaryNames names,
            ManagedAsyncBoundaryKinds kinds,
            ICollection<ManagedBoundaryPlanEntry> boundaryEntries,
            AsyncTaskCompletionPlan completion,
            InteropImportPlan? interopImports = null)
        {
            Count++;
        }
    }

    private sealed class FixedFunctionTypeResolver : IManagedMethodFunctionTypeResolver
    {
        public WasmFunctionType Resolve(MethodDefinitionModel method) =>
            WasmFunctionType.Create(CliValueKind.I4);

        public WasmFunctionType Resolve(MethodInstanceModel method) =>
            WasmFunctionType.Create(CliValueKind.I4);
    }

    private sealed class FixedFunctionIndexResolver : IFunctionIndexResolver
    {
        public OptionalFunctionIndex ManagedThrowFunction => OptionalFunctionIndex.At(7);

        public ProgramNumber Resolve(FunctionAddress address) => throw new NotSupportedException();

        public int Resolve(InteropImportKey import) => Resolve(import.Method);

        public int Resolve(EntityKey method) => 0;
        public int Resolve(string method) => 0;
        public int Resolve(MethodInstanceModel method) => 0;
    }

    private sealed class FixedBoundaryBuilder : IManagedBoundaryPlanBuilder
    {
        public ManagedBoundaryPlanEntry Build(ManagedBoundaryPlanBuildRequest request) =>
            new(
                request.FunctionIndex,
                request.Functions[request.FunctionIndex - request.ImportedFunctionCount].Name,
                request.ExportName,
                request.Kind,
                request.IsOutwardFacing,
                ManagedBoundaryFailureDisposition.PropagateManagedException);
    }
}
