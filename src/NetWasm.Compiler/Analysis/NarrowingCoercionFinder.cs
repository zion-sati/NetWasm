// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// ECMA-335 III.1.6: an int32 or native int stored to a local or argument, passed as an argument or returned where a
// narrow integer type is declared (NarrowIntegerType) is truncated to that type, as a store to memory of that type is.
// C# converts each such value explicitly first; IL that relies on the truncation does not, and a narrow local or
// argument lives in a 32-bit Wasm local, which keeps what it is given. Each value not known to fit its declared type is
// found here, so that it is converted before any later rule, any analysis that reads a narrow local's range from its
// type (IntegerRanges) or any emitter sees it. A value is known to fit from the instruction that pushed it in the
// consumer's block (a constant, a narrowing conversion, a comparison, a load or call of a type that fits, or a bitwise
// and, or or xor of such values), else from its range across the paths that join before it (IIntegerRangeAnalysis,
// told the declared ranges), as is a bitwise operand pushed before the operation's block. A value the analysis says
// nothing of, in a method too large for it or a block it finds no path to, is converted. Every other store fits or is
// converted, so a narrow local, argument or return holds only its type's values.
internal sealed class NarrowingCoercionFinder(
    IStoredValueReader stored,
    ITypeDefinitionResolver types,
    IValueFitProver fits,
    IIntegerRangeAnalysis ranges) : INarrowingCoercionFinder
{
    private readonly IStoredValueReader _stored = stored ?? throw new ArgumentNullException(nameof(stored));
    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IValueFitProver _fits = fits ?? throw new ArgumentNullException(nameof(fits));
    private readonly IIntegerRangeAnalysis _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public IReadOnlyList<NarrowingCoercion> Find(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var body = validated.Graph.MethodBody;
        var stacks = validated.InstructionEntryStacks;
        List<(int Consumer, int Slot, NarrowIntegerType Target)>? sites = null;
        var values = new List<StoredValue>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            values.Clear();
            _stored.Read(body, body.Instructions[index], values);
            if (values.Count == 0 || !stacks.TryGetValue(body.Instructions[index].Offset, out var stack)) continue;
            foreach (var (fromTop, type) in values)
            {
                var slot = stack.Length - fromTop;
                if (stack[slot] is CliValueKind.I4 or CliValueKind.NativeInt && NarrowIntegerType.Of(type, _types) is { } target)
                {
                    (sites ??= []).Add((index, slot, target));
                }
            }
        }
        if (sites is null) return [];

        var producers = new StackSlotProducers(body, stacks);
        var unproven = sites.FindAll(site => !_fits.Fits(producers, body, site.Consumer, site.Slot, site.Target, null));
        if (unproven.Count == 0) return [];
        var offsets = new HashSet<int>(unproven.Select(site => body.Instructions[site.Consumer].Offset));
        offsets.UnionWith(body.Instructions.Where(static instruction => Bitwise(instruction.Operation))
            .Select(static instruction => instruction.Offset));
        var known = _ranges.StacksAt(validated, offsets);
        var coercions = new List<NarrowingCoercion>();
        foreach (var (consumer, slot, target) in unproven)
        {
            if (!_fits.Fits(producers, body, consumer, slot, target, known))
            {
                coercions.Add(new(body.Instructions[consumer].Offset, slot, target.Conversion));
            }
        }
        return coercions;
    }

    // The operations whose operands the proof follows back (ValueFitProver), so their entry stacks are asked of the analysis.
    private static bool Bitwise(CilOperation operation) =>
        operation is CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor;
}
