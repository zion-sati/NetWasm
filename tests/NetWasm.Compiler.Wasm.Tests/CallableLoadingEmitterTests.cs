// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class CallableLoadingEmitterTests
{
    [Fact]
    public void LoadFunctionPushesCallableIndex()
    {
        var request = CreateInstructionRequest(
            CilOperation.LoadFunction,
            operand: new CilOperand.Entity(EntryKey));

        var emitter = CreateFunctionEmitter();
        LoadFunction(
            emitter,
            request,
            GetCodeWriter(request),
            CreateFunctionIndexResolver());

        Assert.Equal([CliValueKind.NativeInt], request.Stack);
        Assert.Contains(WasmOpcodes.I32Constant, GetCodeBytes(request));
    }

    [Fact]
    public void LoadVirtualFunctionTestsReceiverAndReplacesItWithCallableIndex()
    {
        var program = new FakeProgram();
        var caller = CreateMethodInstance(program);
        var site = new DispatchCallSiteModel(
            caller.CanonicalName,
            0,
            caller,
            [new DispatchTargetModel(caller.DeclaringType, caller)]);
        var instruction = I(
            0,
            CilOperation.LoadVirtualFunction,
            new CilOperand.Entity(EntryKey));
        var header = Header(new CilMethodBody(program.GetMethod(EntryKey), 3, [], [])
        {
            MethodInstance = caller,
        });
        var target = CreateInstructionModuleTarget(program) with
        {
            DispatchCallSites = Lookups.Of(ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(
                $"{caller.CanonicalName}@00000000",
                site)),
        };
        var code = new RecordingInstructionWriter();
        var request = new InstructionEmissionRequest(
            header,
            instruction,
            [CliValueKind.ManagedReference],
            CreateMethodEmissionContext(),
            target);

        var (emitter, _) = CreateVirtualFunctionEmitter();
        LoadVirtualFunction(
            emitter,
            request,
            code,
            CreateFunctionIndexResolver(program));

        Assert.Equal([CliValueKind.NativeInt], request.Stack);
        Assert.Contains(WasmOpcodes.If, code.ToArray());
        Assert.True(ContainsManagedThrow(code.ToArray()));
    }

    // A function load picks its function as a call picks its target, so in an audit build its receiver is checked
    // against the load's audited receivers before the type id picks the function.
    [Fact]
    public void AnAuditedVirtualFunctionLoadChecksItsReceiverBeforeItPicksTheFunction()
    {
        var program = new FakeProgram();
        var caller = CreateMethodInstance(program);
        var site = new DispatchCallSiteModel(
            caller.CanonicalName,
            0,
            caller,
            [new DispatchTargetModel(caller.DeclaringType, caller)])
        {
            BoundedTargets = true,
            AuditedReceivers = [caller.DeclaringType],
            AuditMessage = "audited",
            AuditFailure = caller,
        };
        var header = Header(new CilMethodBody(program.GetMethod(EntryKey), 3, [], [])
        {
            MethodInstance = caller,
        });
        var target = CreateInstructionModuleTarget(program) with
        {
            DispatchCallSites = Lookups.Of(ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(site.Key, site)),
        };
        var code = new RecordingInstructionWriter();
        var request = new InstructionEmissionRequest(
            header,
            I(0, CilOperation.LoadVirtualFunction, new CilOperand.Entity(EntryKey)),
            [CliValueKind.ManagedReference],
            CreateMethodEmissionContext(),
            target);
        var audits = new RecordingReceiverFlowAudits();

        var (emitter, _) = CreateVirtualFunctionEmitter(audits: audits);
        LoadVirtualFunction(emitter, request, code, CreateFunctionIndexResolver(program));

        Assert.Same(site, Assert.Single(audits.Sites));
        var opcodes = code.ToArray();
        Assert.InRange(Array.IndexOf(opcodes, WasmOpcodes.Drop), 0, Array.IndexOf(opcodes, WasmOpcodes.I32Load) - 1);
    }

    [Fact]
    public void ExposesVirtualFunctionLoadCommandThroughProviderContract()
    {
        var (_, provider) = CreateVirtualFunctionEmitter();

        var command = Assert.Single(provider.Commands);

        Assert.Equal(CilOperation.LoadVirtualFunction, command.Operation);
        Assert.Equal(InstructionFamily.CallsAndCallableLoading, command.Family);
    }

    [Fact]
    public void LoadsVirtualFunctionWithMemory64NullCheckAndCallableAddress()
    {
        var program = new FakeProgram();
        var caller = CreateMethodInstance(program);
        var site = new DispatchCallSiteModel(
            caller.CanonicalName,
            0,
            caller,
            [new DispatchTargetModel(caller.DeclaringType, caller)]);
        var instruction = I(
            0,
            CilOperation.LoadVirtualFunction,
            new CilOperand.Entity(EntryKey));
        var header = Header(new CilMethodBody(program.GetMethod(EntryKey), 3, [], [])
        {
            MethodInstance = caller,
        });
        var target = CreateInstructionModuleTarget(program) with
        {
            DispatchCallSites = Lookups.Of(ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(
                site.Key,
                site)),
        };
        var code = new RecordingInstructionWriter();
        var request = new InstructionEmissionRequest(
            header,
            instruction,
            [CliValueKind.ManagedReference],
            CreateMethodEmissionContext(),
            target);

        var (emitter, _) = CreateVirtualFunctionEmitter(WasmTarget.Wasm64);
        LoadVirtualFunction(
            emitter,
            request,
            code,
            CreateFunctionIndexResolver(program));

        Assert.Equal([CliValueKind.NativeInt], request.Stack);
        Assert.Contains(WasmOpcodes.I64EqualZero, code.ToArray());
        Assert.Contains(WasmOpcodes.I64ExtendI32Unsigned, code.ToArray());
    }

    [Fact]
    public void RejectsVirtualFunctionLoadWithoutMethodInstanceCaller()
    {
        var program = new FakeProgram();
        var instruction = I(
            0,
            CilOperation.LoadVirtualFunction,
            new CilOperand.Entity(EntryKey));
        var header = Header(new CilMethodBody(program.GetMethod(EntryKey), 3, [], []));
        var request = new InstructionEmissionRequest(
            header,
            instruction,
            [CliValueKind.ManagedReference],
            CreateMethodEmissionContext(),
            CreateInstructionModuleTarget(program));
        var code = new RecordingInstructionWriter();
        var (emitter, _) = CreateVirtualFunctionEmitter();

        var exception = Assert.Throws<InvalidOperationException>(() => LoadVirtualFunction(
            emitter,
            request,
            code,
            CreateFunctionIndexResolver(program)));

        Assert.Contains("method instance caller", exception.Message);
    }

    [Fact]
    public void RejectsVirtualFunctionLoadWithoutDispatchSite()
    {
        var program = new FakeProgram();
        var caller = CreateMethodInstance(program);
        var instruction = I(
            0,
            CilOperation.LoadVirtualFunction,
            new CilOperand.Entity(EntryKey));
        var header = Header(new CilMethodBody(program.GetMethod(EntryKey), 3, [], [])
        {
            MethodInstance = caller,
        });
        var request = new InstructionEmissionRequest(
            header,
            instruction,
            [CliValueKind.ManagedReference],
            CreateMethodEmissionContext(),
            CreateInstructionModuleTarget(program));
        var code = new RecordingInstructionWriter();
        var (emitter, _) = CreateVirtualFunctionEmitter();

        var exception = Assert.Throws<InvalidOperationException>(() => LoadVirtualFunction(
            emitter,
            request,
            code,
            CreateFunctionIndexResolver(program)));

        Assert.Contains("Missing virtual function-load site", exception.Message);
    }

    [Fact]
    public void RoutesEachOperationToItsDedicatedLoader()
    {
        var functions = new RecordingFunctionLoader();
        var virtualFunctions = new RecordingVirtualFunctionLoader();
        var emitter = new CallableLoadingEmitter(functions, virtualFunctions);

        var functionRequest = CreateInstructionRequest(CilOperation.LoadFunction);
        emitter.Commands
            .Single(command => command.Operation == functionRequest.Instruction.Operation)
            .Emit(
                functionRequest,
                GetCodeWriter(functionRequest),
                CreateFunctionIndexResolver());
        var virtualFunctionRequest = CreateInstructionRequest(
            CilOperation.LoadVirtualFunction,
            [CliValueKind.ManagedReference]);
        emitter.Commands
            .Single(command => command.Operation == virtualFunctionRequest.Instruction.Operation)
            .Emit(
                virtualFunctionRequest,
                GetCodeWriter(virtualFunctionRequest),
                CreateFunctionIndexResolver());

        Assert.Equal(1, functions.Loads);
        Assert.Equal(1, virtualFunctions.Loads);
    }

    private static FunctionLoadEmitter CreateFunctionEmitter()
    {
        var program = new FakeProgram();
        return new FunctionLoadEmitter(
            new RecordingLayoutProvider(),
            CreateMethodOperands(program),
            new NativeFunctionAddressEmitter(),
            new InstructionCommandFactory());
    }

    // These loads are not audited; ReceiverFlowAuditCompilationTests covers audited loads end to end.
    private sealed class NoReceiverFlowAudits : IReceiverFlowAuditEmitter
    {
        public void Emit(IWasmInstructionWriter code, DispatchCallSiteModel site, int receiverLocal, int typeIdLocal,
            IFunctionIndexResolver functionIndices)
        {
        }
    }

    // Writes a drop where the audit's check would go, and keeps the site it was given.
    private sealed class RecordingReceiverFlowAudits : IReceiverFlowAuditEmitter
    {
        public List<DispatchCallSiteModel> Sites { get; } = [];

        public void Emit(IWasmInstructionWriter code, DispatchCallSiteModel site, int receiverLocal, int typeIdLocal,
            IFunctionIndexResolver functionIndices)
        {
            Sites.Add(site);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Drop));
        }
    }

    private static (
        IVirtualFunctionLoader Loader,
        InstructionCommandProvider Provider) CreateVirtualFunctionEmitter(
            WasmTarget target = WasmTarget.Wasm32, IReceiverFlowAuditEmitter? audits = null)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var emitter = new VirtualFunctionLoadEmitter(
            layouts,
            new VirtualDispatchCasePlanner(layouts, new FakeIntrinsics(), new ProgramNumberOrderer()),
            new KeyedDispatchEmitter(new ProgramNumberOrderer()),
            new ImplicitExceptionEmitter(layouts),
            new InstructionCommandFactory(),
            audits ?? new NoReceiverFlowAudits());
        return (
            new[] { emitter }.Cast<IVirtualFunctionLoader>().Single(),
            new[] { emitter }.Cast<InstructionCommandProvider>().Single());
    }

    private static void LoadFunction<TLoader>(
        TLoader loader,
        InstructionEmissionRequest request,
        IWasmInstructionWriter code,
        IFunctionIndexResolver functionIndices)
        where TLoader : IFunctionLoader => loader.Load(
            request,
            code,
            functionIndices);

    private static void LoadVirtualFunction<TLoader>(
        TLoader loader,
        InstructionEmissionRequest request,
        IWasmInstructionWriter code,
        IFunctionIndexResolver functionIndices)
        where TLoader : IVirtualFunctionLoader => loader.Load(
            request,
            code,
            functionIndices);

    private static MethodInstanceModel CreateMethodInstance(FakeProgram program)
    {
        var method = program.GetMethod(EntryKey);
        return new MethodInstanceModel(
            method,
            CliTypeIdentity.Named(Assembly, "Test", "Type", isValueType: false),
            [],
            method.Signature);
    }

    private sealed class RecordingFunctionLoader : IFunctionLoader
    {
        public int Loads { get; private set; }

        public void Load(
            InstructionEmissionRequest request,
            IWasmInstructionWriter code,
            IFunctionIndexResolver functionIndices) => Loads++;
    }

    private sealed class RecordingVirtualFunctionLoader : IVirtualFunctionLoader
    {
        public int Loads { get; private set; }

        public void Load(
            InstructionEmissionRequest request,
            IWasmInstructionWriter code,
            IFunctionIndexResolver functionIndices) => Loads++;
    }
}
