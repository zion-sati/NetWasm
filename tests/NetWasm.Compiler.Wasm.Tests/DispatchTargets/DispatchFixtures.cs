// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

// A dispatched call at offset 0, its targets, and actors that write a mark where the real one would write its code.
internal static class DispatchFixtures
{
    public const int ReceiverLocal = 40;

    public static CliTypeIdentity Reference(string name) => CliTypeIdentity.Named(Assembly, "Test", name, isValueType: false);

    public static CliTypeIdentity Value(string name) => CliTypeIdentity.Named(Assembly, "Test", name, isValueType: true);

    public static MethodInstanceModel Method(
        int token, CliTypeIdentity type, MethodSignatureModel signature, bool isStatic = false, bool isFinal = false) => new(
        new MethodDefinitionModel(Key(token), TypeKey, $"Method{token:x}", isStatic, signature, 1) { IsFinal = isFinal }, type, [], signature);

    public static CallEmissionRequest Request(MethodInstanceModel method, IEnumerable<CliValueKind> stack, int consumed,
        CilOperation operation = CilOperation.CallVirtual, bool named = true, DispatchCallSiteModel? site = null,
        MethodEmissionContext? context = null, int argumentBase = 0, FunctionIndexMap? indices = null)
    {
        var program = new FakeProgram();
        var target = CreateInstructionModuleTarget(program);
        return new(new(
            Header(new CilMethodBody(program.GetMethod(EntryKey), 4, [], []) { MethodInstance = named ? Caller() : null }),
            I(0, operation, new CilOperand.MethodInstance(method)) with { CallSite = 9 },
            [.. stack],
            context ?? CreateMethodEmissionContext(4),
            target with
            {
                DispatchCallSites = Lookups.Of(site is null
                    ? ImmutableDictionary<string, DispatchCallSiteModel>.Empty
                    : ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(site.Key, site)),
                FunctionIndices = indices ?? target.FunctionIndices,
            }), method, argumentBase, consumed);
    }

    public static MethodInstanceModel Caller()
    {
        var definition = new FakeProgram().GetMethod(EntryKey);
        return new(definition, Reference("Caller"), [], definition.Signature);
    }

    public static DispatchCallSiteModel Site(MethodInstanceModel declaration, params DispatchTargetModel[] targets) =>
        new(Caller().CanonicalName, 0, declaration, [.. targets]);

    public static DispatchCall Call(CallEmissionRequest request, bool returnsValue = false, int returnOffset = 0) =>
        new(request, ReceiverLocal, returnsValue, returnOffset);

    public static int Slot(CallEmissionRequest request, int slot, CliValueKind type, WasmTargetLayout? target = null) =>
        WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            request.Instruction.Context.StackLocals, slot, type, target ?? WasmTargetLayout.Wasm32);

    public static MethodEmissionContext ValueContext(int offset, bool lanes = false)
    {
        var context = CreateMethodEmissionContext(4);
        return context with
        {
            ValueLayout = context.ValueLayout with { TemporaryOffsets = ImmutableDictionary<int, int>.Empty.Add(0, offset) },
            CallResultLanes = !lanes ? context.CallResultLanes : CallResultLanePlan.Empty with
            {
                Calls = ImmutableDictionary<int, StructResultShape>.Empty.Add(0, new(Value("Pair"),
                    [new(0, 4, CliTypeIdentity.Primitive("i4", CliValueKind.I4), CliValueKind.I4)], 4)),
            },
        };
    }

    public static IFunctionIndexResolver Functions(params (MethodInstanceModel Method, uint Index)[] functions) =>
        CreateFunctionIndexResolver(indices: new FunctionIndexMap(
            functions.ToImmutableDictionary(item => item.Method.Definition.Key, item => new WasmFunctionIndex((int)item.Index)), [], [], []));

    public static void Mark(IWasmInstructionWriter code, int mark) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(mark)));

    // Marks 100 where the receiver is checked.
    public sealed class Receivers : IDispatchReceiverEmitter
    {
        public int Emit(CallEmissionRequest request, IWasmInstructionWriter code)
        {
            Mark(code, 100);
            return ReceiverLocal;
        }
    }

    // Marks 200 where the call is audited.
    public sealed class Audits : IReceiverFlowAuditEmitter
    {
        public (DispatchCallSiteModel Site, int Receiver, int TypeId)? Audited { get; private set; }

        public void Emit(IWasmInstructionWriter code, DispatchCallSiteModel site, int receiverLocal, int typeIdLocal,
            IFunctionIndexResolver functionIndices)
        {
            Audited = (site, receiverLocal, typeIdLocal);
            Mark(code, 200);
        }
    }

    // Marks 300 where a target runs.
    public sealed class Targets : IDispatchTargetEmitter
    {
        public List<(DispatchCall Call, DispatchTargetModel Target)> Emitted { get; } = [];

        public void Emit(DispatchCall call, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
        {
            Emitted.Add((call, target));
            Mark(code, 300);
        }
    }
}
