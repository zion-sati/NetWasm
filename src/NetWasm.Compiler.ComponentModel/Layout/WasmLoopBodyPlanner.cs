// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

// A body instruction by where it starts in the module, where the next one starts, and its opcode (a prefixed
// instruction's prefix).
internal readonly record struct WasmBodyInstruction(int Offset, int Next, byte Opcode);

// A br_if that leaves a loop: its label and the value types it carries to its target.
internal sealed record WasmLoopExit(uint Label, WasmValueType[] Carried);

// What WasmLoopBodyWriter changes in one body, by the module offset of the instruction each change is at: the exits
// it writes as if arms, the copied back-edge tests it writes before an else or end, and the instructions from an
// offset up to another it leaves out.
internal sealed record WasmLoopBodyPlan(
    Dictionary<int, WasmLoopExit> Exits,
    Dictionary<int, byte[]> Insertions,
    Dictionary<int, int> Removals,
    WasmLoopBranchLayoutCounts Counts);

/// <summary>
/// Finds, in one function body, the two shapes <see cref="WasmLoopBranchLayout"/> lays out: each br_if whose target
/// lies outside a loop that encloses it, and each loop whose body ends in a two-armed if followed by a short
/// straight-line test and br_if 0. It reads the body once, keeping only the enclosing blocks.
/// </summary>
internal sealed class WasmLoopBodyPlanner
{
    // The longest back-edge test, in bytes before its br_if, copied into both arms of a loop's last if: half a fetch
    // line. A test that decides the next iteration compares a few locals and constants, an f64 constant taking 9
    // bytes; a longer tail is loop work that wasm-opt sank into the test, which copying would only duplicate.
    public const int MaxCopiedTestBytes = 32;

    private const byte Unreachable = 0x00;
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Else = 0x05;
    private const byte Try = 0x06;
    private const byte Throw = 0x08;
    private const byte Rethrow = 0x09;
    private const byte ThrowRef = 0x0A;
    private const byte End = 0x0B;
    private const byte Br = 0x0C;
    private const byte BrIf = 0x0D;
    private const byte BrTable = 0x0E;
    private const byte Return = 0x0F;
    private const byte ReturnCall = 0x12;
    private const byte ReturnCallIndirect = 0x13;
    private const byte ReturnCallRef = 0x15;
    private const byte Delegate = 0x18;
    private const byte TryTable = 0x1F;
    private const byte BrOnNull = 0xD5;
    private const byte BrOnNonNull = 0xD6;
    private const byte EmptyBlockType = 0x40;
    private const byte FunctionFrame = 0;

    private readonly byte[] _module;
    private readonly IReadOnlyList<WasmFunctionSignature> _types;
    private readonly WasmTrapTargets _traps;
    private readonly List<Frame> _frames = [];
    private readonly Dictionary<int, WasmLoopExit> _exits = [];
    private readonly Dictionary<int, byte[]> _insertions = [];
    private readonly Dictionary<int, int> _removals = [];
    private WasmLoopBranchLayoutCounts _counts;

    private WasmLoopBodyPlanner(byte[] module, IReadOnlyList<WasmFunctionSignature> types, WasmTrapTargets traps)
    {
        _module = module;
        _types = types;
        _traps = traps;
    }

    public static WasmLoopBodyPlan Plan(
        byte[] module,
        IReadOnlyList<WasmBodyInstruction> instructions,
        WasmFunctionSignature signature,
        IReadOnlyList<WasmFunctionSignature> types)
    {
        var planner = new WasmLoopBodyPlanner(module, types, WasmTrapTargets.Of(instructions));
        planner._frames.Add(new Frame(FunctionFrame, signature.Results, signature.Results.Length == 0, -1, -1));
        var previous = FunctionFrame;
        for (var index = 0; index < instructions.Count; index++)
        {
            if (planner._frames.Count == 0)
                throw WasmMergeRead.Invalid("a function body holds instructions after its end");
            planner.Visit(instructions[index], index, previous);
            previous = instructions[index].Opcode;
        }
        if (planner._frames.Count != 0) throw WasmMergeRead.Invalid("a function body ends inside a block");
        return new(planner._exits, planner._insertions, planner._removals, planner._counts);
    }

    private void Visit(WasmBodyInstruction instruction, int index, byte previous)
    {
        var frame = _frames[^1];
        switch (instruction.Opcode)
        {
            case Block or Loop or If or Try or TryTable:
                frame.Forget();
                var typeAt = instruction.Offset + 1;
                var (parameters, results) = BlockType(ref typeAt);
                var kind = instruction.Opcode;
                // A try_table's catches name their labels from outside it.
                if (kind == TryTable) Catches(typeAt);
                _frames.Add(new Frame(kind, kind == Loop ? parameters : results,
                    parameters.Length == 0 && results.Length == 0,
                    kind == Loop ? _frames.Count : frame.InnermostLoop, index));
                return;
            case Else:
                frame.ElseAt = instruction.Offset;
                frame.ThenFallsThrough = FallsThrough(previous);
                return;
            case End:
                if (frame.Kind == Loop) CopyTest(frame);
                _frames.RemoveAt(_frames.Count - 1);
                if (_frames.Count == 0) return;
                var parent = _frames[^1];
                // The test's br_if 0 carries only its condition (TestDepth), so the loop it continues has no
                // parameters. A branch to the if lands after its end, which, with the test moved into the arms, would
                // skip the test, so an if that a branch names keeps its test after it.
                if (frame.Kind == If && frame.ElseAt >= 0 && frame.Empty && !frame.Targeted && parent.Kind == Loop)
                {
                    parent.Arms(frame.ElseAt, instruction.Offset, frame.ThenFallsThrough, FallsThrough(previous),
                        instruction.Next);
                }
                else
                {
                    parent.Forget();
                }
                return;
            case Delegate:
                _frames.RemoveAt(_frames.Count - 1);
                if (_frames.Count == 0) throw WasmMergeRead.Invalid("a function body's delegate ends the function");
                _frames[^1].Forget();
                return;
            case BrIf:
                var at = instruction.Offset + 1;
                var label = WasmMergeRead.Unsigned(_module, ref at);
                if (label == 0 && frame.Kind == Loop && frame.TestOpen && frame.TestDepth == 1)
                {
                    frame.TestBranch(instruction.Offset, instruction.Next);
                    return;
                }
                frame.Forget();
                var target = Target(label);
                if (frame.InnermostLoop > target)
                {
                    // An exit to code that can only trap stays a br_if: no normal run takes it.
                    if (_traps.OnlyTraps(_frames[target].Opener))
                    {
                        _counts += new WasmLoopBranchLayoutCounts(TrapExits: 1);
                        return;
                    }
                    var carried = _frames[target].Branch;
                    _exits.Add(instruction.Offset, new(label, carried));
                    _counts += carried.Length == 0
                        ? new WasmLoopBranchLayoutCounts(Exits: 1)
                        : new WasmLoopBranchLayoutCounts(ValueExits: 1);
                }
                return;
            case Br or BrOnNull or BrOnNonNull:
                frame.Forget();
                var labelAt = instruction.Offset + 1;
                Target(WasmMergeRead.Unsigned(_module, ref labelAt));
                return;
            case BrTable:
                frame.Forget();
                var tableAt = instruction.Offset + 1;
                for (var labels = WasmMergeRead.Unsigned(_module, ref tableAt); labels > 0; labels--)
                    Target(WasmMergeRead.Unsigned(_module, ref tableAt));
                Target(WasmMergeRead.Unsigned(_module, ref tableAt));
                return;
            default:
                if (frame.TestOpen) frame.Test(instruction.Opcode);
                else frame.Forget();
                return;
        }
    }

    // A loop that ends in if A else B end T br_if 0 takes T br_if 1 at the end of each arm that reaches its end, and
    // loses T br_if 0: if A T br_if 1 else B T br_if 1 end.
    private void CopyTest(Frame loop)
    {
        if (!loop.TestComplete) return;
        var length = loop.TestBranchAt - loop.TestStart;
        if (length > MaxCopiedTestBytes)
        {
            _counts += new WasmLoopBranchLayoutCounts(TestsOverLimit: 1);
            return;
        }
        var copy = new byte[length + 2];
        _module.AsSpan(loop.TestStart, length).CopyTo(copy);
        copy[length] = BrIf;
        copy[length + 1] = 1;
        if (loop.ThenLive) _insertions.Add(loop.ArmsElse, copy);
        if (loop.ElseLive) _insertions.Add(loop.ArmsEnd, copy);
        _removals.Add(loop.TestStart, loop.TestEnd);
        _counts += new WasmLoopBranchLayoutCounts(CopiedTests: 1);
    }

    // The block a branch label names, by its index in the frames; an if that a branch names is marked.
    private int Target(uint label)
    {
        if (label >= (uint)_frames.Count)
            throw WasmMergeRead.Invalid($"a branch names label {label} at a depth of {_frames.Count - 1}");
        var target = _frames.Count - 1 - (int)label;
        if (_frames[target].Kind == If) _frames[target].Targeted = true;
        return target;
    }

    // The labels of a try_table's catches, from where its block type ends: catch and catch_ref name a tag first.
    private void Catches(int at)
    {
        for (var catches = WasmMergeRead.Unsigned(_module, ref at); catches > 0; catches--)
        {
            if (WasmMergeRead.Byte(_module, ref at) < 2) WasmMergeRead.Unsigned(_module, ref at);
            Target(WasmMergeRead.Unsigned(_module, ref at));
        }
    }

    // The parameters and results a block type gives its block: none, one value type (a typed reference among them), or
    // a function type's.
    private (WasmValueType[] Parameters, WasmValueType[] Results) BlockType(ref int at)
    {
        var first = WasmMergeRead.Byte(_module, ref at);
        if (first == EmptyBlockType) return ([], []);
        at--;
        if (first is >= 0x40 and <= 0x7F) return ([], [WasmValueType.Read(_module, ref at)]);
        var index = WasmMergeRead.Unsigned(_module, ref at);
        if (index >= (uint)_types.Count)
            throw WasmMergeRead.Invalid($"a block type names type {index}, which the module does not define");
        var type = _types[(int)index];
        return (type.Parameters, type.Results);
    }

    // Whether control can run on past an instruction: not past a branch, return or trap. An arm that ends in another
    // instruction counts as reaching its end, which a copied test after it leaves valid either way.
    private static bool FallsThrough(byte opcode) => opcode is not (Unreachable or Br or BrTable or Return or Throw
        or Rethrow or ThrowRef or ReturnCall or ReturnCallIndirect or ReturnCallRef);

    private sealed class Frame(byte kind, WasmValueType[] branch, bool empty, int innermostLoop, int opener)
    {
        public byte Kind { get; } = kind;
        // The index of the instruction that opens the block; -1 for the function's own block.
        public int Opener { get; } = opener;
        // What a branch to the block carries: a loop's parameters, any other block's results.
        public WasmValueType[] Branch { get; } = branch;
        public bool Empty { get; } = empty;
        // The depth of the innermost loop that is this block or encloses it; -1 outside every loop.
        public int InnermostLoop { get; } = innermostLoop;
        // An if's else, by its offset, and whether its then arm reaches the else.
        public int ElseAt { get; set; } = -1;
        public bool ThenFallsThrough { get; set; }
        // Whether a branch names this block, which for an if lands after its end.
        public bool Targeted { get; set; }

        // The two-armed if that ended last directly in this block, by the offsets of its else and end, and whether each
        // arm reaches its end; then the test after it so far: where it starts, the values it has left on the stack,
        // and the br_if that ends it, from its offset to the next instruction's.
        public int ArmsElse { get; private set; }
        public int ArmsEnd { get; private set; }
        public bool ThenLive { get; private set; }
        public bool ElseLive { get; private set; }
        public int TestStart { get; private set; } = -1;
        public int TestDepth { get; private set; }
        public int TestBranchAt { get; private set; } = -1;
        public int TestEnd { get; private set; }

        public bool TestOpen => TestStart >= 0 && TestBranchAt < 0;
        public bool TestComplete => TestStart >= 0 && TestBranchAt >= 0;

        public void Arms(int otherwise, int end, bool thenLive, bool elseLive, int test)
        {
            (ArmsElse, ArmsEnd, ThenLive, ElseLive) = (otherwise, end, thenLive, elseLive);
            (TestStart, TestDepth, TestBranchAt) = (test, 0, -1);
        }

        public void TestBranch(int at, int next) => (TestBranchAt, TestEnd) = (at, next);

        public void Forget() => (TestStart, TestBranchAt) = (-1, -1);

        // One more instruction of the test: straight-line code that pops only what the test pushed.
        public void Test(byte opcode)
        {
            if (WasmStraightLineEffects.TryGet(opcode, out var pops, out var pushes) && pops <= TestDepth)
                TestDepth += pushes - pops;
            else
                Forget();
        }
    }
}
