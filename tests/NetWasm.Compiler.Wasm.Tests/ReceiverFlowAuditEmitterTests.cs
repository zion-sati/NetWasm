// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Tests.Evaluation;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ReceiverFlowAuditEmitterTests
{
    private const int Receiver = 512;
    private const int ReceiverLocal = 3;
    private const int TypeIdLocal = 4;

    // Consecutive ids, a gap and a repeated id: 20, 21 and 24.
    [Theory]
    [InlineData(WasmTarget.Wasm32, 19, true)]
    [InlineData(WasmTarget.Wasm32, 20, false)]
    [InlineData(WasmTarget.Wasm32, 21, false)]
    [InlineData(WasmTarget.Wasm32, 22, true)]
    [InlineData(WasmTarget.Wasm64, 24, false)]
    [InlineData(WasmTarget.Wasm64, 25, true)]
    public void AReceiverTheAnalysisDidNotFindFails(WasmTarget target, int typeId, bool fails)
    {
        var layout = new RecordingLayoutProvider(WasmTargetLayout.For(target))
        {
            TypeIds = new Dictionary<string, int> { ["[Test]Test.A"] = 24, ["[Test]Test.B"] = 20, ["[Test]Test.C"] = 21 },
        };
        var site = Site() with
        {
            AuditedReceivers = [Type("A"), Type("B"), Type("C"), Type("A")],
            AuditMessage = "the call",
            AuditFailure = Method(),
        };
        var writer = new EmitterTestSupport.RecordingInstructionWriter();

        new ReceiverFlowAuditEmitter(layout, layout, layout, new KeyedDispatchEmitter(new ProgramNumberOrderer()))
            .Emit(writer, site, ReceiverLocal, TypeIdLocal, EmitterTestSupport.CreateFunctionIndexResolver());

        var failures = new List<(int Message, int TypeId)>();
        var run = new WasmEvaluator(writer.ToInstructions())
        {
            Call = (function, run) =>
            {
                Assert.Equal(30u, function);
                var actual = run.PopI32();
                failures.Add((run.PopI32(), actual));
            },
        };
        run.Write32(Receiver, typeId);
        run.SetAddress(ReceiverLocal, Receiver);
        run.Run();
        Assert.Equal(fails, run.Stopped);
        Assert.Equal(fails ? [(layout.GetStringLayout("the call").Address.Value, typeId)] : [], failures);
        Assert.Equal(typeId, run.I32(TypeIdLocal));
    }

    [Fact]
    public void ACallThatIsNotAuditedWritesNothing()
    {
        var layout = new RecordingLayoutProvider();
        var emitter = new ReceiverFlowAuditEmitter(layout, layout, layout, new KeyedDispatchEmitter(new ProgramNumberOrderer()));
        var audited = Site() with { AuditedReceivers = [Type("A")], AuditMessage = "the call", AuditFailure = Method() };
        var indices = EmitterTestSupport.CreateFunctionIndexResolver();
        var writer = new EmitterTestSupport.RecordingInstructionWriter();

        emitter.Emit(writer, Site(), ReceiverLocal, TypeIdLocal, indices);
        emitter.Emit(writer, audited with { AuditMessage = null }, ReceiverLocal, TypeIdLocal, indices);
        emitter.Emit(writer, audited with { AuditFailure = null }, ReceiverLocal, TypeIdLocal, indices);

        Assert.Empty(writer.ToInstructions());
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        var layout = new RecordingLayoutProvider();
        var dispatch = new KeyedDispatchEmitter(new ProgramNumberOrderer());
        Assert.Throws<ArgumentNullException>("layouts", () => new ReceiverFlowAuditEmitter(null!, layout, layout, dispatch));
        Assert.Throws<ArgumentNullException>("typeLayouts", () => new ReceiverFlowAuditEmitter(layout, null!, layout, dispatch));
        Assert.Throws<ArgumentNullException>("staticData", () => new ReceiverFlowAuditEmitter(layout, layout, null!, dispatch));
        Assert.Throws<ArgumentNullException>("keyedDispatch", () => new ReceiverFlowAuditEmitter(layout, layout, layout, null!));
        var emitter = new ReceiverFlowAuditEmitter(layout, layout, layout, dispatch);
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var indices = EmitterTestSupport.CreateFunctionIndexResolver();
        Assert.Throws<ArgumentNullException>("code", () => { emitter.Emit(null!, Site(), 0, 0, indices); });
        Assert.Throws<ArgumentNullException>("site", () => { emitter.Emit(writer, null!, 0, 0, indices); });
        Assert.Throws<ArgumentNullException>("functionIndices", () => { emitter.Emit(writer, Site(), 0, 0, null!); });
    }

    private static CliTypeIdentity Type(string name) =>
        CliTypeIdentity.Named(EmitterTestSupport.Assembly, "Test", name, isValueType: false);

    private static MethodInstanceModel Method()
    {
        var method = new FakeProgram().GetMethod(EmitterTestSupport.EntryKey);
        return new(method, Type("Type"), [], method.Signature);
    }

    private static DispatchCallSiteModel Site() => new("caller", 0, Method(), []);
}
