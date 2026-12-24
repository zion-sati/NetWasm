// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal sealed class CompositeFormatCallWriter(
    IStringFormatResolver stringFormats,
    IIntegerTextResolver integerTexts,
    ITypedFormatResolver typedFormats) : ICompositeFormatCallWriter
{
    private readonly IStringFormatResolver _stringFormats =
        stringFormats ?? throw new ArgumentNullException(nameof(stringFormats));
    private readonly IIntegerTextResolver _integerTexts =
        integerTexts ?? throw new ArgumentNullException(nameof(integerTexts));
    private readonly ITypedFormatResolver _typedFormats =
        typedFormats ?? throw new ArgumentNullException(nameof(typedFormats));

    public void Write(
        ImmutableArray<CilInstruction>.Builder instructions,
        int index,
        CompositeFormatCall call,
        CompositeFormatSources sources,
        ConstantFormat format,
        CompositeFormatArguments arguments,
        CliTypeIdentity[]? texts)
    {
        instructions[format.Producer] = instructions[format.Producer] with
        {
            Operand = new CilOperand.UserString(format.Encoded),
        };
        // Only the string path reads a box again; without it every box goes.
        var boxes = texts is null ? arguments.BoxOf.OfType<int>() : [];
        foreach (var box in boxes.Concat(sources.Removed))
        {
            instructions[box] = instructions[box] with
            {
                Operation = CilOperation.Nop,
                Operand = new CilOperand.None(),
            };
        }
        if (texts is not null)
        {
            for (var argument = 0; argument < texts.Length; argument++)
            {
                if (arguments.BoxOf[argument] is not { } box)
                {
                    continue;
                }
                // A boxed integer is written where it was boxed; any other box stays for its ToString().
                if (ReferenceEquals(texts[argument], CompositeFormatValues.String))
                {
                    instructions[box] = instructions[box] with
                    {
                        Operation = CilOperation.Call,
                        Operand = new CilOperand.MethodInstance(_integerTexts.Resolve(arguments.Types[argument])),
                    };
                }
            }
        }
        // AppendFormat's callvirt becomes a call of the static helper, which checks the builder for null first.
        instructions[index] = instructions[index] with
        {
            Operation = CilOperation.Call,
            Operand = new CilOperand.MethodInstance(texts is not null
                ? _stringFormats.Resolve(texts)
                : _typedFormats.Resolve(
                    new CompositeFormatCall(sources.Arguments.Length, call.Provider, Builder: call.Builder),
                    [.. arguments.Types, .. arguments.Holes])),
        };
    }
}
