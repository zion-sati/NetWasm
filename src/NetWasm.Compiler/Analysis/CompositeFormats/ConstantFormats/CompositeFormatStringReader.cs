// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal sealed class CompositeFormatStringReader : ICompositeFormatStringReader
{
    public ConstantFormat? Read(
        CompositeFormatScan scan, int index, CompositeFormatCall call, CompositeFormatSources sources)
    {
        var (body, _, producers) = scan;
        var instruction = body.Instructions[index];
        var formatSlot = sources.FormatSlot;
        var count = sources.Arguments.Length;
        if (producers.Producer(instruction.Offset, formatSlot) is not { } producer ||
            body.Instructions[producer] is not
            {
                Operation: CilOperation.LoadString,
                Operand: CilOperand.UserString { Value: var format },
            } ||
            !CompositeFormatParser.TryParse(call.Keys ? KeyFormat(format, count) : format, out var indexed, out var itemFormatted,
                out var otherThanHex, out var encoded) ||
            indexed > count ||
            encoded is null ||
            !producers.IsOnlyReadBy(producer, index))
        {
            return null;
        }
        return new(producer, encoded, itemFormatted, otherThanHex);
    }

    // The composite format whose text a call of keys writes: the key as literal text, then each argument after ", ".
    private static string KeyFormat(string key, int count)
    {
        var format = new System.Text.StringBuilder(key.Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal));
        for (var argument = 0; argument < count; argument++)
        {
            format.Append(", {").Append(argument.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('}');
        }
        return format.ToString();
    }
}
