// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

// A message that prints a type the compiler knows is given the type's text rather than its Type, whose ToString() the
// formatter reads: SR.Format(SR.ArgumentException_ValueTupleIncorrectType, obj.GetType()) where obj can be of one type
// only. The Type is still made, for the exception GetType() throws for a null object, and dropped.
internal sealed class KnownTypeNameFormatRewriter(
    IStringFormatArgumentReader formats,
    IKnownTypeBodyAnalyzer types,
    IClosedTypeNameReader names,
    IStringFormatResolver helpers) : IMethodRewriteRule
{
    private readonly IStringFormatArgumentReader _formats = formats ?? throw new ArgumentNullException(nameof(formats));
    private readonly IKnownTypeBodyAnalyzer _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IClosedTypeNameReader _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly IStringFormatResolver _helpers = helpers ?? throw new ArgumentNullException(nameof(helpers));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        // Following values costs an analysis of the method, so only one that both prints a type and names one pays it.
        if (!instructions.Any(instruction => _formats.Read(instruction) is { } arguments && arguments.Any(IsType)) ||
            _types.Analyze(body) is not { } known)
        {
            return body;
        }
        List<CilInstruction>[]? replacements = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            var call = instructions[index];
            if (_formats.Read(call) is not { } arguments ||
                !known.Validated.InstructionEntryStacks.TryGetValue(call.Offset, out var stack) ||
                Texts(instructions[index].Offset, known, index, stack.Length, arguments) is not { Count: > 0 } texts)
            {
                continue;
            }
            replacements ??= [.. instructions.Select(static original => new List<CilInstruction> { original })];
            var printed = arguments.ToArray();
            foreach (var (argument, producer, name) in texts)
            {
                var made = instructions[producer];
                replacements[producer] =
                [
                    made,
                    made with { Operation = CilOperation.Pop, Operand = new CilOperand.None() },
                    made with { Operation = CilOperation.LoadString, Operand = new CilOperand.UserString(name) },
                ];
                printed[argument] = CompositeFormatValues.String;
            }
            replacements[index] = [call with { Operand = new CilOperand.MethodInstance(_helpers.Resolve(printed)) }];
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    // The arguments of the call that are the Type of a known type and nothing else reads, with the instruction that makes
    // each, or loads it, and its text. The arguments are on top of the stack, above the format.
    private List<(int Argument, int Producer, string Name)> Texts(
        int offset, KnownTypeBody known, int call, int depth, ImmutableArray<CliTypeIdentity> arguments)
    {
        var producers = Enumerable.Range(depth - arguments.Length, arguments.Length)
            .Select(slot => known.Origins.Producer(offset, slot)).ToArray();
        var texts = new List<(int, int, string)>();
        for (var argument = 0; argument < arguments.Length; argument++)
        {
            if (IsType(arguments[argument]) &&
                producers[argument] is { } producer &&
                producers.Count(other => other == producer) == 1 &&
                known.Origins.IsOnlyReadBy(producer, call) &&
                known.Types.TryGetValue(producer, out var type) &&
                _names.Read(TypeNameKind.DisplayName, type) is { } name)
            {
                texts.Add((argument, producer, name));
            }
        }
        return texts;
    }

    private static bool IsType(CliTypeIdentity type) => type.FullName == "System.Type";
}
