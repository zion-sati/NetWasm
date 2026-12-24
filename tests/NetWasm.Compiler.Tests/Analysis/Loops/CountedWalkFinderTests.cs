// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// A counted walk's shape, one near-miss at a time. Both orders of its two steps are walked: the decrement
// anywhere in the body with the advance last, and the advance then the decrement.
public sealed class CountedWalkFinderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.ManagedByReference(Int32);
    private static readonly CilOperand None = new CilOperand.None();

    [Fact]
    public void RequiresItsMethodResolver() =>
        Assert.Throws<ArgumentNullException>(() => new CountedWalkFinder(null!));

    [Fact]
    public void AnAdvanceLastWalkLeavesItsDecrementAndNopsOutOfItsBody()
    {
        var walk = Assert.Single(Find(AdvanceLast()));

        Assert.Equal((1, 16, 0, 2), (walk.Head, walk.Back, walk.Reference, walk.Count));
        Assert.Equal(Int32, walk.Element);
        Assert.Equal(CilOperation.Call, walk.Advance.Operation);
        Assert.Equal(
            [CilOperation.LoadLocal, CilOperation.LoadLocal, CilOperation.LoadObject, CilOperation.Add, CilOperation.StoreLocal],
            walk.Body.Select(static instruction => instruction.Operation));
    }

    [Fact]
    public void AnAdvanceThenDecrementWalkIsFound()
    {
        var walk = Assert.Single(Find(DecrementLast()));

        Assert.Equal((1, 15, 0, 2), (walk.Head, walk.Back, walk.Reference, walk.Count));
        Assert.Equal(5, walk.Body.Length);
    }

    // Each part of `n = n - 1`, in both places it may stand.
    [Fact]
    public void ADecrementTakesOneFromTheCountAndStoresItBack()
    {
        CilInstruction[][] nearMisses =
        [
            [I(CilOperation.LoadArgument, Index(2)), One(), I(CilOperation.Subtract), Store(2)],
            [I(CilOperation.LoadLocal, None), One(), I(CilOperation.Subtract), Store(2)],
            [Load(3), One(), I(CilOperation.Subtract), Store(2)],
            [Load(2), I(CilOperation.LoadInt64, new CilOperand.ConstantI8(1)), I(CilOperation.Subtract), Store(2)],
            [Load(2), I(CilOperation.LoadInt32, None), I(CilOperation.Subtract), Store(2)],
            [Load(2), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), I(CilOperation.Subtract), Store(2)],
            [Load(2), One(), I(CilOperation.Add), Store(2)],
            [Load(2), One(), I(CilOperation.Subtract), I(CilOperation.StoreArgument, Index(2))],
            [Load(2), One(), I(CilOperation.Subtract), I(CilOperation.StoreLocal, None)],
            [Load(2), One(), I(CilOperation.Subtract), Store(3)],
        ];
        Assert.All(nearMisses, decrement =>
        {
            Assert.Empty(Find(AdvanceLast(decrement)));
            Assert.Empty(Find(DecrementLast(decrement)));
        });
    }

    [Fact]
    public void AnAdvanceLastWalkDecrementsOnce()
    {
        var code = AdvanceLast();

        Assert.Empty(Find([.. code[..7], .. Decrement(), .. code[7..]]));
    }

    // `ldloc n` before the branch, of a local that is an int32, and room for both steps.
    [Fact]
    public void TheCountIsAnInt32LocalTheBranchTests()
    {
        Assert.Empty(Find(Replace(AdvanceLast(), 15, I(CilOperation.LoadArgument, Index(2)))));
        Assert.Empty(Find(Replace(AdvanceLast(), 15, I(CilOperation.LoadLocal, None))));
        Assert.Empty(Find(Replace(AdvanceLast(), 15, Load(9))));
        Assert.Empty(Find(Replace(AdvanceLast(), 15, Load(4))));
        Assert.Empty(Find([I(CilOperation.Nop), .. Decrement(), Load(2), Back(), I(CilOperation.Return)]));
    }

    [Fact]
    public void TheBodyNeitherBranchesNorAddressesVariablesNorTouchesTheCountOrTheReference()
    {
        CilInstruction[] forbidden =
        [
            I(CilOperation.BranchIfFalse, new CilOperand.BranchTarget(17)),
            I(CilOperation.StoreArgument, Index(0)),
            I(CilOperation.LoadLocalAddress, Index(1)),
            I(CilOperation.LoadArgumentAddress, Index(0)),
            Load(2),
            Store(2),
            Store(0),
        ];
        Assert.All(forbidden, instruction => Assert.Empty(Find(Replace(DecrementLast(), 4, instruction))));
    }

    // An argument that has the count's number is another variable.
    [Fact]
    public void AnArgumentOfTheCountsNumberIsNotTheCount() =>
        Assert.Single(Find(Replace(DecrementLast(), 1, I(CilOperation.LoadArgument, Index(2)))));

    private static IEnumerable<CountedWalk> Find(CilInstruction[] code)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Walk", true,
            MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void)), 1);
        return new CountedWalkFinder(new OperandMethods()).Find(new(method, 4,
            [CliValueKind.ManagedAddress, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.I8],
            [.. code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })]));
    }

    // do { sum += *p; n--; nop; p = ref Unsafe.Add(ref p, 1); } while (n != 0), with p, sum and n in locals 0, 1 and 2.
    private static CilInstruction[] AdvanceLast(params CilInstruction[] decrement) =>
        [I(CilOperation.Nop), .. Sum(), .. decrement is [] ? Decrement() : decrement, I(CilOperation.Nop), .. Advance(),
            Load(2), Back(), I(CilOperation.Return)];

    private static CilInstruction[] DecrementLast(params CilInstruction[] decrement) =>
        [I(CilOperation.Nop), .. Sum(), .. Advance(), .. decrement is [] ? Decrement() : decrement,
            Load(2), Back(), I(CilOperation.Return)];

    private static CilInstruction[] Sum() =>
        [Load(1), Load(0), I(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)), I(CilOperation.Add), Store(1)];

    private static CilInstruction[] Decrement() => [Load(2), One(), I(CilOperation.Subtract), Store(2)];

    private static CilInstruction[] Advance() =>
        [Load(0), One(), I(CilOperation.Call, new CilOperand.MethodInstance(UnsafeAdd())), Store(0)];

    private static CilInstruction[] Replace(CilInstruction[] code, int at, CilInstruction instruction) =>
        [.. code[..at], instruction, .. code[(at + 1)..]];

    private static CilInstruction Load(int local) => I(CilOperation.LoadLocal, Index(local));

    private static CilInstruction Store(int local) => I(CilOperation.StoreLocal, Index(local));

    private static CilInstruction One() => I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1));

    private static CilInstruction Back() => I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1));

    private static CilOperand.Index Index(int value) => new(value);

    private static CilInstruction I(CilOperation operation, CilOperand? operand = null) => new(0, 0, operation, operand ?? None);

    // Unsafe.Add<int>(ref int, int).
    private static MethodInstanceModel UnsafeAdd()
    {
        var signature = MethodSignatureModel.Create(Reference, Reference, Int32);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), "Add", true, signature, 1);
        return new(definition, CliTypeIdentity.Named(new AssemblyIdentity(CoreLibrary.Name), "System.Runtime.CompilerServices",
            "Unsafe", isValueType: false), ImmutableArray.Create(Int32), signature);
    }

    private sealed class OperandMethods : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }
}
