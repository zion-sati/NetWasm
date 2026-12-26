// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Elementwise;

public sealed class ElementwiseHazardTestEmitterTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CilOperand.BranchTarget Scalar = new(40);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    [Fact]
    public void OneArrayTwiceBranchesToTheScalarLoop()
    {
        var code = Emit(CliValueKind.I4, new SameArrayHazard(Argument(0), Argument(1)));

        Assert.Equal([Argument(0), Argument(1), new(0, 1, CilOperation.BranchIfEqual, Scalar)], code);
    }

    // The emitted test, run over addresses: a hazard is any distance under sixteen bytes either way, and none only when
    // the elements may not be one.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ElementsNearerThanAVectorBranchToTheScalarLoop(bool mayCoincide)
    {
        foreach (var (kind, size) in ((CliValueKind, int)[])[(CliValueKind.I4, 4), (CliValueKind.F8, 8)])
        {
            for (var elements = -3; elements <= 3; elements++)
            {
                var code = Emit(kind, new OverlapHazard(new(Argument(0), Int32, true), new(Argument(1), Int32, true), elements, mayCoincide));
                for (var bytes = -40; bytes <= 40; bytes++)
                {
                    var apart = bytes + elements * size;
                    var hazard = apart == 0 ? !mayCoincide : Math.Abs(apart) < 16;
                    Assert.Equal(hazard, Branches(code, 1000 + bytes, 1000));
                }
            }
        }
    }

    // A span's reference is the address itself; an array's first element is asked for.
    [Fact]
    public void OnlyAnArraysFirstElementIsAskedFor()
    {
        var code = Emit(CliValueKind.I4, new OverlapHazard(new(Argument(0), Int32, false), new(Argument(1), Int32, true), 0, true));

        Assert.Equal([CilOperation.LoadArgument, CilOperation.Call, CilOperation.ConvertNativeInt, CilOperation.LoadArgument,
            CilOperation.ConvertNativeInt, CilOperation.Subtract, CilOperation.StoreLocal], code[..7].Select(static instruction => instruction.Operation));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var emitter = new ElementwiseHazardTestEmitter(new Methods());
        Assert.Throws<ArgumentNullException>(() => new ElementwiseHazardTestEmitter(null!));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, [], Scalar));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(Code(CliValueKind.I4), null!, Scalar));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(Code(CliValueKind.I4), [], null!));
    }

    // Runs the code with the two arguments as addresses; whether it takes its branch.
    private static bool Branches(List<CilInstruction> code, long first, long second)
    {
        var stack = new Stack<long>();
        var local = 0L;
        foreach (var instruction in code)
        {
            long right;
            switch (instruction.Operation)
            {
                case CilOperation.LoadArgument: stack.Push(((CilOperand.Index)instruction.Operand).Value == 0 ? first : second); break;
                case CilOperation.LoadInt32: stack.Push(((CilOperand.ConstantI4)instruction.Operand).Value); break;
                case CilOperation.ConvertNativeInt: break;
                case CilOperation.StoreLocal: local = stack.Pop(); break;
                case CilOperation.LoadLocal: stack.Push(local); break;
                case CilOperation.Subtract: right = stack.Pop(); stack.Push(stack.Pop() - right); break;
                case CilOperation.Add: right = stack.Pop(); stack.Push(stack.Pop() + right); break;
                case CilOperation.BitwiseAnd: right = stack.Pop(); stack.Push(stack.Pop() & right); break;
                case CilOperation.CompareLessThanUnsigned: right = stack.Pop(); stack.Push((ulong)stack.Pop() < (ulong)right ? 1 : 0); break;
                case CilOperation.CompareGreaterThanUnsigned: right = stack.Pop(); stack.Push((ulong)stack.Pop() > (ulong)right ? 1 : 0); break;
                case CilOperation.BranchIfTrue: Assert.Equal(Scalar, instruction.Operand); return stack.Pop() != 0;
                default: Assert.Fail(instruction.Operation.ToString()); break;
            }
        }
        Assert.Fail("no branch");
        return false;
    }

    private static List<CilInstruction> Emit(CliValueKind kind, ElementwiseHazard hazard)
    {
        var code = Code(kind);
        new ElementwiseHazardTestEmitter(new Methods()).Emit(code, [hazard], Scalar);
        return code.Code;
    }

    private static ElementwiseVectorCode Code(CliValueKind kind) => new(new Methods(), kind,
        ImmutableArray.CreateBuilder<CliValueKind>(), ImmutableArray.CreateBuilder<CliTypeIdentity>(), null);

    private static CilInstruction Argument(int index) => new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(index));

    private sealed class Methods : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane)
        {
            var signature = MethodSignatureModel.Create(lane);
            return new(new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), "Vector", true, signature, 0),
                CliTypeIdentity.Named(Assembly, "", "Vectors", isValueType: false), [], signature);
        }
    }
}
