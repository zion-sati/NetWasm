// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FinalValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FinalValues;

// What the final value actors read and refuse on their own; FinalValueLoopEliminatorTests runs them together.
public sealed class LoopFinalValueActorTests
{
    private static readonly SlotAccessReader Slots = new();

    [Fact]
    public void IterationHoldsWhatItStoresInValuesFromBeforeIt()
    {
        var method = LoopFixture.Method(SummingLoops.Rising(SummingLoops.Sum, static code => SummingLoops.Load(code, 1)));

        var stored = Reader("i4").Read(method, LoopFixture.Loop(method))!.Stored;

        Assert.Equal([(false, 0), (false, 1)], stored.Keys.Order());
        Assert.Equal((1, 1), (stored[(false, 0)].CoefficientOf((false, 0)), stored[(false, 0)].Constant));
        Assert.Equal((1, 1, 0), (stored[(false, 1)].CoefficientOf((false, 0)), stored[(false, 1)].CoefficientOf((false, 1)),
            stored[(false, 1)].Constant));
    }

    // A byte truncates what it is given, a long is wider, and a slot with no declared type may be either.
    [Theory]
    [InlineData("u4", true)]
    [InlineData("u1", false)]
    [InlineData("i8", false)]
    [InlineData(null, false)]
    public void OnlyIntsTakePart(string? type, bool read)
    {
        var method = LoopFixture.Method(SummingLoops.Rising(SummingLoops.Sum, static code => SummingLoops.Load(code, 1)));

        Assert.Equal(read, Reader(type).Read(method, LoopFixture.Loop(method)) is not null);
        // The bound alone is another type: the header is read before the rest.
        Assert.Equal(read, Reader("i4", argument: type).Read(method, LoopFixture.Loop(method)) is not null);
        // The header's are ints and the sum is not.
        Assert.Equal(read, Reader("i4", sum: type).Read(method, LoopFixture.Loop(method)) is not null);
    }

    [Fact]
    public void AnAddressTakenInsideTheLoopHasNoLinearValue()
    {
        var method = LoopFixture.Method(SummingLoops.Rising(static code => code.Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop),
            static code => SummingLoops.Load(code, 1)));

        Assert.Null(Reader("i4").Read(method, LoopFixture.Loop(method)));
    }

    // The header runs once more than the body, so what it stores is not an iteration's.
    [Fact]
    public void AHeaderThatStoresIsNotRead()
    {
        var method = LoopFixture.Method(SummingLoops.Counted(static code => SummingLoops.Constant(code, 0), 1,
            static code => code.Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreArgument, 1).Local(CilOperation.LoadArgument, 1),
            CilOperation.BranchIfLessThanSigned, SummingLoops.Sum, static code => SummingLoops.Load(code, 1)));

        Assert.Null(Reader("i4").Read(method, LoopFixture.Loop(method)));
    }

    // A sum of a local the loop changes itself, other than the counter, grows by a different amount each time.
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void ASumOfAChangingLocalIsNotPlanned(int other, bool kept)
    {
        var method = LoopFixture.Method(SummingLoops.Rising(code =>
        {
            SummingLoops.Sum(code, 2);
            code.Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, other == 2 ? 2 : 3).Op(CilOperation.Add)
                .Local(CilOperation.StoreLocal, 1);
        }, static code => SummingLoops.Load(code, 1)));
        var loop = LoopFixture.Loop(method);
        var planner = new LoopFinalValuePlanner(new LoopExitTestReader(new OperandPairReader(new IntegerConstantReader())), Slots,
            new LoopEntryConstantReader(Slots));

        Assert.Equal(kept, planner.Plan(method, loop, Reader("i4").Read(method, loop)!, static slot => slot == (false, 1)) is null);
    }

    [Fact]
    public void AValueOfManySlotsIsNotFollowed()
    {
        CilMethodBody Body(int terms)
        {
            var body = SummingLoops.Rising(code =>
            {
                code.Local(CilOperation.LoadLocal, 1);
                for (var local = 2; local <= terms; local++) code.Local(CilOperation.LoadLocal, local).Op(CilOperation.Add);
                code.Local(CilOperation.StoreLocal, 1);
            }, static code => SummingLoops.Load(code, 1));
            return body with
            {
                Locals = [.. Enumerable.Repeat(CliValueKind.I4, terms + 1)],
                LocalSignatureTypes = [.. Enumerable.Repeat(CliTypeIdentity.FromStackKind(CliValueKind.I4), terms + 1)],
            };
        }

        var largest = LoopFixture.Method(Body(LoopIterationReader.MaximumTerms));
        var larger = LoopFixture.Method(Body(LoopIterationReader.MaximumTerms + 1));

        Assert.NotNull(Reader("i4").Read(largest, LoopFixture.Loop(largest)));
        Assert.Null(Reader("i4").Read(larger, LoopFixture.Loop(larger)));
    }

    public static TheoryData<string, int?> Starts() => new()
    {
        { "constant", 3 }, { "last of two", 4 }, { "argument", null }, { "no store", null }, { "first instruction", null },
        { "two entries", null },
    };

    [Theory]
    [MemberData(nameof(Starts))]
    public void EntryConstantIsTheLastStoreBeforeTheLoop(string shape, int? expected)
    {
        var code = new CilBuilder();
        switch (shape)
        {
            case "constant": code.Op(CilOperation.LoadInt32, 3).Local(CilOperation.StoreLocal, 0).Op(CilOperation.Nop); break;
            case "last of two":
                code.Op(CilOperation.LoadInt32, 3).Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadInt32, 4).Local(CilOperation.StoreLocal, 0)
                    .Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 2);
                break;
            case "argument": code.Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 0); break;
            // The constant is pushed in the block before the one that stores it.
            case "first instruction":
                code.Op(CilOperation.LoadInt32, 3).Branch(CilOperation.Branch, "store").Label("store").Local(CilOperation.StoreLocal, 0);
                break;
            case "two entries":
                code.Op(CilOperation.LoadInt32, 3).Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadArgument, 1)
                    .Branch(CilOperation.BranchIfTrue, "test").Op(CilOperation.LoadInt32, 4).Local(CilOperation.StoreLocal, 0);
                break;
        }
        code.Branch(CilOperation.Branch, "test").Label("start").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0).Label("test").Local(CilOperation.LoadLocal, 0)
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfLessThanSigned, "start").Local(CilOperation.LoadLocal, 0).Return();
        var method = LoopFixture.Method(LoopFixture.Body(code));

        Assert.Equal(expected, new LoopEntryConstantReader(Slots).Read(method, LoopFixture.Loop(method), (false, 0)));
    }

    // 1 + 2 + ... + 99999 is over 32 bits, and the start's product is left out only when it is zero.
    [Theory]
    [InlineData(0, 23)]
    [InlineData(2, 25)]
    [InlineData(null, 25)]
    public void WriterLeavesOutTheProductOfAZeroStart(int? start, int instructions)
    {
        var values = new LoopFinalValues((false, 0), start, true, new(-1, -1, CilOperation.LoadArgument, new CilOperand.Index(0)), null, false,
            [new((false, 1), 1, LinearForm.Of(0))]);

        var code = new LoopFinalValueWriter().Write(values, 4);

        Assert.Equal(instructions, code.Count);
        var body = LoopFixture.Body(new CilBuilder().Return()) with { Locals = [.. Enumerable.Repeat(CliValueKind.I4, 6)] };
        body = body with
        {
            Instructions =
            [
                .. new[]
                {
                    new CilInstruction(-1, -1, CilOperation.LoadInt32, new CilOperand.ConstantI4(start ?? 0)),
                    new CilInstruction(-1, -1, CilOperation.StoreLocal, new CilOperand.Index(0)),
                }.Concat(code).Append(new(-1, -1, CilOperation.LoadLocal, new CilOperand.Index(1)))
                    .Append(new(-1, -1, CilOperation.Return, new CilOperand.None()))
                    .Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 }),
            ],
        };
        var from = start ?? 0;
        Assert.Equal(unchecked((int)((100000L * 99999 - from * (from - 1L)) / 2)), SummingLoops.Run(body, 100000, 0));
    }

    [Fact]
    public void RejectWhatIsMissing()
    {
        var method = LoopFixture.Method(SummingLoops.Rising(SummingLoops.Sum, static code => SummingLoops.Load(code, 1)));
        var loop = LoopFixture.Loop(method);
        var types = new Types("i4", "i4", "i4");
        var tests = new LoopExitTestReader(new OperandPairReader(new IntegerConstantReader()));
        var entries = new LoopEntryConstantReader(Slots);
        var iteration = new LoopIteration(new Dictionary<(bool, int), LinearForm>());

        Assert.Throws<ArgumentNullException>(() => new LoopIterationReader(null!, types));
        Assert.Throws<ArgumentNullException>(() => new LoopIterationReader(Slots, null!));
        Assert.Throws<ArgumentNullException>(() => Reader("i4").Read(null!, loop));
        Assert.Throws<ArgumentNullException>(() => Reader("i4").Read(method, null!));
        Assert.Throws<ArgumentNullException>(() => new LoopEntryConstantReader(null!));
        Assert.Throws<ArgumentNullException>(() => entries.Read(null!, loop, default));
        Assert.Throws<ArgumentNullException>(() => entries.Read(method, null!, default));
        Assert.Throws<ArgumentNullException>(() => new LoopFinalValuePlanner(null!, Slots, entries));
        Assert.Throws<ArgumentNullException>(() => new LoopFinalValuePlanner(tests, null!, entries));
        Assert.Throws<ArgumentNullException>(() => new LoopFinalValuePlanner(tests, Slots, null!));
        var planner = new LoopFinalValuePlanner(tests, Slots, entries);
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, loop, iteration, static _ => true));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(method, null!, iteration, static _ => true));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(method, loop, null!, static _ => true));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(method, loop, iteration, null!));
        Assert.Throws<ArgumentNullException>(() => new LoopFinalValueWriter().Write(null!, 0));
    }

    private static LoopIterationReader Reader(string? counter, string? argument = "i4", string? sum = "i4") =>
        new(Slots, new Types(counter, counter == "i4" ? argument : counter, sum));

    // The declared types of local 0, the arguments and every other local.
    private sealed class Types(string? counter, string? argument, string? sum) : ISlotDeclaredTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, (bool IsArgument, int Index) slot) =>
            (slot.IsArgument ? argument : slot.Index == 0 ? counter : sum) is { } name
                ? CliTypeIdentity.Primitive(name, name == "i8" ? CliValueKind.I8 : CliValueKind.I4)
                : null;
    }
}
