// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Ranges;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.GuardedIndexes;

// A static method written as CIL text, an instruction or a `name:` a line: arguments int[] and int, locals int[] a, int i,
// int len, int[] b, byte n and long w, by those names.
internal sealed class GuardedIndexFixture
{
    private static readonly CliTypeIdentity Ints = CliTypeIdentity.SzArray(RangeFixture.IntType);
    private static readonly CilOperand Element = new CilOperand.TypeIdentity(RangeFixture.IntType);
    private static readonly string[] Locals = ["a", "i", "len", "b", "n", "w"];
    private static readonly Dictionary<string, CilOperation> Operations = new()
    {
        ["ldloc"] = CilOperation.LoadLocal,
        ["stloc"] = CilOperation.StoreLocal,
        ["ldloca"] = CilOperation.LoadLocalAddress,
        ["ldarg"] = CilOperation.LoadArgument,
        ["starg"] = CilOperation.StoreArgument,
        ["ldc"] = CilOperation.LoadInt32,
        ["ldlen"] = CilOperation.LoadArrayLength,
        ["conv"] = CilOperation.ConvertInt32,
        ["conv8"] = CilOperation.ConvertInt64,
        ["convi"] = CilOperation.ConvertNativeInt,
        ["add"] = CilOperation.Add,
        ["sub"] = CilOperation.Subtract,
        ["mul"] = CilOperation.Multiply,
        ["and"] = CilOperation.BitwiseAnd,
        ["dup"] = CilOperation.Duplicate,
        ["pop"] = CilOperation.Pop,
        ["ret"] = CilOperation.Return,
        ["nop"] = CilOperation.Nop,
        ["ldelem"] = CilOperation.LoadArrayElement,
        ["ldelema"] = CilOperation.LoadArrayElementAddress,
        ["stelem"] = CilOperation.StoreArrayElement,
        ["br"] = CilOperation.Branch,
        ["brtrue"] = CilOperation.BranchIfTrue,
        ["leave"] = CilOperation.Leave,
        ["endfinally"] = CilOperation.EndFinally,
        ["blt"] = CilOperation.BranchIfLessThanSigned,
        ["bge"] = CilOperation.BranchIfGreaterThanOrEqualSigned,
        ["bgt"] = CilOperation.BranchIfGreaterThanSigned,
        ["ble"] = CilOperation.BranchIfLessThanOrEqualSigned,
        ["bltun"] = CilOperation.BranchIfLessThanUnsigned,
        ["bgeun"] = CilOperation.BranchIfGreaterThanOrEqualUnsigned,
        ["bgtun"] = CilOperation.BranchIfGreaterThanUnsigned,
        ["bleun"] = CilOperation.BranchIfLessThanOrEqualUnsigned,
    };

    // A loop run four elements a group, and the loop that runs the rest.
    public const string Unrolled = """
        ldarg 0
        stloc a
        ldc 0
        stloc i
        ldloc a
        ldlen
        conv
        stloc len
        group:
        ldloc i
        ldloc len
        ldc 3
        sub
        bge rest
        enter:
        ldloc a
        ldloc i
        first: ldelem
        pop
        ldloc a
        ldloc i
        ldc 3
        add
        last: ldelem
        pop
        next:
        ldloc i
        ldc 4
        add
        stloc i
        br group
        rest:
        ldloc i
        ldloc a
        ldlen
        conv
        bge end
        ldloc a
        ldloc i
        single: ldelem
        pop
        ldloc i
        ldc 1
        add
        stloc i
        br rest
        end:
        ret
        """;

    private readonly Dictionary<string, int> _names = [];

    public GuardedIndexFixture(string text, params (string Try, string TryEnd, string Handler, string HandlerEnd)[] regions)
    {
        var lines = new List<string[]>();
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var rest = line;
            if (line.IndexOf(':') is >= 0 and var colon)
            {
                _names.Add(line[..colon], lines.Count);
                rest = line[(colon + 1)..].Trim();
            }
            if (rest.Length != 0) lines.Add(rest.Split(' '));
        }
        Flow = RangeFixture.Validated(RangeFixture.Body([Ints, RangeFixture.IntType],
            [Ints, RangeFixture.IntType, RangeFixture.IntType, Ints, RangeFixture.Primitive("u1"), RangeFixture.LongType], instance: false,
            [.. regions.Select(region => new CilExceptionRegion(CilExceptionRegionKind.Finally, _names[region.Try], _names[region.TryEnd] - _names[region.Try],
                _names[region.Handler], _names[region.HandlerEnd] - _names[region.Handler], null, null))],
            [.. lines.Select(Instruction)]));
    }

    public ValidatedControlFlowGraph Flow { get; }

    public int this[string name] => _names[name];

    // The name of an offset, or its number.
    public string Name(int offset) => _names.FirstOrDefault(name => name.Value == offset).Key ?? offset.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public int Block(string name) => Flow.Graph.Blocks.Single(block => block.Instructions.Any(instruction => instruction.Offset == _names[name])).Index;

    public IReadOnlyList<BasicBlock> Reached => [.. Flow.Graph.Blocks.Where(block => Flow.Graph.ReachableBlocks.Contains(block.Index))];

    public static (bool IsArgument, int Index) Local(string name) => (false, Array.IndexOf(Locals, name));

    public static HeldSlotsReader Slots() =>
        new(new StackValueOriginAnalysis(), new StoredSlotReader(new SlotAccessReader()), new AddressTakenVariableFinder());

    public static ControlFlowDominanceAnalyzer Dominance() => new(new DominatorTreeBuilder());

    public DominatorTree Dominators => Dominance().Analyze(Flow.Graph, Flow.Graph.Entry.Index, Flow.Graph.ReachableBlocks);

    private static int Number(string text) => int.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private (CilOperation, CilOperand?) Instruction(string[] words)
    {
        return (Operations[words[0]], words switch
        {
            ["ldc", var value] => new CilOperand.ConstantI4(Number(value)),
            ["ldloc" or "stloc" or "ldloca", var local] => new CilOperand.Index(Array.IndexOf(Locals, local)),
            ["ldarg" or "starg", var argument] => new CilOperand.Index(Number(argument)),
            [_, var target] => new CilOperand.BranchTarget(_names[target]),
            ["ldelem" or "ldelema" or "stelem"] => Element,
            _ => null,
        });
    }
}
