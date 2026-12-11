// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A Vector128.Create (or Vector.Create) of constants, one per lane or one for every lane, becomes one LoadVector128 of
// its bytes, which emission writes as v128.const. Create builds the vector lane by lane, a splat and a replace_lane for
// each other lane; Binaryen folds that at O1 and up, so the gain is O0's code, the module Binaryen reads and the work it
// does there, and one instruction that later rules (ConstantShuffleRewriter) read as the constant.
//
// The constants are int32 literals for integer lanes of up to four bytes, truncated to the lane as Create converts them;
// int64 literals, or int32 ones widened, for eight; and float32 or float64 literals for floating lanes, by their bits.
// No branch or protected region enters the sequence after its first constant. Vectors of native-sized integers keep
// their Create, as their lane size is the target's.
internal sealed class ConstantVectorRewriter(ICalledMethodResolver calledMethods, IRuntimeIntrinsicRegistry intrinsics) :
    IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // Proofs name instructions by offset, which the rewrite renumbers; they are made after it.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null || body.ArrayStoreProof is not null)
        {
            return body;
        }
        var instructions = body.Instructions;
        HashSet<int>? entries = null;
        List<CilInstruction>[]? replacements = null;
        for (var index = 1; index < instructions.Length; index++)
        {
            if (Read(instructions, index) is not var (start, value))
            {
                continue;
            }
            entries ??= InstructionEntries.Of(body);
            if (Enumerable.Range(start + 1, index - start).Any(inner => entries.Contains(instructions[inner].Offset)))
            {
                continue;
            }
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            for (var removed = start; removed < index; removed++)
            {
                replacements[removed].Clear();
            }
            replacements[index] = [instructions[index] with { Operation = CilOperation.LoadVector128, Operand = value }];
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    // The bytes a Create at index makes from constants right before it, and where the constants start.
    private (int Start, CilOperand.VectorBytes Value)? Read(ImmutableArray<CilInstruction> instructions, int create)
    {
        if (ConstantVectorLanes.Intrinsic(instructions[create], _calledMethods, _intrinsics) is not var (method, intrinsic) ||
            ConstantVectorLanes.Size(method.Signature.ReturnSignatureType, floating: true) is not { } size)
        {
            return null;
        }
        var lanes = 16 / size;
        var count = intrinsic switch
        {
            RuntimeIntrinsic.SimdCreateElements => lanes,
            RuntimeIntrinsic.SimdCreateBroadcast => 1,
            _ => 0,
        };
        if (count == 0 || method.Signature.ParameterSignatureTypes.Length != count)
        {
            return null;
        }
        var floating = ConstantVectorLanes.IsFloating(method.Signature.ReturnSignatureType);
        var values = new long[count];
        var at = create - 1;
        for (var element = count - 1; element >= 0; element--)
        {
            if (Constant(instructions, ref at, size, floating) is not { } value)
            {
                return null;
            }
            values[element] = value;
        }
        long low = 0, high = 0;
        var mask = size == 8 ? ulong.MaxValue : (1UL << (size * 8)) - 1;
        for (var lane = 0; lane < lanes; lane++)
        {
            var bits = (ulong)values[count == lanes ? lane : 0] & mask;
            var shift = lane * size % 8 * 8;
            if (lane * size < 8) low |= (long)(bits << shift);
            else high |= (long)(bits << shift);
        }
        return (at + 1, new(low, high));
    }

    // The bits of the constant an element's producer ending at index pushes, moving index before it.
    private static long? Constant(ImmutableArray<CilInstruction> instructions, ref int index, int size, bool floating)
    {
        if (index < 0)
        {
            return null;
        }
        switch (instructions[index])
        {
            case { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 value } when !floating && size < 8:
                index--;
                return value.Value;
            case { Operation: CilOperation.LoadInt64, Operand: CilOperand.ConstantI8 value } when !floating && size == 8:
                index--;
                return value.Value;
            case { Operation: CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned } widening
                when !floating && size == 8 && index > 0 &&
                    instructions[index - 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 narrow }:
                index -= 2;
                return widening.Operation == CilOperation.ConvertInt64 ? narrow.Value : (uint)narrow.Value;
            case { Operation: CilOperation.LoadFloat32, Operand: CilOperand.ConstantF4 value } when floating && size == 4:
                index--;
                return BitConverter.SingleToInt32Bits(value.Value);
            case { Operation: CilOperation.LoadFloat64, Operand: CilOperand.ConstantF8 value } when floating && size == 8:
                index--;
                return BitConverter.DoubleToInt64Bits(value.Value);
            default:
                return null;
        }
    }
}
