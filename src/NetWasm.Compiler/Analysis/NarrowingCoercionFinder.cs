// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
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
    IMethodRepository methods,
    ITypeDefinitionResolver types,
    IDeclaredValueRanges declared,
    IIntegerRangeAnalysis ranges) : INarrowingCoercionFinder
{
    // How many bitwise operations deep a value's operands are followed back.
    private const int BitwiseDepth = 4;

    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IDeclaredValueRanges _declared = declared ?? throw new ArgumentNullException(nameof(declared));
    private readonly IIntegerRangeAnalysis _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public IReadOnlyList<NarrowingCoercion> Find(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var body = validated.Graph.MethodBody;
        var stacks = validated.InstructionEntryStacks;
        List<(int Consumer, int Slot, NarrowIntegerType Target)>? sites = null;
        var declared = new List<(int FromTop, CliTypeIdentity Type)>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            declared.Clear();
            Declared(body, body.Instructions[index], declared);
            if (declared.Count == 0 || !stacks.TryGetValue(body.Instructions[index].Offset, out var stack)) continue;
            foreach (var (fromTop, type) in declared)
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
        var unproven = sites.FindAll(site => !Fits(Pushed(producers, body, site.Consumer, site.Slot, 0, null), site.Target));
        if (unproven.Count == 0) return [];
        var offsets = new HashSet<int>(unproven.Select(site => body.Instructions[site.Consumer].Offset));
        offsets.UnionWith(body.Instructions.Where(static instruction => Bitwise(instruction.Operation))
            .Select(static instruction => instruction.Offset));
        var known = _ranges.StacksAt(validated, offsets);
        var coercions = new List<NarrowingCoercion>();
        foreach (var (consumer, slot, target) in unproven)
        {
            if (!Fits(Pushed(producers, body, consumer, slot, 0, known), target) && !Fits(Known(known, body, consumer, slot), target))
            {
                coercions.Add(new(body.Instructions[consumer].Offset, slot, target.Conversion));
            }
        }
        return coercions;
    }

    private static bool Fits(IntegerRange? range, NarrowIntegerType target) => range is { } known && known.Within(target.Range);

    private static bool Bitwise(CilOperation operation) =>
        operation is CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor;

    // The range the analysis found for the value in `slot` of the instruction's entry stack, if it reached it.
    private static IntegerRange? Known(IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>>? known, CilMethodBody body,
        int instruction, int slot) =>
        known is not null && known.TryGetValue(body.Instructions[instruction].Offset, out var stack) ? stack[slot] : null;

    // Adds the values the instruction stores, passes or returns, each by its depth from the top of the entry stack (1 for
    // the top), with the type declared for it: a local's or argument's, a parameter's or the method's return type. A
    // list the caller reuses, since this runs for every instruction of every method.
    private void Declared(CilMethodBody body, CilInstruction instruction, List<(int FromTop, CliTypeIdentity Type)> declared)
    {
        switch (instruction.Operation)
        {
            case CilOperation.StoreLocal:
                declared.Add((1, body.LocalSignatureTypes[((CilOperand.Index)instruction.Operand).Value]));
                break;
            case CilOperation.StoreArgument when DeclaredTypes.Argument(body, ((CilOperand.Index)instruction.Operand).Value) is { } argument:
                declared.Add((1, argument));
                break;
            case CilOperation.Return when DeclaredTypes.Signature(body) is { ReturnType: not CliValueKind.Void } signature:
                declared.Add((1, signature.ReturnSignatureType));
                break;
            case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject or CilOperation.CallIndirect:
                var parameters = (instruction.Operand is CilOperand.CallSite site ? site.Signature : DeclaredTypes.Called(instruction, _methods))
                    .ParameterSignatureTypes;
                var above = instruction.Operation == CilOperation.CallIndirect ? 1 : 0;
                for (var parameter = 0; parameter < parameters.Length; parameter++)
                {
                    declared.Add((parameters.Length - parameter + above, parameters[parameter]));
                }
                break;
        }
    }

    // The range of the value in `slot` of the consumer's entry stack, where the instruction that pushed it in the
    // consumer's block bounds it, by its operation or its declared type; a bitwise operation's operands are taken from
    // the known ranges when pushed before its block.
    private IntegerRange? Pushed(StackSlotProducers producers, CilMethodBody body, int consumer, int slot, int depth,
        IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>>? known)
    {
        if (producers.Find(consumer, slot) is not int producer) return null;
        var instruction = body.Instructions[producer];
        switch (instruction.Operation)
        {
            case CilOperation.LoadInt32:
                var constant = ((CilOperand.ConstantI4)instruction.Operand).Value;
                return new(constant, constant);
            case CilOperation.ConvertNumeric:
                return NarrowIntegerType.Of((CilOperand.NumericConversion)instruction.Operand)?.Range;
            case CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
                CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned:
                return new(0, 1);
            case CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor when depth < BitwiseDepth:
                // Of two values of 0 to 2^n - 1, the and is at most the lesser and the or or xor at most 2^n - 1.
                var operands = producers.Stacks[instruction.Offset].Length;
                if ((Pushed(producers, body, producer, operands - 2, depth + 1, known) ?? Known(known, body, producer, operands - 2))
                        is not { } left ||
                    (Pushed(producers, body, producer, operands - 1, depth + 1, known) ?? Known(known, body, producer, operands - 1))
                        is not { } right ||
                    left.Low < 0 || right.Low < 0)
                {
                    return null;
                }
                return instruction.Operation == CilOperation.BitwiseAnd
                    ? new(0, Int128.Min(left.High, right.High))
                    : new(0, (Int128.One << (int)(128 - Int128.LeadingZeroCount(Int128.Max(left.High, right.High)))) - 1);
            default:
                return _declared.Of(body, instruction);
        }
    }
}
