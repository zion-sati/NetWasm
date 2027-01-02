// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmHeldValuePlannerTests
{
    private const byte F32 = 0x7D;
    private const byte F64 = 0x7C;
    private const byte Select = 0x1B;
    private const byte GlobalGet = 0x23;
    private const byte I32Mul = 0x6C;
    private const byte I32RemU = 0x70;
    private const byte I64Add = 0x7C;
    private const byte I64ExtendI32U = 0xAD;
    private const byte I32WrapI64 = 0xA7;
    // What the fake writer writes in front of a loop.
    private const byte Entry = 0xEE;
    // Locals the planner may add: the value and, behind a guard, the address.
    private const uint H = 8;
    private const uint Address = 9;

    private const uint MinimumBytes = 65536;

    private static readonly byte[] Again = Code(Get(2), Op(BrIf, 0));

    private readonly Writer _writer = new();

    // sum[0] += b on every step: the loop starts with the load, so it moves in front.
    [Fact]
    public void ALoopThatStartsWithTheLoadLoadsOnceInFront()
    {
        var plan = Hold(
            Loops(Get(0), Get(0), Load(4), Get(1), Op(I32Add), Store(4), Again),
            Code(Op(Entry), Loops(Get(0), Get(0), Op(Drop), Get(H), Get(1), Op(I32Add), Tee(H), Store(4), Again)));

        Assert.Equal([I32], plan.Locals);
        var entry = Assert.Single(_writer.Entries);
        Assert.Equal(Get(0), entry.Base);
        Assert.Equal(Load(4), entry.Load);
        Assert.Equal(new(0x28, 4, false, true, I32, 4), entry.Access);
        Assert.Equal((H, WasmHeldValueGuard.None, 0u), (entry.Value, entry.Guard, entry.Address));
    }

    // Behind a branch, a store, a division or another load the loop may never reach the load, or throw first.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ALoadTheLoopMayNotReachIsGuarded(int before)
    {
        var front = before switch
        {
            0 => Code(Get(3), Op(BrIf, 1)),
            1 => Code(Get(0), Get(1), Store(8)),
            2 => Code(Get(1), Get(2), Op(I32RemU), Set(3)),
            _ => Code(Get(1), Load(0), Set(3)),
        };

        var plan = Hold(
            InBlock(Loops(front, Get(0), Get(0), Load(4), Get(1), Op(I32Add), Store(4), Again)),
            InBlock(Op(Entry), Loops(front, Get(0), Get(0), Op(Drop), Get(H), Get(1), Op(I32Add), Tee(H), Store(4), Again)));

        Assert.Equal([I32, I32], plan.Locals);
        var entry = Assert.Single(_writer.Entries);
        Assert.Equal((H, WasmHeldValueGuard.Memory32, Address), (entry.Value, entry.Guard, entry.Address));
    }

    [Fact]
    public void AMemoryWith64BitAddressesHasItsOwnGuardAndAddressLocal()
    {
        var plan = Hold(
            InBlock(Loops(Get(3), Op(BrIf, 1), Get(0), Get(0), Load(4), Store(4), Again)),
            InBlock(Op(Entry), Loops(Get(3), Op(BrIf, 1), Get(0), Get(0), Op(Drop), Get(H), Tee(H), Store(4), Again)), is64: true);

        Assert.Equal([I32, I64], plan.Locals);
        Assert.Equal(WasmHeldValueGuard.Memory64, Assert.Single(_writer.Entries).Guard);
    }

    // Kept traps: a value that needs a guard is not held, one the loop loads first or the code in front knows is, and the
    // value refused takes no local from the next one.
    [Fact]
    public void WithItsTrapsKeptALoopHoldsOnlyWhatNeedsNoGuard()
    {
        var guarded = InBlock(Loops(Get(3), Op(BrIf, 1), Get(0), Get(0), Load(4), Store(4), Again));

        Assert.Equal(0, Plan(guarded, keepsTraps: true).Held);
        Assert.Equal(1, Plan(Code(Get(0), Const(0), Store(4), guarded), keepsTraps: true).Held);
        Assert.Empty(_writer.Entries);

        var two = Plan(
            Loops(Get(0), Get(0), Load(4), Store(4), Get(0), Get(0), Load(8), Store(8), Again), keepsTraps: true);
        Assert.Equal((1, 1), (two.Held, two.Locals.Count));
        Assert.Equal(WasmHeldValueGuard.None, Assert.Single(_writer.Entries).Guard);
    }

    // A static field: its address is a constant, and the memory has it from its start on. A byte further it may not.
    [Theory]
    [InlineData(1024, 4, false, true)]
    [InlineData(65528, 4, false, true)]
    [InlineData(65529, 4, false, false)]
    [InlineData(65540, 0, false, false)]
    [InlineData(-4, 0, false, false)]
    [InlineData(-4, 8, false, false)]
    [InlineData(65528, 4, true, true)]
    [InlineData(65529, 4, true, false)]
    [InlineData(-4, 8, true, false)]
    public void APlaceThatMemoryAlwaysHasNeedsNoGuard(int address, int offset, bool is64, bool always)
    {
        var at = is64 ? Code([0x42, .. Signed(address)]) : Const(address);
        var code = InBlock(Loops(Get(3), Op(BrIf, 1), at, at, Load(offset), Store(offset), Again));

        var plan = Plan(code, is64);
        Assert.Equal((1, always ? 1 : 2), (plan.Held, plan.Locals.Count));
        Assert.Equal(always ? WasmHeldValueGuard.None : is64 ? WasmHeldValueGuard.Memory64 : WasmHeldValueGuard.Memory32, Assert.Single(_writer.Entries).Guard);
        Assert.Equal(always ? 1 : 0, Plan(code, is64, keepsTraps: true).Held);
    }

    // No memory reaches such an offset, and the guard's sum of it and the width would wrap to a small number that fits.
    [Theory]
    [InlineData(1UL << 62, 1)]
    [InlineData((1UL << 62) + 1, 0)]
    [InlineData(ulong.MaxValue - 3, 0)]
    public void AnOffsetTheGuardCannotAddUpIsNotHeld(ulong offset, int held)
    {
        var bytes = new List<byte>();
        for (; offset >= 0x80; offset >>= 7) bytes.Add((byte)(offset & 0x7F | 0x80));
        bytes.Add((byte)offset);
        var load = Code([0x28, 2, .. bytes]);
        var store = Code([0x36, 2, .. bytes]);

        Assert.Equal(held, Plan(InBlock(Loops(Get(3), Op(BrIf, 1), Get(0), Get(0), load, store, Again)), is64: true).Held);
    }

    // What does not trap, write or branch may come before the load that moves.
    [Fact]
    public void OnlyPureInstructionsBeforeTheLoadLetItMove()
    {
        var pure = Code(
            Op(Nop), Get(1), Get(2), Get(3), Op(Select), Set(5), Op(GlobalGet, 0), Op(Drop), Get(1), Tee(5), Op(Drop), Op(Block, Empty));

        Hold(Loops(pure, Get(0), Get(0), Load(0), Store(0), Op(End), Again),
            Code(Op(Entry), Loops(pure, Get(0), Get(0), Op(Drop), Get(H), Tee(H), Store(0), Op(End), Again)));

        Assert.Equal(WasmHeldValueGuard.None, Assert.Single(_writer.Entries).Guard);
    }

    // The code in front stored or loaded the place: the value goes to the local there.
    [Fact]
    public void AnAccessInFrontOfTheLoopGivesTheValue()
    {
        var loop = Loops(Get(0), Get(0), Load(4), Store(4), Again);
        var held = Loops(Get(0), Get(0), Op(Drop), Get(H), Tee(H), Store(4), Again);

        Hold(Code(Get(0), Const(0), Store(4), loop), Code(Get(0), Const(0), Tee(H), Store(4), held));
        Hold(Code(Get(0), Load(4), Set(5), loop), Code(Get(0), Load(4), Tee(H), Set(5), held));
        // A store beside the place, and a branch not taken, change nothing.
        Hold(InBlock(Get(0), Const(0), Store(4), Get(0), Const(1), Store(8), Get(3), Op(BrIf, 0), loop),
            InBlock(Get(0), Const(0), Tee(H), Store(4), Get(0), Const(1), Store(8), Get(3), Op(BrIf, 0), held));
        // The last of two.
        Hold(Code(Get(0), Const(0), Store(4), Get(0), Const(1), Store(4), loop),
            Code(Get(0), Const(0), Store(4), Get(0), Const(1), Tee(H), Store(4), held));

        Assert.Empty(_writer.Entries);
    }

    // Another store may have written the place since, a call may have, and where a block ends or an arm begins, a branch
    // may have gone round the access.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void AnAccessInFrontThatMayBeStaleGivesNone(int between)
    {
        var known = Code(Get(0), Const(0), Store(4));
        var front = between switch
        {
            0 => Code(known, Get(1), Const(1), Store(0)),
            1 => Code(known, Op(Call, 0)),
            2 => Code(Op(Block, Empty), Get(3), Op(BrIf, 0), known, Op(End)),
            3 => Code(known, Get(0), Const(1), Op(0x3A, 0, 5)),
            _ => Code(Get(3), Op(If, Empty), known, Op(Else), Op(End)),
        };

        Hold(Code(front, Loops(Get(0), Get(0), Load(4), Store(4), Again)),
            Code(front, Op(Entry), Loops(Get(0), Get(0), Op(Drop), Get(H), Tee(H), Store(4), Again)));
    }

    // The base's local is set in front of the loop: the access before the loop names the same place only after that.
    [Fact]
    public void ABaseSetInFrontIsTheLoopsBase()
    {
        var loop = Loops(Get(4), Get(4), Load(0), Store(0), Again);

        Hold(Code(Get(4), Const(0), Store(0), Get(0), Set(4), loop),
            Code(Get(4), Const(0), Store(0), Get(0), Set(4), Op(Entry), Loops(Get(4), Get(4), Op(Drop), Get(H), Tee(H), Store(0), Again)));
        _writer.Entries.Clear();
        Hold(Code(Get(0), Tee(4), Const(0), Store(0), loop),
            Code(Get(0), Tee(4), Const(0), Tee(H), Store(0), Loops(Get(4), Get(4), Op(Drop), Get(H), Tee(H), Store(0), Again)));
        Assert.Empty(_writer.Entries);
    }

    // Two spellings of one address, and the code that computes it once more in front.
    [Fact]
    public void AnAddressTheLoopComputesIsComputedInFront()
    {
        var one = Code(Get(0), Get(1), Const(2), Op(I32Mul), Op(I32Add));
        var other = Code(Get(1), Const(2), Op(I32Mul), Get(0), Op(I32Add));

        Hold(Loops(one, other, Load(0), Store(0), Again),
            Code(Op(Entry), Loops(one, other, Op(Drop), Get(H), Tee(H), Store(0), Again)));

        Assert.Equal(one, Assert.Single(_writer.Entries).Base);
    }

    // c[i, j] of a 64-bit memory: a 32-bit index, extended.
    [Fact]
    public void AnExtendedIndexIsPartOfAnAddress()
    {
        var address = Code(Get(0), Get(1), Op(I64ExtendI32U), Op(I64Add));

        Hold(Loops(address, address, Load(0), Store(0), Again),
            Code(Op(Entry), Loops(address, address, Op(Drop), Get(H), Tee(H), Store(0), Again)), is64: true);

        Assert.Equal(address, Assert.Single(_writer.Entries).Base);
    }

    // a[i - 1] of a 64-bit memory.
    [Fact]
    public void A64BitConstantIsPartOfAnAddress()
    {
        var address = Code(Get(0), Op(I64Const), Signed(-8), Op(I64Add));

        Hold(Loops(address, address, Load(0), Store(0), Again),
            Code(Op(Entry), Loops(address, address, Op(Drop), Get(H), Tee(H), Store(0), Again)), is64: true);

        Assert.Equal(address, Assert.Single(_writer.Entries).Base);
    }

    // An address a block leaves is not followed, so nothing says what it is.
    [Fact]
    public void AnAddressFromABlockIsNotHeld() =>
        Stays(Loops(Op(Block, I32), Get(0), Op(End), Tee(4), Get(4), Load(0), Store(0), Again));

    // The loop changes the base, or loads it, or computes it with an operation that can trap or that no address may
    // use, or too long a one.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void AnAddressThatMayNotBeComputedInFrontIsNotHeld(int kind)
    {
        var address = kind switch
        {
            0 => Get(3),
            1 => Code(Get(0), Load(0)),
            2 => Code(Get(0), Get(1), Op(I32RemU)),
            3 => Code(Get(0), Op(I32Eqz)),
            _ => Code([Get(0), .. Enumerable.Range(0, 9).Select(static _ => Code(Get(1), Op(I32Mul)))]),
        };

        Stays(Loops(address, Tee(4), Get(4), Load(0), Store(0), Const(1), Set(3), Again));
    }

    // Sixteen operations are the most.
    [Fact]
    public void ALongAddressIsHeldUpToItsLimit()
    {
        byte[] Address(int products) => Code([Get(0), .. Enumerable.Range(0, products).Select(static _ => Code(Get(1), Op(I32Mul)))]);
        var most = Code(Address(7), Op(I32WrapI64)); // 1 + 2 * 7 + 1

        Hold(Loops(most, Tee(4), Get(4), Load(0), Store(0), Again),
            Code(Op(Entry), Loops(most, Tee(4), Get(4), Op(Drop), Get(H), Tee(H), Store(0), Again)));
        Assert.Equal(most, Assert.Single(_writer.Entries).Base);
    }

    // Any store the pass cannot place beside the held one may write it.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void AnotherWriteInTheLoopKeepsTheLoads(int kind)
    {
        var write = kind switch
        {
            0 => Code(Get(1), Const(1), Store(0)),                                   // through another base
            1 => Code(Get(0), Const(1), Op(0x3A, 0, 7)),                             // i32.store8 of the last byte
            2 => Code(Get(0), Const(1), Store(1)),                                   // from three bytes before
            3 => Op(Call, 0),
            4 => Code(Get(0), Const(0), Const(4), Op(0xFC, 11, 0)),                  // memory.fill
            5 => Code(Get(1), Get(5), Op(0xFD, 11, 0, 0)),                           // v128.store
            6 => Code(Get(0), Const(1), Op(0x36, 0x42, 0, 4)),                       // the place in a memory named by its index
            _ => Code(Get(0), Const(4), Op(I32Add), Const(1), Store(0)),             // the place by another name
        };

        Stays(Loops(Get(0), Get(0), Load(4), Store(4), write, Again));
    }

    // A pointer that starts at the place and moves: only the first step's store through it is the place's.
    [Fact]
    public void AMovingPointerThatStartsAtThePlaceIsAnotherAddress() =>
        Stays(Code(Get(0), Set(3), Loops(
            Get(0), Get(0), Load(0), Store(0), Get(3), Const(1), Store(0), Get(3), Const(4), Op(I32Add), Set(3), Again)));

    // After a conditional that may have set the pointer to the place, in either arm, it is another address too.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APointerSetOnOnePathIsAnotherAddressAfterIt(bool inElse)
    {
        var set = Code(Get(0), Set(3));

        Stays(Loops(
            Get(0), Get(0), Load(0), Store(0),
            Get(1), Op(If, Empty), inElse ? Op(Else) : set, inElse ? set : [], Op(End),
            Get(3), Const(1), Store(0), Again));
        // In the other arm it is not the place's either.
        Stays(Loops(
            Get(0), Get(0), Load(0), Store(0),
            Get(1), Op(If, Empty), set, Op(Else), Get(3), Const(1), Store(0), Op(End), Again));
    }

    // Stores beside the place leave it held, and a load of its bytes in another width reads memory.
    [Fact]
    public void ApartStoresAndNarrowLoadsLeaveThePlaceHeld()
    {
        var beside = Code(Get(0), Const(1), Store(8), Get(0), Const(1), Op(0x3A, 0, 3), Get(0), Op(0x2D, 0, 4), Set(5));

        Hold(Loops(Get(0), Get(0), Load(4), Store(4), beside, Again),
            Code(Op(Entry), Loops(Get(0), Get(0), Op(Drop), Get(H), Tee(H), Store(4), beside, Again)));
    }

    // a[i - 2] and a[i - 1]: a negative constant is a distance too.
    [Fact]
    public void PlacesBelowTheirRootAreHeldEach()
    {
        var two = Code(Get(0), Const(-8), Op(I32Add));
        var one = Code(Get(0), Const(-4), Op(I32Add));

        var plan = Hold(
            Loops(two, two, Load(0), Store(0), one, one, Load(0), Store(0), Again),
            Code(Op(Entry), Op(Entry), Loops(
                two, two, Op(Drop), Get(H), Tee(H), Store(0), one, one, Op(Drop), Get(Address), Tee(Address), Store(0), Again)));

        Assert.Equal((2, 3), (plan.Held, plan.Locals.Count));
        Assert.Equal([WasmHeldValueGuard.None, WasmHeldValueGuard.Memory32], _writer.Entries.Select(static entry => entry.Guard));
    }

    // Each held value takes a register for the whole loop, so a loop holds four.
    [Fact]
    public void ALoopHoldsFourValues()
    {
        var steps = Enumerable.Range(0, 5).Select(static place => Code(Get(0), Get(0), Load(4 * place), Store(4 * place)));

        Assert.Equal(4, Plan(Loops([.. steps, Again])).Held);
    }

    // A step that skips the store, and both arms of a conditional, read the local.
    [Fact]
    public void EveryLoadAndStoreOfThePlaceUsesTheLocal()
    {
        byte[] Step(byte[] load, byte[] store) => Loops(
            Get(0), load, Op(If, Empty), Get(0), Get(1), store, Op(Else), Get(0), load, Set(5), Op(End), Again);

        Hold(Step(Load(0), Store(0)), Code(Op(Entry), Step(Code(Op(Drop), Get(H)), Code(Tee(H), Store(0)))));
    }

    // Two loops share the locals of a type; a loop that holds another type takes its own.
    [Fact]
    public void LoopsShareTheirLocals()
    {
        var plan = Plan(Code(
            Loops(Get(0), Get(0), Load(0), Store(0), Again),
            Loops(Get(1), Get(1), Load(0), Store(0), Again),
            Loops(Get(1), Get(1), Op(0x2B, 3, 0), Op(0x39, 3, 0), Again),
            Loops(Get(1), Get(1), Op(0x2A, 2, 0), Op(0x38, 2, 0), Again)));

        Assert.Equal(4, plan.Held);
        Assert.Equal([I32, F64, F32], plan.Locals);
        Assert.Equal([H, H, H + 1, H + 2], _writer.Entries.Select(static entry => entry.Value));
    }

    // Only a loop without a loop in it holds values. A block, a try and a try_table in it end before it does.
    [Fact]
    public void OnlyAnInnermostLoopHoldsValues()
    {
        var step = Code(Get(0), Get(0), Load(0), Store(0));
        var held = Code(Get(0), Get(0), Op(Drop), Get(H), Tee(H), Store(0));

        Hold(Loops(step, Op(Block, Empty), Op(End), Loops(step, Again), step, Again),
            Loops(step, Op(Block, Empty), Op(End), Op(Entry), Loops(held, Again), step, Again));
        Stays(Loops(step, Op(0x06, Empty), Op(End), Again));
        Stays(Loops(step, Op(TryTable, Empty, 0), Op(End), Again));
        Stays(Code(Op(0x06, Empty), Op(DelegateOp, 0)));
    }

    // Without a store the engine keeps the value itself, and without a load there is nothing to save.
    [Fact]
    public void ALoopThatOnlyLoadsOrOnlyStoresStays()
    {
        Stays(Loops(Get(0), Load(0), Set(5), Again));
        Stays(Loops(Get(0), Get(1), Store(0), Again));
        Stays(Loops(Get(0), Get(1), Store(0), Get(0), Load(4), Set(5), Again));
        Stays(Get(0));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new WasmHeldValuePlanner(null!));
        Assert.Throws<ArgumentNullException>(() => new WasmHeldValuePlanner(_writer).Plan(null!, [], 0, new(false, false, 0), false));
        Assert.Throws<ArgumentNullException>(() => new WasmHeldValuePlanner(_writer).Plan([], null!, 0, new(false, false, 0), false));
        Assert.Throws<ArgumentNullException>(() => new WasmHeldValuePlanner(_writer).Plan([], [], 0, null!, false));
    }

    private void Stays(byte[] code)
    {
        var plan = Plan(code);
        Assert.Equal((0, 0), (plan.Held, plan.Edits.Count));
        Assert.Empty(plan.Locals);
    }

    private WasmHeldValuePlan Hold(byte[] code, byte[] expected, bool is64 = false)
    {
        var plan = Plan(code, is64);
        Assert.Equal(expected, WasmBodyEditor.Apply([0, .. code, End], new(0, code.Length + 2), plan.Edits)[1..^1]);
        return plan;
    }

    private WasmHeldValuePlan Plan(byte[] code, bool is64 = false, bool keepsTraps = false)
    {
        byte[] body = [0, .. code, End];
        var instructions = new List<WasmBodyInstruction>();
        WasmBodyInstructionReader.Read(body, new WasmMergeRange(0, body.Length), instructions);
        return new WasmHeldValuePlanner(_writer).Plan(body, instructions, H, new(is64, IsShared: false, MinimumBytes), keepsTraps);
    }

    private static byte[] Loops(params byte[][] code) => Code(Op(Loop, Empty), Code(code), Op(End));

    private static byte[] InBlock(params byte[][] code) => Code(Op(Block, Empty), Code(code), Op(End));

    private static byte[] Load(int offset) => [0x28, 2, .. Unsigned((uint)offset)];

    private static byte[] Store(int offset) => [0x36, 2, .. Unsigned((uint)offset)];

    private sealed class Writer : IWasmHeldValueEntryWriter
    {
        public List<WasmHeldValueEntry> Entries { get; } = [];

        public byte[] Write(WasmHeldValueEntry entry)
        {
            Entries.Add(entry);
            return [Entry];
        }
    }
}
