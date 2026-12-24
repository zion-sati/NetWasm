// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using Code = (CilOperation Operation, CilOperand Operand);
using Slot = (bool IsArgument, int Index);

// Slots, origins, sites and bodies for the repeated array access planner's actors, and the facts they leave as one
// sorted line.
internal static class ArrayAccessTestSupport
{
    internal const CliValueKind Reference = CliValueKind.ManagedReference;
    internal const CliValueKind I4 = CliValueKind.I4;

    internal static Slot Arg(int index) => (true, index);
    internal static Slot Local(int index) => (false, index);

    internal static ArrayAccessOrigin From(Slot slot, int offset = 0) => new(slot, offset, false);
    internal static ArrayAccessOrigin Constant(int value) => new(null, value, true);
    internal static ArrayAccessOrigin RowOf(Slot array, ArrayAccessOrigin index) =>
        ArrayAccessOrigin.Unknown with { Of = new ArrayRow(array, index.Slot, index.Offset, index.Constant) };
    internal static ArrayRow Row(Slot array, ArrayAccessOrigin index) => RowOf(array, index).Of!.Value;

    internal static CilInstruction At(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    // An access at offset 7 of block 3, the stack's kinds below it and their origins.
    internal static ArrayAccessSite Site(CilOperation operation, ArrayAccessOrigin[] origins, CliValueKind[] stack,
        CilOperand? operand = null) => new(3, At(7, operation, operand), [.. stack], origins);

    internal static ArrayAccessFacts Facts(Slot[]? exposed = null, Slot[]? stable = null) => new([.. exposed ?? []], [.. stable ?? []]);

    // A static method of two reference arguments and two ints, with two int locals.
    internal static CilMethodBody Body(params Code[] code)
    {
        var definition = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000001),
            new(ValidationTestData.Assembly, 0x02000001), "Accesses", true,
            MethodSignatureModel.Create(CliValueKind.Void, Reference, Reference, I4, I4), 1);
        return new CilMethodBody(definition, 8, [I4, I4],
            [.. code.Select(static (instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))]);
    }

    internal static ControlFlowGraph Graph(params Code[] code) => new ControlFlowGraphBuilderFactory().Create().Build(Body(code));

    internal static Code Op(CilOperation operation, CilOperand? operand = null) => (operation, operand ?? new CilOperand.None());
    internal static Code Ldarg(int index) => (CilOperation.LoadArgument, new CilOperand.Index(index));
    internal static Code Starg(int index) => (CilOperation.StoreArgument, new CilOperand.Index(index));
    internal static Code Ldloc(int index) => (CilOperation.LoadLocal, new CilOperand.Index(index));
    internal static Code Stloc(int index) => (CilOperation.StoreLocal, new CilOperand.Index(index));
    internal static Code To(CilOperation operation, int target) => (operation, new CilOperand.BranchTarget(target));

    // The non-empty sets of the facts, each sorted: slots as a0 or l0, an origin as its slot plus offset, #constant or
    // ?, a row as array[index].
    internal static string Describe(ArrayAccessFacts facts)
    {
        var parts = new List<string>();
        void Add(string name, IEnumerable<string> values)
        {
            var sorted = values.Order(StringComparer.Ordinal).ToList();
            if (sorted.Count != 0) parts.Add($"{name}={string.Join(",", sorted)}");
        }
        Add("checked", facts.CheckedAccesses.Select(static offset => $"{offset}"));
        Add("nonnull", facts.NonNull.Select(static offset => $"{offset}"));
        Add("dims", facts.Dimensions.Select(static entry => $"{entry.Offset}:{entry.Dimension}"));
        Add("refs", facts.CheckedReferences.Select(Name));
        Add("pairs", facts.CheckedPairs.Select(static pair => $"{Name(pair.Array)}[{Name(pair.Index)}]"));
        Add("blockdims", facts.CheckedDimensions.Select(static entry => $"{Name(entry.Array)}.{entry.Dimension}[{Name(entry.Index)}]"));
        Add("rows", facts.CheckedRows.Select(Name));
        Add("rowpairs", facts.CheckedRowPairs.Select(static pair => $"{Name(pair.Row)}[{Name(pair.Index)}]"));
        Add("unproven", facts.Unproven.Select(static entry => $"{entry.Block}:{entry.Offset}:{Name(entry.Array)}"));
        Add("accessed", facts.AccessedBlocks.Select(static entry => $"{Name(entry.Key)}@{string.Join("+", entry.Value.Order())}"));
        Add("unprovenpairs", facts.UnprovenPairs.Select(static entry =>
            $"{entry.Block}:{entry.Offset}:{Name(entry.Array)}[{Name(entry.Index)}]"));
        Add("pairblocks", facts.PairBlocks.Select(static entry =>
            $"{Name(entry.Key.Array)}[{Name(entry.Key.Index)}]@{string.Join("+", entry.Value.Order())}"));
        return string.Join(" ", parts);
    }

    internal static string Name(Slot slot) => (slot.IsArgument ? "a" : "l") + slot.Index;

    internal static string Name(ArrayRow row) =>
        $"{Name(row.Array)}[{Name(new ArrayAccessOrigin(row.Index, row.Offset, row.Constant))}]";

    internal static string Name(ArrayAccessOrigin origin) => origin.Of is { } row ? Name(row)
        : origin.Constant ? $"#{origin.Offset}"
        : origin.Slot is { } slot ? Name(slot) + (origin.Offset == 0 ? "" : origin.Offset.ToString("+0;-0", CultureInfo.InvariantCulture))
        : "?";
}
