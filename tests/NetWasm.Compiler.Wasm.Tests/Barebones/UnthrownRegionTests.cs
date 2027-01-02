// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;
using static ExceptionRegionEmitterTests;

public sealed class UnthrownRegionTests
{
    // A finally is straight code between the protected code and what follows it, and no other handler is there.
    [Theory]
    [InlineData(CilExceptionRegionKind.Finally, true)]
    [InlineData(CilExceptionRegionKind.Fault, false)]
    [InlineData(CilExceptionRegionKind.Catch, false)]
    public void OnlyAFinallyFollowsCodeThatThrowsNothing(CilExceptionRegionKind kind, bool runs)
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider();
        var (protectedBody, handler, continuation) = (new StructuredSequence([]), new StructuredSequence([]), new StructuredSequence([]));
        var group = Group(0, 1, [new StructuredExceptionCode(protectedBody)],
            [Clause(kind, kind == CilExceptionRegionKind.Catch ? TypeKey : null, handler)], [Continuation(42, continuation)]);
        var method = WithGroups(Structure(program, program.GetMethod(EntryKey),
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(1, CilOperation.Return)), group);
        var code = new RecordingInstructionWriter();
        var visits = new List<StructuredSequence>();

        CreateEmitter(program, layouts, WasmRuntimeImports.CreateCatalog(), new NoProtectedCodeThrows()).Emit(
            code, method, new StructuredExceptionRegion(group.Id, null), CreateContext(group),
            Lookups.Of(CreateModuleData(group).ExceptionMetadata), (sequence, _, _, _, _) => visits.Add(sequence));

        Assert.Equal(runs ? [protectedBody, handler, continuation] : [protectedBody, continuation], visits);
        Assert.DoesNotContain(code.ToInstructions(), static instruction => instruction.Opcode is WasmOpcodes.TryTable or WasmOpcodes.Throw);
    }
}
