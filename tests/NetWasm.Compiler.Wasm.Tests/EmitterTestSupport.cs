// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Extensions.DependencyInjection;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.ManagedCallSites;

namespace NetWasm.Compiler.Wasm.Tests;

using StructuredMethod = NetWasm.Compiler.ControlFlow.Structured.StructuredMethod;

internal static class EmitterTestSupport
{
    // The production value frames: a boundary that converts no value gets no frame.
    internal static IJavaScriptValueFramePlanner ValueFramePlanner(RecordingLayoutProvider layouts) =>
        new JavaScriptValueFramePlanner(layouts);

    internal static IJavaScriptValueFrameEmitter ValueFrames(
        RecordingLayoutProvider layouts,
        IRuntimeImportResolver runtimeImports) =>
        new JavaScriptValueFrameEmitter(layouts, runtimeImports, new AddressInstructionEmitter(layouts),
            new JavaScriptNullableEmitter(layouts, layouts, new AddressInstructionEmitter(layouts)));

    private static readonly ConditionalWeakTable<
        InstructionEmissionRequest,
        RecordingInstructionWriter> Writers = [];

    internal sealed class RecordingInstructionWriter : IWasmInstructionWriter
    {
        private readonly List<WasmInstruction> _instructions = [];

        public void Write(WasmInstruction instruction)
        {
            ArgumentNullException.ThrowIfNull(instruction);
            _instructions.Add(instruction);
        }

        public byte[] ToArray()
        {
            var buffer = new WasmBinaryBuffer();
            var binary = new WasmBinaryWriter(buffer);
            var writer = new WasmInstructionWriter(binary);
            foreach (var instruction in _instructions)
            {
                writer.Write(instruction);
            }
            return new WasmBinarySnapshotReader(buffer).Read();
        }

        public ImmutableArray<WasmInstruction> ToInstructions() =>
            [.. _instructions];
    }

    internal static byte[] GetCodeBytes(InstructionEmissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Writers.TryGetValue(request, out var writer)
            ? writer.ToArray()
            : throw new InvalidOperationException(
                "Instruction test requests must use the recording instruction writer.");
    }

    // The request in a module whose runtime inlines allocate_object (O1 to O3).
    internal static InstructionEmissionRequest WithInlineObjectAllocation(InstructionEmissionRequest request)
    {
        var inlined = request with { Target = request.Target with { InlineObjectAllocation = true } };
        RegisterInstructionWriter(inlined, new RecordingInstructionWriter());
        return inlined;
    }

    // An object of known layout is allocated through allocate_object where the
    // runtime inlines it, and allocate elsewhere. allocate_object follows the
    // optional runtime imports, so its index depends on the module's import
    // selection, which the test selection narrows.
    internal static void AssertAllocatesKnownObject(InstructionEmissionRequest request)
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var symbol = request.Target.InlineObjectAllocation
            ? RuntimeImportSymbol.AllocateObject
            : RuntimeImportSymbol.Allocate;
        var selected = catalog.Resolve(symbol, request.Target.RuntimeImportSelection);
        Assert.Equal(
            request.Target.InlineObjectAllocation,
            catalog.Resolve(symbol) != selected);
        Assert.Contains(
            Assert.IsType<RecordingInstructionWriter>(GetCodeWriter(request)).ToInstructions(),
            instruction => instruction.Opcode == WasmOpcodes.Call &&
                instruction.Operand.UnsignedValue == (uint)selected);
    }

    internal static IWasmInstructionWriter GetCodeWriter(
        InstructionEmissionRequest request) =>
        Writers.TryGetValue(request, out var writer)
            ? writer
            : throw new InvalidOperationException(
                "Instruction test requests must use the recording instruction writer.");

    // The request with a proof, over its own one-instruction body, that its object
    // reference is non-null, writing to the same recorder; a stale proof describes
    // another snapshot of the body.
    internal static InstructionEmissionRequest WithNonNullProof(InstructionEmissionRequest request, bool stale)
    {
        var header = request.Header with { Instructions = [request.Instruction] };
        header = header with
        {
            ArrayBoundsProof = new(header.Instructions, header.Locals, header.LocalSignatureTypes, [])
            {
                NonNullOffsets = [request.Instruction.Offset],
            },
        };
        if (stale) header = header with { Instructions = [request.Instruction with { OriginalOffset = 123 }] };
        var proven = request with { Header = header };
        RegisterInstructionWriter(proven, (RecordingInstructionWriter)GetCodeWriter(request));
        return proven;
    }

    // The request with its instruction the call of the program as read at a site, writing to the same recorder.
    internal static InstructionEmissionRequest WithCallSite(InstructionEmissionRequest request, long site)
    {
        var keyed = request with { Instruction = request.Instruction with { CallSite = site } };
        RegisterInstructionWriter(keyed, (RecordingInstructionWriter)GetCodeWriter(request));
        return keyed;
    }

    internal static void RegisterInstructionWriter(
        InstructionEmissionRequest request,
        RecordingInstructionWriter writer)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(writer);
        Writers.Add(request, writer);
    }

    internal static void Emit(
        this InstructionCommandProvider provider,
        InstructionEmissionRequest request,
        IFunctionIndexResolver? functionIndices = null)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(request);
        var command = provider.Commands.SingleOrDefault(candidate =>
            candidate.Operation == request.Instruction.Operation) ??
            throw new InvalidOperationException(
                $"{provider.GetType().Name} does not own " +
                $"'{request.Instruction.Operation}'.");
        command.Emit(
            request,
            Writers.TryGetValue(request, out var writer)
                ? writer
                : throw new InvalidOperationException(
                    "Instruction test requests must use the recording instruction writer."),
            functionIndices ?? CreateFunctionIndexResolver());
    }

    internal static void Emit(
        this InstructionCommandProvider provider,
        InstructionEmissionRequest request,
        IWasmInstructionWriter code,
        IFunctionIndexResolver? functionIndices = null)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        var command = provider.Commands.SingleOrDefault(candidate =>
            candidate.Operation == request.Instruction.Operation) ??
            throw new InvalidOperationException(
                $"{provider.GetType().Name} does not own " +
                $"'{request.Instruction.Operation}'.");
        command.Emit(request, code, functionIndices ?? CreateFunctionIndexResolver());
    }

    public static ManagedWasmEmitter CreateManagedWasmEmitter<TLayouts>(
        FakeProgram program,
        IRuntimeIntrinsicRegistry intrinsics,
        TLayouts layouts,
        IWasmModuleEmitterFactory modules)
        where TLayouts : ITargetLayout, IValueLayoutProvider, ITypeLayoutProvider,
            IInstanceFieldLayoutProvider, IStaticFieldLayoutProvider,
            IStaticDataLayout, IMemberDescriptorLayout, IRuntimeObjectLayout,
            IRectangularArrayLayoutProvider,
            IManagedExceptionObjectProvider,
            ITypeDescriptorSource => new(
        program,
        program,
        program,
        program,
        program,
        program,
        intrinsics,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        modules);

    public static IServiceCollection AddWasmModuleEmission<TLayouts>(
        IServiceCollection services,
        FakeProgram program,
        IRuntimeIntrinsicRegistry intrinsics,
        TLayouts layouts)
        where TLayouts : ITargetLayout, IValueLayoutProvider, ITypeLayoutProvider,
            IInstanceFieldLayoutProvider, IStaticFieldLayoutProvider,
            IStaticDataLayout, IMemberDescriptorLayout, IRuntimeObjectLayout,
            IRectangularArrayLayoutProvider,
            IManagedExceptionObjectProvider,
        ITypeDescriptorSource => services.AddWasmModuleEmission(
        program,
        program,
        program,
        program,
        program,
        program,
        intrinsics,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts);

    public static WasmModuleEmissionResult EmitModule<TLayouts>(
        IWasmModuleEmitterFactory factory,
        FakeProgram program,
        IRuntimeIntrinsicRegistry intrinsics,
        TLayouts layouts,
        WasmEmissionRequest request)
        where TLayouts : ITargetLayout, IValueLayoutProvider, ITypeLayoutProvider,
            IInstanceFieldLayoutProvider, IStaticFieldLayoutProvider,
            IStaticDataLayout, IMemberDescriptorLayout, IRuntimeObjectLayout,
            IRectangularArrayLayoutProvider,
            IManagedExceptionObjectProvider,
        ITypeDescriptorSource => factory.Emit(
        program,
        program,
        program,
        program,
        program,
        program,
        intrinsics,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        layouts,
        request);

    public static IManagedBoundaryFailureDispositionResolver
        CreateBoundaryFailureDispositions() => new ManagedBoundaryFailurePolicy();

    public static IJavaScriptResultDescriptorSizeResolver CreateResultDescriptorSizes(
        RecordingLayoutProvider layouts) =>
        new JavaScriptResultDescriptorSizeResolver(layouts);

    public static IJavaScriptImportParameterTypeResolver CreateImportParameterTypes(
        RecordingLayoutProvider layouts) =>
        new JavaScriptImportParameterTypeResolver(layouts);

    public static ICilTypeIdentityResolver CreateTypeIdentities(FakeProgram program) =>
        new CilTypeIdentityResolver(program);

    public static ICilTypeOperandResolver CreateTypeOperands(FakeProgram program) =>
        new CilTypeOperandResolver(CreateTypeIdentities(program));

    public static IManagedCallSiteResolver CreateMethodOperands(FakeProgram program) =>
        new TestManagedCallSiteResolver(program, CreateTypeIdentities(program));

    public static IArgumentTypeResolver CreateArgumentTypes(FakeProgram program) =>
        new ArgumentTypeResolver(program);

    public static IArgumentSignatureTypeResolver CreateArgumentSignatureTypes(
        FakeProgram program) =>
        new ArgumentSignatureTypeResolver(CreateTypeIdentities(program));

    // The emitter's direct value load selection, as the composition root builds it, over the program's methods.
    public static DirectValueLoadSelector CreateDirectValueLoads(IMethodRepository methods) => new(
        new FrameAddressTracer(new FrameAddressUseClassifier(), new InstructionStackEffectResolver(methods)),
        new PendingWriteFinder());

    public static ValueFrameLayoutPlanner CreateValueFrameLayoutPlanner(
        FakeProgram program,
        RecordingLayoutProvider layouts) => new ValueFrameLayoutPlanner(
        program,
        program,
        layouts,
        layouts,
        CreateTypeOperands(program),
        CreateTypeIdentities(program),
        CreateArgumentTypes(program),
        CreateArgumentSignatureTypes(program),
        CreateDirectValueLoads(program),
            EmptyTransientAggregatePromotionPlanner.Instance,
            new SimdValueFrameSlotAlignmentResolver());

    public static IValueFrameAddressEmitter CreateValueFrameAddresses(
        RecordingLayoutProvider layouts) => new ValueFrameAddressEmitter(layouts);

    public static IFilterEnvironmentRootEmitter CreateFilterEnvironmentRoots(
        RecordingLayoutProvider layouts) => new FilterEnvironmentRootEmitter(
        layouts,
        CreateValueFrameAddresses(layouts),
        CreateAddressInstructions(layouts));

    public static IMethodFrameEntryEmitter CreateMethodFrameEntry(
        FakeProgram program,
        RecordingLayoutProvider layouts,
        IRuntimeImportResolver runtimeImports) => new MethodFrameEntryEmitter(
        layouts,
        layouts,
        runtimeImports,
        new StackTraceFrameEntryEmitter(runtimeImports),
        CreateValueFrameAddresses(layouts),
        CreateValueFrameEntry(program, layouts, runtimeImports),
        CreateFilterEnvironmentRoots(layouts),
        new ManagedByRefAggregateInitializationEmitter(layouts),
        new LandingPadRestoreEmitter(layouts, runtimeImports));

    public static IValueFrameEntryEmitter CreateValueFrameEntry(
        FakeProgram program, RecordingLayoutProvider layouts, IRuntimeImportResolver imports) =>
        new ValueFrameEntryEmitter(layouts, layouts, CreateArgumentSignatureTypes(program),
            imports, new RuntimeValueFrameAllocator(CreateAddressInstructions(layouts), imports), CreateValueFrameAddresses(layouts),
            new ValueFrameInitializationEmitter(layouts, layouts, CreateValueFrameAddresses(layouts)),
            new SmallValueCopyEmitter(new BulkValueCopyEmitter(layouts)),
            new ManagedAggregateValueInitializer(layouts));

    public static ITerminalBranchValueFrameEmitter CreateTerminalBranchValueFrames(
        FakeProgram program, RecordingLayoutProvider layouts, IRuntimeImportResolver imports) =>
        new TerminalBranchValueFrameEmitter(layouts, new StructuredConditionValueEmitter(layouts),
            CreateValueFrameEntry(program, layouts, imports), imports);

    public static IMethodFrameExitEmitter CreateMethodFrameExit(
        IRuntimeImportResolver runtimeImports) =>
            new MethodFrameExitEmitter(
                runtimeImports,
                new RuntimeValueFrameReleaser(runtimeImports),
                new StackTraceFrameExitEmitter(runtimeImports),
                new LazyRootFrameEmitter(new RecordingLayoutProvider(), runtimeImports));

    public static IAddressInstructionEmitter CreateAddressInstructions(
        RecordingLayoutProvider layouts) => new AddressInstructionEmitter(layouts);

    public static IOptionalFunctionIndexValidator CreateOptionalFunctionIndexValidator() =>
        new OptionalFunctionIndexValidator();

    public static IRuntimeCoreInitializer CreateRuntimeCoreInitializer(
        RecordingLayoutProvider layouts,
        IRuntimeImportResolver runtimeImports) => new RuntimeCoreInitializer(
            layouts,
            runtimeImports,
            CreateAddressInstructions(layouts));

    public static IEntryRuntimeInitializer CreateEntryRuntimeInitializer() => new EntryRuntimeInitializer();

    public static IRuntimeInitializerFunctionEmitter CreateRuntimeInitializerFunctionEmitter(
        RecordingLayoutProvider layouts,
        IRuntimeImportResolver runtimeImports) => new RuntimeInitializerFunctionEmitter(
            layouts,
            layouts,
            runtimeImports,
            CreateAddressInstructions(layouts),
            CreateRuntimeCoreInitializer(layouts, runtimeImports),
            new TypeObjectRegistrationEmitter(runtimeImports, CreateAddressInstructions(layouts)),
            new GeneratedFunctionWriterFactory());

    public static IReferenceComparisonEmitter CreateReferenceComparisons(
        RecordingLayoutProvider layouts) => new ReferenceComparisonEmitter(layouts);

    internal static readonly AssemblyIdentity Assembly = new("Test");

    // The assembly the vector types live in: a program's own type of a vector's name is a struct of its own.
    internal static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    internal static readonly EntityKey TypeKey = Key(0x02000001);
    internal static readonly EntityKey StringTypeKey = Key(0x02000002);
    internal static readonly EntityKey EntryKey = Key(0x06000001);
    internal static readonly EntityKey ConstructorKey = Key(0x06000002);
    internal static readonly EntityKey StringMethodKey = Key(0x06000003);
    internal static readonly EntityKey StringLengthKey = Key(0x06000004);
    internal static readonly EntityKey InstanceFieldKey = Key(0x04000001);
    internal static readonly EntityKey StaticFieldKey = Key(0x04000002);

    internal static StructuredMethodHeader Header(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return new StructuredMethodHeader(
            body.Method,
            body.MethodInstance,
            body.MaxStack,
            body.Locals,
            body.LocalSignatureTypes,
            body.Instructions);
    }
    internal static ImmutableDictionary<EntityKey, MethodRootMap> EmptyRootMaps(
        IEnumerable<EntityKey> methods) => methods.ToImmutableDictionary(
        method => method,
        method => new MethodRootMap(
            method,
            [],
            []));

    internal static StructuredMethod Structure(
        FakeProgram program,
        MethodDefinitionModel method,
        params CilInstruction[] instructions)
        => StructureWithLocals(program, method, [], instructions);

    internal static StructuredMethod StructureWithLocals(
        FakeProgram program,
        MethodDefinitionModel method,
        ImmutableArray<CliValueKind> locals,
        params CilInstruction[] instructions)
    {
        var body = new CilMethodBody(method, 3, locals, [.. instructions]);
        var graph =
            ((NetWasm.Compiler.ControlFlow.IControlFlowGraphBuilderFactory)
                new NetWasm.Compiler.ControlFlow.ControlFlowGraphBuilderFactory())
                .Create()
                .Build(body);
        var validated = new NetWasm.Compiler.ControlFlow.TypedStackValidatorFactory(
            new NetWasm.Compiler.ControlFlow.StackTypeCompatibilityValidator())
            .Create(program, program, program)
            .Validate(graph);
        return new ValidatedStructuredMethodBuilderFactory()
            .Create()
            .Build(validated);
    }

    internal static StructuredMethod Structure(FakeProgram program, CilMethodBody body)
    {
        var graph =
            ((NetWasm.Compiler.ControlFlow.IControlFlowGraphBuilderFactory)
                new NetWasm.Compiler.ControlFlow.ControlFlowGraphBuilderFactory())
                .Create()
                .Build(body);
        var validated = new NetWasm.Compiler.ControlFlow.TypedStackValidatorFactory(
            new NetWasm.Compiler.ControlFlow.StackTypeCompatibilityValidator())
            .Create(program, program, program)
            .Validate(graph);
        return new ValidatedStructuredMethodBuilderFactory()
            .Create()
            .Build(validated);
    }

    internal static StructuredMethod WithExceptionGroups(
        StructuredMethod method,
        params StructuredExceptionGroup[] groups) => method with
        {
            TopLevelExceptionGroups = [.. groups.Select(group => group.Id)],
            ExceptionGroups = groups.ToImmutableDictionary(group => group.Id),
        };

    internal static StructuredExceptionGroup ExceptionGroup(
        StructuredMethod method,
        int id,
        params StructuredExceptionClause[] clauses) => new(
        new StructuredExceptionGroupId(id),
        null,
        0,
        0,
        [],
        [.. clauses],
        [],
        null,
        null)
        {
            ProtectedBlocks = [],
        };

    internal static StructuredExceptionClause ExceptionClause(
        StructuredMethod method,
        CilExceptionRegionKind kind,
        bool hasFilterBody) =>
        new(
            kind,
            0,
            1,
            null,
            hasFilterBody ? 0 : null,
            StructuredSequence.Empty,
            hasFilterBody ? EntrySequence(method) : null)
        {
            HandlerBlock = method.EntryBlock,
            FilterBlock = hasFilterBody ? method.EntryBlock : null,
        };

    internal static StructuredSequence EntrySequence(StructuredMethod method) =>
        new([new StructuredCode(new StructuredBlockOccurrence(
            method.EntryBlock,
            StructuredBlockRole.Owner))]);

    internal static CilInstruction I(
        int offset,
        CilOperation operation,
        CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    internal static ImmutableArray<InstructionCommand> CreateInstructionCommands(
        Action<InstructionEmissionRequest> emit,
        IEnumerable<CilOperation>? operationsOwnedElsewhere = null)
    {
        var excluded = operationsOwnedElsewhere?.ToImmutableHashSet() ?? [];
        var families = InstructionFamilyCatalogFactory.CreateDefault();
        return
        [
            .. SupportedCil.Operations
                .Where(operation => !excluded.Contains(operation))
                .Select(operation => new InstructionCommand(
                    operation,
                    families.Resolve(operation),
                    (request, _) => emit(request))),
        ];
    }

    internal static EntityKey Key(int token) => new(Assembly, token);

    // Emitter tests plan the module's shared throw function at index 7.
    internal const int ManagedThrowFunction = 7;

    // A managed throw calls the shared throw function and never returns.
    internal static bool ContainsManagedThrow(IEnumerable<byte> code) =>
        CountManagedThrows(code) > 0;

    internal static int CountManagedThrows(IEnumerable<byte> code)
    {
        ReadOnlySpan<byte> call = [WasmOpcodes.Call, ManagedThrowFunction, WasmOpcodes.Unreachable];
        return code.ToArray().AsSpan().Count(call);
    }

    internal static int CountManagedThrows(IReadOnlyList<WasmInstruction> instructions) =>
        Enumerable.Range(0, Math.Max(0, instructions.Count - 1)).Count(index =>
            instructions[index].Opcode == WasmOpcodes.Call &&
            instructions[index].Operand.UnsignedValue == ManagedThrowFunction &&
            instructions[index + 1].Opcode == WasmOpcodes.Unreachable);

    internal static bool ContainsManagedThrow(IReadOnlyList<WasmInstruction> instructions) =>
        CountManagedThrows(instructions) > 0;

    // The same request in a program compiled for a collector with generations, which records its reference
    // stores, with a code writer of its own. Whether a program records is its module's to say.
    internal static InstructionEmissionRequest RecordingReferenceWrites(InstructionEmissionRequest request)
    {
        var recording = request with
        {
            Target = request.Target with
            {
                RuntimeImportSelection = request.Target.RuntimeImportSelection with { IncludeReferenceWriteBarrier = true },
            },
        };
        Writers.Add(recording, new RecordingInstructionWriter());
        return recording;
    }

    // The module's index of the write barrier's import.
    internal static uint RecordReferenceWriteImport(InstructionEmissionRequest request) =>
        (uint)WasmRuntimeImports.CreateCatalog().Resolve(
            RuntimeImportSymbol.RecordReferenceWrite, request.Target.RuntimeImportSelection);

    // Whether the instructions end with the record of a reference store at the address a local holds.
    internal static bool EndsWithRecordAt(
        InstructionEmissionRequest request, IReadOnlyList<WasmInstruction> instructions, uint addressLocal) =>
        instructions.Count >= 2 &&
        instructions[^2].Opcode == WasmOpcodes.LocalGet && instructions[^2].Operand.UnsignedValue == addressLocal &&
        instructions[^1].Opcode == WasmOpcodes.Call &&
        instructions[^1].Operand.UnsignedValue == RecordReferenceWriteImport(request);

    // A context whose instruction at offset 0 stores a call's result whole: an int, which local 7 holds.
    internal static MethodEmissionContext CallResultStoredWhole(MethodEmissionContext context, CliTypeIdentity valueType) => context with
    {
        StructResultLocals = NetWasm.Compiler.Wasm.Emission.StructResults.StructResultLocals.Sequential(7, [CliValueKind.I4]),
        CallResultLanes = CallResultLanePlan.Empty with
        {
            WholeStores = ImmutableDictionary<int, NetWasm.Compiler.Wasm.Emission.StructResults.StructResultShape>.Empty.Add(0, new(valueType,
                [new(0, 4, CliTypeIdentity.Primitive("i4", CliValueKind.I4), CliValueKind.I4)], 4)),
        },
    };

    // A context whose instruction at offset 0 stores a call's result whole, and whose aggregate projection (address-taken
    // or by-reference) owns that same store: a pairing the lane planner never makes.
    internal static MethodEmissionContext CallResultStoredWholeThroughProjection(MethodEmissionContext context,
        CliTypeIdentity valueType, bool addressTaken)
    {
        context = CallResultStoredWhole(context, valueType);
        return addressTaken
            ? context with
            {
                AddressTakenAggregatePromotions = new(AddressTakenAggregatePromotionPlan.Empty with
                {
                    Projections = ImmutableDictionary<int, AddressTakenAggregateProjection>.Empty
                        .Add(0, new(0, 0, 4, CliValueKind.I4)),
                }, ImmutableDictionary<int, ImmutableArray<int>>.Empty),
            }
            : context with
            {
                ManagedByRefAggregatePromotions = new(ManagedByRefAggregatePromotionPlan.Empty with
                {
                    Projections = ImmutableDictionary<int, ManagedByRefAggregateProjection>.Empty
                        .Add(0, new(0, 0, 4, CliValueKind.I4, false)),
                }, ImmutableDictionary<int, ImmutableArray<int>>.Empty),
            };
    }

    internal static MethodEmissionContext CreateMethodEmissionContext(
        int maxStack = 3)
    {
        var roots = new MethodRootMap(
            EntryKey,
            [],
            []);
        return new MethodEmissionContext(
            roots,
            0,
            0,
            WasmLocalLayoutPlanner.CreateEvaluationStack(0, maxStack),
            18,
            19,
            20,
            ImmutableDictionary<StructuredExceptionGroupId, int>.Empty,
            ImmutableDictionary<StructuredExceptionGroupId, int>.Empty,
            21,
            new ValueFrameLayout(
                0,
                [],
                [],
                [],
                []),
            22,
            FilterEnvironmentLayout.Empty,
            0,
            23,
            24,
            25,
            26,
            27,
            28)
        {
            ManagedThrowFunction = OptionalFunctionIndex.At(7),
        };
    }

    // With nonZero or nonOverflowing, the header holds the instruction and an
    // integer check proof that rules out that check for it.
    internal static InstructionEmissionRequest CreateInstructionRequest(
        CilOperation operation,
        IEnumerable<CliValueKind>? stack = null,
        CilOperand? operand = null,
        MethodEmissionContext? context = null,
        int maxStack = 3,
        bool nonZero = false,
        bool nonOverflowing = false)
    {
        var program = new FakeProgram();
        var writer = new RecordingInstructionWriter();
        var instruction = I(0, operation, operand);
        var proven = nonZero || nonOverflowing;
        var header = Header(new CilMethodBody(program.GetMethod(EntryKey), maxStack, [], proven ? [instruction] : []));
        if (proven)
        {
            header = header with
            {
                IntegerCheckProof = new(header.Instructions, nonZero ? [0] : [], nonOverflowing ? [0] : []),
            };
        }
        var request = new InstructionEmissionRequest(
            header,
            instruction,
            stack is null ? [] : [.. stack],
            context ?? CreateMethodEmissionContext(maxStack),
            CreateInstructionModuleTarget(program));
        Writers.Add(request, writer);
        return request;
    }

    internal static InstructionModuleTarget CreateInstructionModuleTarget(
        FakeProgram? program = null)
    {
        var indices = new FunctionIndexMap(
            ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty
                .Add(EntryKey, new(30))
                .Add(ConstructorKey, new(31)),
            [],
            [],
            []);
        return new(
            indices,
            new InteropImportPlan([], default, default, default, default),
            ModuleDataPlan.Empty,
            Lookups.Of(ImmutableDictionary<string, DispatchCallSiteModel>.Empty),
            Lookups.Of(ImmutableDictionary<string, TypeTestSiteModel>.Empty),
            Lookups.Whole(ImmutableDictionary<string, MethodInstanceModel>.Empty),
            Lookups.Whole<IReadOnlyList<CliTypeIdentity>>([CliTypeIdentity.Named(Assembly, "Test", "Callback", isValueType: false)]),
            StackTraceMethodPlan.Disabled,
            new RuntimeImportSelection(
                WasmModuleProfile.CoreApplication,
                IncludeTerminalExceptionReporter: true,
                IncludeFinalization: true),
            FinalizationPlan.Empty,
            ManagedCallSites: Lookups.Of(ImmutableDictionary<NetWasm.Compiler.Core.IntermediateRepresentation.Calls.ManagedCallSiteKey, NetWasm.Compiler.Core.IntermediateRepresentation.Calls.ManagedCallSite>.Empty),
            InstructionModulePlans.None);
    }

    internal static IFunctionIndexResolver CreateFunctionIndexResolver(
        FakeProgram? program = null,
        FunctionIndexMap? indices = null)
    {
        var actualProgram = program ?? new FakeProgram();
        return new FunctionIndexResolver(
            actualProgram,
            actualProgram,
            indices ?? CreateInstructionModuleTarget(actualProgram).FunctionIndices);
    }

    internal static WasmEmissionRequest CreateEmissionRequest(FakeProgram? program = null)
    {
        var actualProgram = program ?? new FakeProgram();
        var entry = actualProgram.GetMethod(EntryKey);
        var methods = ImmutableDictionary<EntityKey, StructuredMethod>.Empty.Add(
            EntryKey,
            Structure(
                actualProgram,
                entry,
                I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                I(1, CilOperation.Return)));
        return WasmEmissionRequest.Create(
            entry,
            methods,
            EmptyRootMaps(methods.Keys),
            [],
            ImmutableDictionary<string, EntityKey>.Empty);
    }

    internal static RuntimeIntrinsicEmissionRequest CreateRuntimeIntrinsicRequest(
        RuntimeIntrinsic intrinsic,
        IEnumerable<CliValueKind> stack,
        ImmutableArray<CliTypeIdentity> methodArguments = default,
        CliTypeIdentity? constrainedType = null)
    {
        var program = new FakeProgram();
        var values = stack.ToArray();
        var instruction = CreateInstructionRequest(
            CilOperation.Call,
            values,
            maxStack: Math.Max(values.Length, 1));
        var originalInstruction = instruction;
        var instructionWriter =
            (RecordingInstructionWriter)GetCodeWriter(originalInstruction);

        if (intrinsic is RuntimeIntrinsic.ComponentReallocate or RuntimeIntrinsic.ComponentFree)
        {
            var selection = instruction.Target.RuntimeImportSelection with
            {
                ModuleProfile = WasmModuleProfile.ComponentCoreModule,
            };

            instruction = instruction with
            {
                Context = instruction.Context with
                {
                    RuntimeImportSelection = selection,
                },
                Target = instruction.Target with
                {
                    RuntimeImportSelection = selection,
                },
            };
        }
        else if (intrinsic is RuntimeIntrinsic.EphemeronHandleCreate or
                RuntimeIntrinsic.EphemeronHandleGetKey or
                RuntimeIntrinsic.EphemeronHandleGetValue or
                RuntimeIntrinsic.EphemeronHandleSetTargetToNull or
                RuntimeIntrinsic.EphemeronHandleSetValue or
                RuntimeIntrinsic.EphemeronHandleRelease)
        {
            instruction = instruction with
            {
                Target = instruction.Target with
                {
                    RuntimeImportSelection = instruction.Target.RuntimeImportSelection with
                    {
                        IncludeEphemeronHandles = true,
                    },
                },
            };
        }
        else if (intrinsic == RuntimeIntrinsic.ReportDispatchMiss)
        {
            instruction = instruction with
            {
                Target = instruction.Target with
                {
                    RuntimeImportSelection = instruction.Target.RuntimeImportSelection with
                    {
                        IncludeDispatchMissReport = true,
                    },
                },
            };
        }
        else if (intrinsic == RuntimeIntrinsic.ReportUnobservedTaskException)
        {
            instruction = instruction with
            {
                Target = instruction.Target with
                {
                    RuntimeImportSelection = instruction.Target.RuntimeImportSelection with
                    {
                        IncludeUnobservedTaskReport = true,
                    },
                },
            };
        }
        else if (intrinsic == RuntimeIntrinsic.RandomSeed)
        {
            instruction = instruction with
            {
                Target = instruction.Target with
                {
                    RuntimeImportSelection = instruction.Target.RuntimeImportSelection with
                    {
                        IncludeRandomSeed = true,
                    },
                },
            };
        }
        else if (intrinsic == RuntimeIntrinsic.AllocateUninitializedArray)
        {
            instruction = instruction with
            {
                Target = instruction.Target with
                {
                    RuntimeImportSelection = instruction.Target.RuntimeImportSelection with
                    {
                        IncludeUninitializedArrays = true,
                    },
                },
            };
        }
        else if (intrinsic is RuntimeIntrinsic.ArraySetValue or RuntimeIntrinsic.ObjectClone)
        {
            instruction = instruction with
            {
                Target = instruction.Target with
                {
                    RuntimeImportSelection = instruction.Target.RuntimeImportSelection with
                    {
                        IncludeArraySetValue = intrinsic == RuntimeIntrinsic.ArraySetValue,
                        IncludeObjectClone = intrinsic == RuntimeIntrinsic.ObjectClone,
                    },
                },
            };
        }
        else if (intrinsic == RuntimeIntrinsic.ObjectClone)
        {
            instruction = instruction with
            {
                Target = instruction.Target with
                {
                    RuntimeImportSelection = instruction.Target.RuntimeImportSelection with
                    {
                        IncludeObjectClone = true,
                    },
                },
            };
        }
        if (!ReferenceEquals(instruction, originalInstruction))
        {
            RegisterInstructionWriter(instruction, instructionWriter);
        }
        var method = program.GetMethod(EntryKey);
        if (intrinsic == RuntimeIntrinsic.UnsafeAdd)
        {
            method = method with { Signature = MethodSignatureModel.Create(values[0], values) };
        }
        var instance = new MethodInstanceModel(
            method,
            CliTypeIdentity.Named(Assembly, "Test", "Type", isValueType: false),
            methodArguments.IsDefault ? [] : methodArguments,
            method.Signature);
        return new(
            new CallEmissionRequest(instruction, instance, 0, values.Length),
            intrinsic,
            constrainedType,
            WasmTargetLayout.Wasm32,
            CreateFunctionIndexResolver(program));
    }

    internal static IJavaScriptImportResultEmitter CreateJavaScriptImportResults(
        RecordingLayoutProvider layouts)
    {
        var runtimeImports = WasmRuntimeImports.CreateCatalog();
        var exceptions = new ImplicitExceptionEmitter(layouts);
        var addresses = CreateAddressInstructions(layouts);
        var functionIndices = new OptionalFunctionIndexValidator();
        var resultHandles = new JavaScriptResultHandleCapturer(runtimeImports);
        var stackLocals = new StackLocalResolver(layouts);
        var interopHandles = new InteropHandleReleaser(runtimeImports);
        var resultLengths = new JavaScriptResultLengthValidator(
            interopHandles,
            exceptions);
        var allocations = new AllocationResultValidator(
            addresses,
            exceptions);
        var emitters = new JavaScriptImportResultEmitterRegistry(
        [
            new(JavaScriptImportResultKind.String,
                new StringJavaScriptImportResultMarshaller(
                layouts,
                runtimeImports,
                exceptions,
                functionIndices,
                resultHandles,
                stackLocals,
                resultLengths,
                interopHandles,
                allocations,
                addresses)),
            new(JavaScriptImportResultKind.ByteArray,
                new ByteArrayJavaScriptImportResultMarshaller(layouts, runtimeImports, stackLocals,
                    new StagedValueArrayEmitter(layouts, layouts, layouts, runtimeImports, exceptions, addresses))),
            new(JavaScriptImportResultKind.HostObject,
                new HostObjectJavaScriptImportResultMarshaller(
                    layouts,
                    layouts,
                    runtimeImports,
                    functionIndices,
                    resultHandles,
                    stackLocals,
                    interopHandles,
                    allocations,
                    addresses,
                    new ObjectAllocationCallEmitter(addresses, new RuntimeImportCallEmitter(runtimeImports)))),
            new(JavaScriptImportResultKind.Scalar,
                new ScalarJavaScriptImportResultMarshaller(
                    layouts,
                    runtimeImports,
                    stackLocals)),
        ]);
        return new JavaScriptImportResultMarshaller(
            new JavaScriptImportResultKindResolver(),
            emitters);
    }

}

internal sealed class RecordingRootPublicationEmitter(
    Action<InstructionEmissionRequest, IWasmInstructionWriter, bool> emit) :
    IRootPublicationEmitter
{
    public RecordingRootPublicationEmitter(Action<InstructionEmissionRequest, bool> emit) :
        this((request, _, constructorCall) => emit(request, constructorCall))
    {
    }

    public RecordingRootPublicationEmitter(Action<InstructionEmissionRequest> emit) :
        this((request, _, _) => emit(request))
    {
    }

    public void Emit(
        InstructionEmissionRequest request,
        IWasmInstructionWriter code,
        bool constructorCall = false) => emit(request, code, constructorCall);
}

internal sealed class RecordingStackStorageAnchorEmitter(
    Action<InstructionEmissionRequest> emit) : IStackStorageAnchorEmitter
{
    public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code) => emit(request);
}

// Keeps no local in the caller's return buffer (ReturnBufferLocalFinderTests covers the rule).
internal sealed class NoReturnBufferLocal : NetWasm.Compiler.Wasm.Emission.Methods.IReturnBufferLocalFinder
{
    public NetWasm.Compiler.Wasm.Emission.Methods.ReturnBufferLocal? Find(StructuredMethod method, MethodRootMap roots) => null;
}

internal sealed class FakeIntrinsics : IRuntimeIntrinsicRegistry
{
    public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
    {
        intrinsic = RuntimeIntrinsic.StringLength;
        return method == StringLengthKey;
    }
}

internal sealed class EmptyTransientAggregatePromotionPlanner :
    ITransientAggregatePromotionPlanner
{
    public static EmptyTransientAggregatePromotionPlanner Instance { get; } = new();

    private EmptyTransientAggregatePromotionPlanner()
    {
    }

    public TransientAggregatePromotionPlan Create(StructuredMethod method) =>
        TransientAggregatePromotionPlan.Empty;
}

internal sealed class EmptyEnumStorageResolver : IEnumStorageResolver
{
    public ImmutableArray<EnumStorage> Resolve() => [];
}

// Values are valueSize bytes; zeroing a value takes stores up to 64 bytes and
// memory.fill above them.
internal sealed class RecordingLayoutProvider(
    WasmTargetLayout? target = null,
    int valueSize = 4,
    bool valuesHoldReferences = false) :
    ITargetLayout,
    IValueLayoutProvider,
    ITypeLayoutProvider,
    IInstanceFieldLayoutProvider,
    IStaticFieldLayoutProvider,
    IStaticDataLayout,
    IMemberDescriptorLayout,
    IRuntimeObjectLayout,
    IRectangularArrayLayoutProvider,
    IManagedExceptionObjectProvider,
    ITypeDescriptorSource,
    IEnumMetadataSource
{
    public EntityKey? ObjectRequest { get; private set; }
    public CliTypeIdentity? ObjectIdentityRequest { get; private set; }
    public EntityKey? FieldRequest { get; private set; }
    public EntityKey? StaticFieldRequest { get; private set; }
    public string? StringRequest { get; private set; }
    private readonly List<(int First, string Member)> _descriptors = [];

    public MethodInstanceModel? MethodDescriptorRequest { get; private set; }
    public FieldInstanceModel? FieldDescriptorRequest { get; private set; }

    public WasmTargetLayout Target { get; } = target ?? WasmTargetLayout.Wasm32;
    public int StringLengthOffset => 44;
    public int StringDataOffset => 48;
    public int ArrayLengthOffset => Target.ObjectHeaderSize;
    public int ArrayDataPointerOffset => WasmTargetLayout.Align(
        ArrayLengthOffset + WasmTargetLayout.SemanticLengthSize,
        Target.AddressSize);
    public int ArrayElementTypeIdOffset => ArrayDataPointerOffset + Target.AddressSize;
    public RectangularArrayLayout Provide() =>
        RectangularArrayLayout.Create(Target, ArrayElementTypeIdOffset);
    public ProgramNumber StringTypeId => new(ProgramNumberKind.Type, 13);
    public ProgramNumber TypeTypeId => new(ProgramNumberKind.Type, 14);
    public int DelegateTargetOffset => 4;
    public int DelegateMethodIdOffset => 8;
    public int DelegateInvocationListOffset => 12;
    public int DelegateInvocationCountOffset => 16;
    public ProgramNumber GetExceptionObject(ManagedExceptionKind kind) => new(ProgramNumberKind.ExceptionObject, 300 + (int)kind * 4);
    public int StaticDataEnd => 256;
    public ImmutableArray<TypeDescriptorLayout> TypeDescriptors =>
        [new(TypeKey, 9, 0, 16, [], null)];
    public ImmutableArray<ConstructedTypeDescriptorLayout> ConstructedTypeDescriptors => [];
    public ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors => [];
    public ImmutableArray<EnumMetadataLayout> EnumMetadata => [];
    public int StaticRootTableAddress => 200;
    public ImmutableArray<DataSegment> DataSegments => [];
    public int DeclaringTypeIdOffset => 24;
    public int RequiresDeclaringTypeOffset => 28;
    public ProgramNumber TypeTableAddress { get; init; } = new(ProgramNumberKind.TypeTable, 160);
    public IEntryLookup<string, ProgramNumber> TypeObjectAddresses { get; init; } = Lookups.NoEntries<string, ProgramNumber>();
    public ProgramNumber TypeObjectCacheAddress { get; init; }

    // Types the program lays out no object for.
    public ImmutableHashSet<string> TypesWithoutObjectLayout { get; init; } = [];

    public ImmutableArray<int> ObjectReferenceOffsets { get; init; } = [];

    public ObjectLayout GetObjectLayout(EntityKey type)
    {
        ObjectRequest = type;
        return new ObjectLayout(9, 16, ObjectReferenceOffsets);
    }

    // Type IDs by canonical name; other types read 9.
    public IReadOnlyDictionary<string, int> TypeIds { get; init; } = new Dictionary<string, int>();

    // Object sizes by canonical name; 16 for the rest.
    public IReadOnlyDictionary<string, int> ObjectSizes { get; init; } = new Dictionary<string, int>();

    public ObjectLayout GetObjectLayout(CliTypeIdentity type)
    {
        ObjectIdentityRequest = type;
        return new ObjectLayout(TypeIds.GetValueOrDefault(type.CanonicalName, 9),
            ObjectSizes.GetValueOrDefault(type.CanonicalName, 16), ObjectReferenceOffsets);
    }

    public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout)
    {
        layout = GetObjectLayout(type);
        return !TypesWithoutObjectLayout.Contains(type.CanonicalName);
    }

    public ValueLayout GetValueLayout(CliTypeIdentity type) =>
        new(type, valueSize, Math.Min(valueSize, 8),
            type.StackKind == CliValueKind.ManagedReference || valuesHoldReferences ? [0] : []);

    public FieldLayout GetFieldLayout(EntityKey field)
    {
        FieldRequest = field;
        return new FieldLayout(52);
    }

    public FieldLayout GetFieldLayout(FieldInstanceModel field) =>
        GetFieldLayout(field.Definition.Key);

    public StaticFieldLayout GetStaticFieldLayout(EntityKey field)
    {
        StaticFieldRequest = field;
        return new StaticFieldLayout(200);
    }

    public StaticFieldLayout GetStaticFieldLayout(FieldInstanceModel field) =>
        GetStaticFieldLayout(field.Definition.Key);

    public StringLayout GetStringLayout(string value)
    {
        StringRequest = value;
        return new StringLayout(220, 1, StringDataOffset);
    }

    public ProgramNumber GetDescriptorAddress(MethodInstanceModel method)
    {
        MethodDescriptorRequest = method;
        return new(ProgramNumberKind.MethodDescriptor, DescriptorAddress(method.CanonicalName, 224));
    }

    public ProgramNumber GetDescriptorAddress(FieldInstanceModel field)
    {
        FieldDescriptorRequest = field;
        return new(ProgramNumberKind.FieldDescriptor, DescriptorAddress(field.CanonicalName, 228));
    }

    // The first member asked for is at the first address, the others 8 bytes apart in the order they are asked for.
    private int DescriptorAddress(string member, int first)
    {
        if (!_descriptors.Contains((first, member))) _descriptors.Add((first, member));
        return first + 8 * _descriptors.Where(entry => entry.First == first).ToList().IndexOf((first, member));
    }
}

internal sealed class FakeProgram :
    ITypeRepository,
    ITypeDefinitionResolver,
    IFieldRepository,
    IMethodRepository,
    ISymbolFormatter,
    ITypeClassifier
{
    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
        GetTypeDefinition(identity.FullName == "System.String"
            ? StringTypeKey
            : TypeKey);

    public bool IsDelegateType(EntityKey type) => false;

    private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = new()
    {
        [EntryKey] = Method(EntryKey, TypeKey, "Run", true, CliValueKind.I4, CliValueKind.I4),
        [ConstructorKey] = Method(ConstructorKey, TypeKey, ".ctor", false, CliValueKind.Void),
        [StringMethodKey] = Method(
            StringMethodKey,
            TypeKey,
            "StringValue",
            true,
            CliValueKind.I4,
            CliValueKind.I4),
        [StringLengthKey] = Method(
            StringLengthKey,
            StringTypeKey,
            "get_Length",
            false,
            CliValueKind.I4),
    };

    public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(
        key,
        "Test",
        key == StringTypeKey ? "String" : "Type",
        false,
        [InstanceFieldKey, StaticFieldKey],
        [.. _methods.Keys]);

    public FieldDefinitionModel GetField(EntityKey key) => key == StaticFieldKey
        ? new(key, TypeKey, "Static", CliValueKind.I4, true)
        : new(key, TypeKey, "Instance", CliValueKind.I4, false);

    public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];

    public string Format(EntityKey key) =>
        key == StringTypeKey ? "System.String" : "Test.Type";

    public string Format(MethodDefinitionModel method) =>
        Format(method.DeclaringType) + "::" + method.Name;

    private static MethodDefinitionModel Method(
        EntityKey key,
        EntityKey declaringType,
        string name,
        bool isStatic,
        CliValueKind result,
        params CliValueKind[] parameters) => new(
            key,
            declaringType,
            name,
            isStatic,
            MethodSignatureModel.Create(result, parameters),
            1);
}
