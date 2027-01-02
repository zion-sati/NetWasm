// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmTrapBranchSplitterTests
{
    private const byte Try = 0x06;
    private const byte Select = 0x1B;
    private const byte GlobalGet = 0x23;
    private const byte GlobalSet = 0x24;
    private const byte I32Load = 0x28;
    private const byte I32Store = 0x36;
    private const byte F64Gt = 0x64;
    private const byte F64Const = 0x44;
    private const byte I32GeU = 0x4F;
    private const byte I32And = 0x71;
    private const byte I32Or = 0x72;
    private const byte I32DivS = 0x6D;
    private const byte I32RemU = 0x70;
    private const byte I64DivS = 0x7F;
    private const byte I32WrapI64 = 0xA7;
    private const byte I32TruncF64U = 0xAB;
    private const byte I64TruncF64U = 0xB1;

    // (i32) -> (i32), and the throw helper's (i32) -> ().
    private static readonly (byte[], byte[])[] Types = [([I32], [I32]), ([I32], [])];
    // Locals 1 to 6, each an i32.
    private static readonly byte[] SixLocals = [0x01, 0x06, I32];
    // A shared throw: the helper's call with its argument, which never returns.
    private static readonly byte[] Throw = Code(Const(3), Op(Call, 0, Unreachable));

    private static readonly byte[] A = Code(Get(0), Get(1), Op(I32GeU));
    private static readonly byte[] B = Code(Get(2), Get(3), Op(I32GeU));
    private static readonly byte[] C = Code(Get(4), Op(I32Eqz));
    private static readonly byte[] D = Code(Get(5), Const(1), Op(I32LtS));

    // The checks of a two-dimensional access.
    [Fact]
    public void TwoJoinedChecksTakeABranchEach() =>
        Splits(1, Code(A, B, Op(I32Or, BrIf, 0)), Code(A, Op(BrIf, 0), B, Op(BrIf, 0)));

    // Checks joined in any nesting come apart in the order they ran.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NestedChecksAllComeApart(int shape)
    {
        var joined = shape switch
        {
            0 => Code(A, B, Op(I32Or), C, D, Op(I32Or, I32Or)),
            1 => Code(A, B, Op(I32Or), C, Op(I32Or), D, Op(I32Or)),
            _ => Code(A, B, C, D, Op(I32Or, I32Or, I32Or)),
        };

        Splits(3, Code(joined, Op(BrIf, 0)), Code(A, Op(BrIf, 0), B, Op(BrIf, 0), C, Op(BrIf, 0), D, Op(BrIf, 0)));
    }

    // One comparison is enough: the engine still materializes it to or it with a plain value. An or of plain values
    // takes the engine as many instructions as two branches, so it stays, by itself and beside a check.
    [Fact]
    public void AnOrOfPlainValuesStaysJoined()
    {
        var flags = Code(Get(4), Get(5), Op(I32Or));

        Splits(1, Code(Get(4), A, Op(I32Or, BrIf, 0)), Code(Get(4), Op(BrIf, 0), A, Op(BrIf, 0)));
        Splits(1, Code(A, Get(4), Op(I32Or, BrIf, 0)), Code(A, Op(BrIf, 0), Get(4), Op(BrIf, 0)));
        Splits(1, Code(flags, A, Op(I32Or, BrIf, 0)), Code(flags, Op(BrIf, 0), A, Op(BrIf, 0)));
        Stays(Code(flags, Op(BrIf, 0)));
        Stays(Code(A, B, Op(I32And), Get(4), Op(I32Or, BrIf, 0)));
    }

    [Fact]
    public void AFloatComparisonIsACheck()
    {
        var number = Op(F64Const, 0, 0, 0, 0, 0, 0, 0, 0);
        var greater = Code(number, number, Op(F64Gt));

        Splits(1, Code(greater, Get(1), Op(I32Or, BrIf, 0)), Code(greater, Op(BrIf, 0), Get(1), Op(BrIf, 0)));
    }

    // The first branch skips the second check, so that one may change nothing; the first check runs either way.
    [Fact]
    public void OnlyTheFirstCheckMayChangeState()
    {
        var tee = Code(Get(0), Tee(6), Get(1), Op(I32GeU));
        var loads = Code(Get(0), Op(I32Load, 2, 4), Get(1), Op(I32GeU));

        Splits(1, Code(tee, B, Op(I32Or, BrIf, 0)), Code(tee, Op(BrIf, 0), B, Op(BrIf, 0)));
        Splits(1, Code(A, loads, Op(I32Or, BrIf, 0)), Code(A, Op(BrIf, 0), loads, Op(BrIf, 0)));
        Stays(Code(A, tee, Op(I32Or, BrIf, 0)));
        Stays(Code(A, B, Op(I32Or), tee, Op(I32Or, BrIf, 0)));
    }

    // A statement between the checks belongs to neither.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AStatementBetweenTheChecksKeepsThemJoined(int statement)
    {
        var between = statement switch
        {
            0 => Code(Const(1), Set(6)),
            1 => Code(Const(1), Op(GlobalSet, 0)),
            _ => Code(Const(8), Const(1), Op(I32Store, 2, 0)),
        };

        Stays(Code(A, between, B, Op(I32Or, BrIf, 0)));
        Stays(Code(A, B, between, Op(I32Or, BrIf, 0)));
        Stays(Code(A, B, Op(I32Or), between, Op(BrIf, 0)));
    }

    // A check computed across a block, a call or a branch is not followed.
    [Fact]
    public void AValueFromABlockKeepsTheChecksJoined()
    {
        Stays(Code(A, Op(Block, I32, I32Const, 1, End, I32Or, BrIf, 0)));
        Stays(Code(A, B, Op(I32Or, Nop, BrIf, 0)));
        Stays(Code(Op(Block, I32), A, B, Op(I32Or, End, BrIf, 0)));
    }

    // Values the checks find on the stack stay there, as the joined branch left them.
    [Fact]
    public void ValuesUnderTheChecksStay() =>
        Splits(1, Code(Get(6), A, B, Op(I32Or, BrIf, 0), Set(6)), Code(Get(6), A, Op(BrIf, 0), B, Op(BrIf, 0), Set(6)));

    // Inside a loop, an if and a try, the label counts the blocks out to the throw.
    [Theory]
    [InlineData(Loop)]
    [InlineData(Block)]
    [InlineData(Try)]
    [InlineData(TryTable)]
    public void TheLabelNamesTheSameBlock(byte block)
    {
        // The write keeps a loop from leaving the checks as they are.
        byte[] open = [.. block == TryTable ? new byte[] { block, Empty, 0 } : [block, Empty], .. Get(6), .. Set(0)];

        Splits(1, Code(open, A, B, Op(I32Or, BrIf, 1, End)), Code(open, A, Op(BrIf, 1), B, Op(BrIf, 1, End)));
        Splits(1, Code(Get(6), Op(If, Empty, Else), A, B, Op(I32Or, BrIf, 1, End)),
            Code(Get(6), Op(If, Empty, Else), A, Op(BrIf, 1), B, Op(BrIf, 1, End)));
        // A block that ended no longer counts.
        Splits(1, Code(open, Op(End), A, B, Op(I32Or, BrIf, 0)), Code(open, Op(End), A, Op(BrIf, 0), B, Op(BrIf, 0)));
        Splits(1, Code(Op(Try, Empty, DelegateOp, 0), A, B, Op(I32Or, BrIf, 0)),
            Code(Op(Try, Empty, DelegateOp, 0), A, Op(BrIf, 0), B, Op(BrIf, 0)));
    }

    // The engine computes what a loop never changes once, before the loop: joined, that is one test an iteration.
    [Fact]
    public void ChecksTheLoopNeverChangesStayJoined()
    {
        Stays(InLoop(Code(A, B, Op(I32Or, BrIf, 1)), Write(6)));
        // Writes before and after the loop, and by a loop around it, leave its iterations alike.
        Stays(Code(Write(0), InLoop(Code(A, B, Op(I32Or, BrIf, 1))), Write(2)));
        Stays(InLoop(Code(Write(0), InLoop(Code(A, B, Op(I32Or, BrIf, 2))))));
        // So does choosing between two unchanged values.
        var chosen = Code(Get(0), Get(1), Get(2), Op(Select), Get(3), Op(I32GeU));
        Stays(InLoop(Code(A, chosen, Op(I32Or, BrIf, 1))));
    }

    // Only the checks the loop changes take a branch of their own, on whichever side of the or they stand.
    [Fact]
    public void AChangedCheckLeavesTheUnchangedOnesJoined()
    {
        var unchanged = Code(A, B, Op(I32Or));

        Splits(1, InLoop(Code(unchanged, C, Op(I32Or, BrIf, 1)), Write(4)),
            InLoop(Code(unchanged, Op(BrIf, 1), C, Op(BrIf, 1)), Write(4)));
        Splits(1, InLoop(Code(C, unchanged, Op(I32Or, BrIf, 1)), Write(4)),
            InLoop(Code(C, Op(BrIf, 1), unchanged, Op(BrIf, 1)), Write(4)));
        Splits(2, InLoop(Code(unchanged, C, D, Op(I32Or, I32Or, BrIf, 1)), Write(4)),
            InLoop(Code(unchanged, Op(BrIf, 1), C, Op(BrIf, 1), D, Op(BrIf, 1)), Write(4)));
    }

    // A local changes in a loop wherever the loop writes it: before the check, after it, by a tee and in a loop inside.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AWriteAnywhereInTheLoopChangesTheCheck(int place)
    {
        byte[] Around(byte[] checks) => place switch
        {
            0 => InLoop(Code(Write(2), checks)),
            1 => InLoop(checks, Write(2)),
            2 => InLoop(checks, Code(Const(1), Tee(2), Op(Drop))),
            _ => InLoop(checks, InLoop(Write(2))),
        };

        Splits(1, Around(Code(A, B, Op(I32Or, BrIf, 1))), Around(Code(A, Op(BrIf, 1), B, Op(BrIf, 1))));
    }

    // Memory can change without a write to a local, and what can trap must not run before the loop.
    [Fact]
    public void ACheckTheEngineCannotMoveOutTakesItsOwnBranch()
    {
        foreach (var value in new[]
        {
            Code(Get(0), Op(I32Load, 2, 4)), Code(Get(0), Get(1), Op(I32DivS)), Code(Get(0), Get(1), Op(I32RemU)),
            Code(Op(I64Const, 1, I64Const, 1, I64DivS, I32WrapI64)), Code(Op(F64Const, 0, 0, 0, 0, 0, 0, 0, 0, I32TruncF64U)),
            Code(Op(F64Const, 0, 0, 0, 0, 0, 0, 0, 0, I64TruncF64U, I32WrapI64)), Op(GlobalGet, 0),
        })
        {
            var check = Code(value, Get(1), Op(I32GeU));

            Splits(1, InLoop(Code(A, check, Op(I32Or, BrIf, 1))), InLoop(Code(A, Op(BrIf, 1), check, Op(BrIf, 1))));
        }
    }

    // A branch that a normal run takes keeps its joined condition: to a block with work after it, around a loop, and out
    // of the function.
    [Fact]
    public void ABranchToCodeThatRunsStaysJoined()
    {
        var joined = Code(A, B, Op(I32Or));

        Stays(Code(Op(Block, Empty), joined, Op(BrIf, 0, End)));
        Stays(Code(Op(Loop, Empty), joined, Op(BrIf, 0, End)));
        Stays(Code(Get(6), joined, Op(BrIf, 1, Drop)));
    }

    [Fact]
    public void EveryBodyIsSplitAndTheOthersStay()
    {
        var joined = InTrap(Code(A, B, Op(I32Or, BrIf, 0)));
        var plain = InTrap(Code(A, Op(BrIf, 0)));

        var result = Splitter().Split(Module(Types,
            [new(0, SixLocals, joined), new(0, SixLocals, plain), new(0, SixLocals, Code(joined, joined))], ("name", [1, 2])));

        Assert.Equal(3, result.Splits);
        var split = InTrap(Code(A, Op(BrIf, 0), B, Op(BrIf, 0)));
        Assert.Equal(Module(Types,
            [new(0, SixLocals, split), new(0, SixLocals, plain), new(0, SixLocals, Code(split, split))], ("name", [1, 2])), result.Module);
    }

    [Theory]
    [InlineData(".debug_line")]
    [InlineData("metadata.code.branch_hint")]
    [InlineData("sourceMappingURL")]
    public void ASectionOfCodeOffsetsIsRejected(string section) =>
        Assert.Throws<CompilerException>(() => Splitter().Split(Module(Types,
            [new(0, SixLocals, InTrap(Code(A, B, Op(I32Or, BrIf, 0))))], (section, []))));

    [Fact]
    public void TheEditorSplitsTheFileItReadsAndWritesTheResult()
    {
        var module = Module(Types, [new(0, SixLocals, InTrap(Code(A, B, Op(I32Or, BrIf, 0))))]);
        var files = new MemoryFiles { ["in.wasm"] = module };
        var editor = new WasmCoreModuleTrapBranchSplitEditor(files, files, Splitter());

        Assert.Equal(1, editor.Split("in.wasm", "out.wasm"));

        Assert.Equal(Splitter().Split(module).Module, files["out.wasm"]);
        Assert.Throws<ArgumentException>(() => editor.Split(" ", "out.wasm"));
        Assert.Throws<ArgumentException>(() => editor.Split("in.wasm", " "));
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleTrapBranchSplitEditor(null!, files, Splitter()));
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleTrapBranchSplitEditor(files, null!, Splitter()));
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleTrapBranchSplitEditor(files, files, null!));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var sections = new WasmOffsetSectionGuard();
        var planner = new WasmTrapBranchSplitPlanner();
        var rebuilder = new WasmCodeSectionRebuilder();
        Assert.Throws<ArgumentNullException>(() => new WasmTrapBranchSplitter(null!, planner, rebuilder));
        Assert.Throws<ArgumentNullException>(() => new WasmTrapBranchSplitter(sections, null!, rebuilder));
        Assert.Throws<ArgumentNullException>(() => new WasmTrapBranchSplitter(sections, planner, null!));
        Assert.Throws<ArgumentNullException>(() => Splitter().Split(null!));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, []));
        Assert.Throws<ArgumentNullException>(() => planner.Plan([], null!));
    }

    private static WasmTrapBranchSplitter Splitter() =>
        new WasmTrapBranchSplitter(new WasmOffsetSectionGuard(), new WasmTrapBranchSplitPlanner(), new WasmCodeSectionRebuilder());

    // block; code; return a value; end; throw: label 0 of the code is the block, after which only the throw runs.
    private static byte[] InTrap(byte[] code) => Code(Op(Block, Empty), code, Get(0), Op(Return, End), Throw);

    // A loop that ends after one iteration.
    private static byte[] InLoop(params byte[][] code) => Code(Op(Loop, Empty), Code(code), Op(End));

    private static byte[] Write(uint local) => Code(Const(1), Set(local));

    private static void Splits(int splits, byte[] joined, byte[] split)
    {
        var module = Module(Types, [new(0, SixLocals, InTrap(joined))]);

        var result = Splitter().Split(module);

        Assert.Equal(splits, result.Splits);
        Assert.Equal(Module(Types, [new(0, SixLocals, InTrap(split))]), result.Module);
    }

    private static void Stays(byte[] code)
    {
        var module = Module(Types, [new(0, SixLocals, InTrap(code))]);

        var result = Splitter().Split(module);

        Assert.Equal(0, result.Splits);
        Assert.Same(module, result.Module);
    }

    private sealed class MemoryFiles : Dictionary<string, byte[]>, IByteFileReader, IByteFileWriter
    {
        public byte[] Read(string path) => this[path];

        public void Write(string path, byte[] content) => this[path] = content;
    }
}
