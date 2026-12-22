// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A walk is a do-while that the instruction before its head falls into: after
// a return, a throw or the end of a handler, nothing reaches the head but its
// own back edge.
public sealed class CountedWalkTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.ManagedByReference(Int32);

    [Theory]
    [InlineData(CilOperation.Nop, true)]
    [InlineData(CilOperation.Return, false)]
    [InlineData(CilOperation.Throw, false)]
    [InlineData(CilOperation.Rethrow, false)]
    [InlineData(CilOperation.EndFinally, false)]
    [InlineData(CilOperation.EndFilter, false)]
    public void AWalkIsOneTheInstructionBeforeItsHeadFallsInto(CilOperation before, bool found) =>
        Assert.Equal(found ? 1 : 0, new CountedWalkFinder(new OperandMethods()).Find(Walk(before)).Count());

    // A program's own System.Runtime.CompilerServices.Unsafe, such as a polyfill, steps the address however it wrote, so
    // its Add makes no walk.
    [Fact]
    public void AProgramsOwnUnsafeAddMakesNoWalk() =>
        Assert.Empty(new CountedWalkFinder(new OperandMethods()).Find(Walk(CilOperation.Nop, Assembly)));

    [Fact]
    public void TheWalkUnrollerRequiresItsResolvers()
    {
        Assert.Throws<ArgumentNullException>(() => new WalkLoopUnroller(null!, new NoVectorMethods(), new IntegerFoldFinder(new AddressTakenVariableFinder()), true));
        Assert.Throws<ArgumentNullException>(() => new WalkLoopUnroller(new CountedWalkFinder(new OperandMethods()), null!, new IntegerFoldFinder(new AddressTakenVariableFinder()), true));
        Assert.Throws<ArgumentNullException>(() => new WalkLoopUnroller(new CountedWalkFinder(new OperandMethods()), new NoVectorMethods(), null!, true));
    }

    // The unrolled walk's copies of the body keep its instructions' call sites.
    [Fact]
    public void TheUnrolledWalkKeepsTheBodysCallSites()
    {
        var body = CallSiteStamps.Stamp(Walk(CilOperation.Nop));

        var unrolled = new WalkLoopUnroller(new CountedWalkFinder(new OperandMethods()), new MarkMethods(), new IntegerFoldFinder(new AddressTakenVariableFinder()), enabled: true).Rewrite(body);

        Assert.NotSame(body, unrolled);
        // sum's load, the element's load and the add are copied for each unrolled element.
        Assert.All(Enumerable.Range(1, 4).Where(static index => index != 2),
            index => Assert.True(CallSiteStamps.Copies(body, unrolled, index) > 1));
        Assert.All(Enumerable.Range(0, body.Instructions.Length), index => CallSiteStamps.Copies(body, unrolled, index));
    }

    // before, then do { sum += *p; p = ref Unsafe.Add(ref p, 1); n--; } while (n != 0),
    // with p in local 0, sum in local 1 and n in local 2.
    private static CilMethodBody Walk(CilOperation before, AssemblyIdentity? unsafeOwner = null)
    {
        CilInstruction[] code =
        [
            I(before),
            I(CilOperation.LoadLocal, new CilOperand.Index(1)), I(CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)), I(CilOperation.Add),
            I(CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(CilOperation.LoadLocal, new CilOperand.Index(0)), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(CilOperation.Call, new CilOperand.MethodInstance(UnsafeAdd(unsafeOwner))), I(CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(CilOperation.LoadLocal, new CilOperand.Index(2)), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(CilOperation.Subtract), I(CilOperation.StoreLocal, new CilOperand.Index(2)),
            I(CilOperation.LoadLocal, new CilOperand.Index(2)), I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
            I(CilOperation.Return),
        ];
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Walk", true,
            MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void)), 1);
        return new(method, 4, [CliValueKind.ManagedAddress, CliValueKind.I4, CliValueKind.I4],
            [.. code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })])
        {
            LocalSignatureTypes = [Reference, Int32, Int32],
        };
    }

    private static CilInstruction I(CilOperation operation, CilOperand? operand = null) =>
        new(0, 0, operation, operand ?? new CilOperand.None());

    // Unsafe.Add<int>(ref int, int).
    private static MethodInstanceModel UnsafeAdd(AssemblyIdentity? owner = null)
    {
        var signature = MethodSignatureModel.Create(Reference, Reference, Int32);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), "Add", true, signature, 1);
        return new(definition, CliTypeIdentity.Named(owner ?? new AssemblyIdentity(CoreLibrary.Name), "System.Runtime.CompilerServices", "Unsafe",
            isValueType: false), ImmutableArray.Create(Int32), signature);
    }

    private sealed class NoVectorMethods : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane) =>
            throw new InvalidOperationException("No vector loop method is resolved.");
    }

    private sealed class MarkMethods : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane) => UnsafeAdd();
    }

    private sealed class OperandMethods : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }
}
