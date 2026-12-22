// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class IntrinsicCallReaderTests
{
    private static readonly CilInstruction Called = Call(RuntimeIntrinsic.UnsafeAdd, UInt64Type, Address, Int);

    [Fact]
    public void ACallOfAnImplementedMethodIsRead()
    {
        var call = Read(Called, resolves: true, known: true);

        Assert.Same(((CilOperand.MethodInstance)Called.Operand).Value, call!.Value.Callee);
        Assert.Equal(RuntimeIntrinsic.UnsafeAdd, call.Value.Intrinsic);
    }

    [Fact]
    public void AnythingElseIsNot()
    {
        Assert.Null(Read(Called, resolves: false, known: true));
        Assert.Null(Read(Called, resolves: true, known: false));
        Assert.Null(Read(Called with { Operation = CilOperation.CallVirtual }, resolves: true, known: true));
    }

    [Fact]
    public void AnInstructionIsRequired() =>
        Assert.Throws<ArgumentNullException>("instruction", () => Read(null!, resolves: true, known: true));

    private static IntrinsicCall? Read(CilInstruction instruction, bool resolves, bool known) =>
        new IntrinsicCallReader(new Methods(resolves), new Intrinsics(known)).Read(instruction);

    private sealed class Methods(bool resolves) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            resolves ? ((CilOperand.MethodInstance)instruction.Operand).Value : null;
    }

    private sealed class Intrinsics(bool known) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.UnsafeAdd;
            return known;
        }
    }
}
