// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Globalization;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Text;

namespace NetWasm.FastEdits.Outlines;

/// <summary>Writes a method's body with names in place of tokens.</summary>
internal sealed class MethodBodyWriter(MetadataReader reader, MetadataNames names)
{
    private static readonly FrozenDictionary<int, OpCode> Codes =
        typeof(OpCodes).GetFields().Select(static field => (OpCode)field.GetValue(null)!).ToFrozenDictionary(static code => code.Value & 0xffff);

    public string Write(MethodBodyBlock body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var text = new StringBuilder().Append("stack ").Append(body.MaxStack).Append(body.LocalVariablesInitialized ? " init" : "").Append('\n');
        if (!body.LocalSignature.IsNil)
            text.Append("locals ").AppendJoin(',', reader.GetStandaloneSignature(body.LocalSignature).DecodeLocalSignature(names.Signatures, null)).Append('\n');
        WriteInstructions(body.GetILReader(), text);
        foreach (var region in body.ExceptionRegions)
        {
            text.Append(CultureInfo.InvariantCulture, $"{region.Kind} {region.TryOffset} {region.TryLength} {region.HandlerOffset} {region.HandlerLength}");
            if (region.Kind == ExceptionRegionKind.Filter) text.Append(' ').Append(region.FilterOffset);
            if (!region.CatchType.IsNil) text.Append(' ').Append(names.Name(region.CatchType));
            text.Append('\n');
        }
        return text.ToString();
    }

    private void WriteInstructions(BlobReader code, StringBuilder text)
    {
        while (code.RemainingBytes > 0)
        {
            text.Append(code.Offset).Append(' ');
            int value = code.ReadByte();
            var instruction = Codes[value == 0xfe ? 0xfe00 | code.ReadByte() : value];
            text.Append(instruction.Name).Append(' ');
            switch (instruction.OperandType)
            {
                case OperandType.InlineNone:
                    break;
                case OperandType.InlineString:
                    // It can hold anything, even what looks like the instructions after it, so its length comes first.
                    var literal = reader.GetUserString((UserStringHandle)MetadataTokens.Handle(code.ReadInt32()));
                    text.Append(literal.Length).Append(' ').Append(literal);
                    break;
                case OperandType.InlineField or OperandType.InlineMethod or OperandType.InlineType or OperandType.InlineTok or OperandType.InlineSig:
                    text.Append(names.Name(MetadataTokens.EntityHandle(code.ReadInt32())));
                    break;
                default:
                    text.Append(Convert.ToHexString(code.ReadBytes(Size(instruction.OperandType, code))));
                    break;
            }
            text.Append('\n');
        }
    }

    // A switch has its number of targets, and then the targets.
    private static int Size(OperandType operand, BlobReader code) => operand switch
    {
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + 4 * code.ReadInt32(),
        _ => 4,
    };
}
