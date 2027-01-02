// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

// The array form and the copied index run on desktop in ConditionalLoopVectorizerTests; a span's element is read as the body
// read it, one before the counter.
public sealed class LastIterationCopyEmitterTests
{
    private static readonly CilInstruction Add = new(0, 0, CilOperation.Call, new CilOperand.None());

    [Theory]
    [InlineData(false, 1, 0)]
    [InlineData(true, 3, 2)]
    public void ASpansElementIsReadThroughItsIndexer(bool converts, int offset, int emitted)
    {
        var methods = new DesktopCilRunner();
        var code = new ElementwiseVectorCode(methods, CliValueKind.I4, ImmutableArray.CreateBuilder<CliValueKind>(), ImmutableArray.CreateBuilder<CliTypeIdentity>(), counter: 5);
        var element = new Element(Local(7), offset, I4, Span: new SpanIndexer(Add, converts ? I(CilOperation.ConvertNativeUInt) : null));
        var body = new GuardedBody([new LaneComparison(default, false, element, element)], [], new() { [9] = element }, [], [], CliValueKind.I4, ReadTo: 0, []);

        new LastIterationCopyEmitter(new Marks(methods)).Emit(code, body);

        CilOperation[] index = emitted == 0 ? [] : [CilOperation.LoadInt32, CilOperation.Add];
        CilOperation[] conversion = converts ? [CilOperation.ConvertNativeUInt] : [];
        Assert.Equal([CilOperation.LoadLocal, CilOperation.LoadLocal, .. index, .. conversion, CilOperation.Call, CilOperation.Call, CilOperation.LoadObject, CilOperation.StoreLocal],
            code.Code.Select(static instruction => instruction.Operation));
        Assert.Equal([7, 5, 9], code.Code.Select(static instruction => instruction.Operand).OfType<CilOperand.Index>().Select(static local => local.Value));
        Assert.Equal(emitted == 0 ? [] : [emitted], code.Code.Select(static instruction => instruction.Operand).OfType<CilOperand.ConstantI4>().Select(static constant => constant.Value));
        Assert.IsType<CilOperand.MethodInstance>(code.Code[^3].Operand);
    }

    // Desktop has no mark for a covered address; any method stands for it.
    private sealed class Marks(DesktopCilRunner methods) : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane) =>
            methods.Resolve(method == VectorLoopMethod.NonZeroAddress ? VectorLoopMethod.ArrayData : method, lane);
    }
}
