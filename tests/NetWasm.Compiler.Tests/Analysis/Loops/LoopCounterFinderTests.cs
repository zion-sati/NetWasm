// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// A loop's counters: int or native int locals it writes once, as i = i + c or i - c with a constant c.
public sealed class LoopCounterFinderTests
{
    private static readonly LoopCounterFinder Finder = new();

    // Locals: 0 an int, 1 a native int, 2 a long, 3 an int.
    private static (CilOperation, CilOperand)[] Update(int local, CilOperation operation, int step, CilOperation? conversion = null) =>
    [
        Local(CilOperation.LoadLocal, local), Int(step), .. conversion is { } convert ? [Op(convert)] : Array.Empty<(CilOperation, CilOperand)>(),
        Op(operation), Local(CilOperation.StoreLocal, local),
    ];

    public static TheoryData<string> CountedShapes() =>
    [
        "an int counter that rises", "an int counter that falls", "a native counter widened", "a native counter widened unsigned",
        "a native counter not widened", "nops inside the update", "two counters",
    ];

    [Theory]
    [MemberData(nameof(CountedShapes))]
    public void FindsTheCounters(string shape)
    {
        (CilOperation, CilOperand)[] update = shape switch
        {
            "an int counter that rises" => Update(0, CilOperation.Add, 2),
            "an int counter that falls" => Update(0, CilOperation.Subtract, 3),
            "a native counter widened" => Update(1, CilOperation.Add, 4, CilOperation.ConvertNativeInt),
            "a native counter widened unsigned" => Update(1, CilOperation.Add, 4, CilOperation.ConvertNativeUInt),
            "a native counter not widened" => Update(1, CilOperation.Add, 4),
            "nops inside the update" => [Local(CilOperation.LoadLocal, 0), Op(CilOperation.Nop), Int(2), Op(CilOperation.Nop),
                Op(CilOperation.Add), Op(CilOperation.Nop), Local(CilOperation.StoreLocal, 0)],
            _ => [.. Update(3, CilOperation.Add, 1), .. Update(0, CilOperation.Subtract, 1)],
        };
        var (body, layout, back) = Loop(update);

        var counters = Finder.Find(body, layout, 1, back, ImmutableHashSet<(bool, int)>.Empty);

        LoopCounter[] expected = shape switch
        {
            "an int counter that rises" => [new(0, 1, 4, 2)],
            "an int counter that falls" => [new(0, 1, 4, -3)],
            "nops inside the update" => [new(0, 1, 7, 2)],
            "two counters" => [new(3, 1, 4, 1), new(0, 5, 8, -1)],
            "a native counter not widened" => [new(1, 1, 4, 4)],
            _ => [new(1, 1, 5, 4)],
        };
        Assert.Equal(expected, counters);
    }

    public static TheoryData<string> UncountedShapes() =>
    [
        "a counter written twice", "a counter whose address is taken", "a long counter", "an int counter widened",
        "a step of zero", "a step of int.MinValue", "a step from a local", "a counter multiplied", "a branch into the update",
        "an update from another local", "an update loaded before the head", "a store of a constant",
    ];

    [Theory]
    [MemberData(nameof(UncountedShapes))]
    public void ShapeHasNoCounter(string shape)
    {
        var addressed = ImmutableHashSet<(bool, int)>.Empty;
        (CilOperation, CilOperand)[] update = shape switch
        {
            "a counter written twice" => [.. Update(0, CilOperation.Add, 1), .. Update(0, CilOperation.Add, 1)],
            "a counter whose address is taken" => Update(0, CilOperation.Add, 1),
            "a long counter" => Update(2, CilOperation.Add, 1, CilOperation.ConvertInt64),
            "an int counter widened" => Update(0, CilOperation.Add, 1, CilOperation.ConvertNativeInt),
            "a step of zero" => Update(0, CilOperation.Add, 0),
            "a step of int.MinValue" => Update(0, CilOperation.Add, int.MinValue),
            "a step from a local" => [Local(CilOperation.LoadLocal, 0), Local(CilOperation.LoadLocal, 3), Op(CilOperation.Add),
                Local(CilOperation.StoreLocal, 0)],
            "a counter multiplied" => Update(0, CilOperation.Multiply, 2),
            "a branch into the update" => [To(CilOperation.BranchIfTrue, 4), .. Update(0, CilOperation.Add, 1)],
            "an update from another local" => [Local(CilOperation.LoadLocal, 3), Int(1), Op(CilOperation.Add), Local(CilOperation.StoreLocal, 0)],
            "an update loaded before the head" => [Int(1), Op(CilOperation.Add), Local(CilOperation.StoreLocal, 0)],
            _ => [Int(1), Local(CilOperation.StoreLocal, 0)],
        };
        if (shape == "a counter whose address is taken") addressed = [(false, 0)];
        var (body, layout, back) = Loop(update, before: shape == "an update loaded before the head" ? Local(CilOperation.LoadLocal, 0) : null);

        Assert.Empty(Finder.Find(body, layout, 1, back, addressed));
    }

    [Fact]
    public void ArgumentsAreRequired()
    {
        var (body, layout, back) = Loop(Update(0, CilOperation.Add, 1));
        var addressed = ImmutableHashSet<(bool, int)>.Empty;

        Assert.Throws<ArgumentNullException>(() => Finder.Find(null!, layout, 1, back, addressed));
        Assert.Throws<ArgumentNullException>(() => Finder.Find(body, null!, 1, back, addressed));
        Assert.Throws<ArgumentNullException>(() => Finder.Find(body, layout, 1, back, null!));
    }

    // do { update } while (local 3 != 0), its head at 1 after what goes before (a nop by default).
    private static (CilMethodBody Body, MethodBranchLayout Layout, int Back) Loop(
        (CilOperation, CilOperand)[] update, (CilOperation, CilOperand)? before = null)
    {
        (CilOperation Operation, CilOperand Operand)[] code =
        [
            before ?? Op(CilOperation.Nop), .. update, Local(CilOperation.LoadLocal, 3), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return),
        ];
        var owner = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000001), new(ValidationTestData.Assembly, 0x02000001),
            "Loop", true, MethodSignatureModel.Create(CliValueKind.Void), 0);
        var body = new CilMethodBody(owner, 3, [CliValueKind.I4, CliValueKind.NativeInt, CliValueKind.I8, CliValueKind.I4],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))]);
        return (body, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body), code.Length - 2);
    }
}
