// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Layout;

// Writes each preinitialized type's starting values at its static fields' addresses (PreinitializedTypeResolver),
// after the strings are laid out: an integer at its field's width, truncated as stsfld truncates it; a float32 rounded
// from the double the constant is held as; a string literal as its address at the reference width. A zero writes
// nothing, as static data starts zeroed. A field no instruction names has no storage, and nothing can read it, so it
// is skipped. The emission drops the run and checks of exactly the initializers this records.
internal sealed class PreinitializedStaticDataBuilder(
    IFieldRepository fields,
    ReachableProgram program,
    ManagedTypeLayouts types,
    ManagedStaticDataBuildState state) : IPreinitializedStaticDataBuilder
{
    public void Build()
    {
        foreach (var (initializer, type) in program.PreinitializedTypes
                     .OrderBy(static pair => pair.Key.Assembly.Name, StringComparer.Ordinal)
                     .ThenBy(static pair => pair.Key.MetadataToken))
        {
            foreach (var value in type.Fields)
            {
                if (!program.Fields.Contains(value.Field)) continue;
                var address = state.StaticFields.TryGetValue(value.Field, out var layout)
                    ? layout.Address.Value
                    : throw Contract($"preinitialized field '{value.Field}' has no static storage");
                var bytes = Encode(value);
                var size = types.ValueLayoutState.Values.TryGetValue(fields.GetField(value.Field).SignatureType, out var storage)
                    ? storage.Size
                    : throw Contract($"value layout for preinitialized field '{value.Field}' was not generated");
                if (bytes.Length != size)
                    throw Contract($"preinitialized field '{value.Field}' holds {size} bytes, not {bytes.Length}");
                if (bytes.Any(static b => b != 0)) state.Segments.Add(new DataSegment(address, [.. bytes]));
            }
            state.PreinitializedInitializers.Add(initializer);
        }
    }

    private byte[] Encode(PreinitializedField field)
    {
        var value = field.Value;
        if (value.Literal is { } literal)
        {
            var address = state.Strings.TryGetValue(literal, out var layout)
                ? layout.Address.Value
                : throw Contract($"preinitialized field '{field.Field}' holds a literal that was not laid out");
            return Integer(address, types.Target.ObjectReferenceSize);
        }
        return (field.Storage.CanonicalName, value.Kind) switch
        {
            (_, CliValueKind.ManagedReference) => new byte[types.Target.ObjectReferenceSize],
            ("primitive:bool" or "primitive:u1" or "primitive:i1", _) => Integer(value.Integer, 1),
            ("primitive:char" or "primitive:u2" or "primitive:i2", _) => Integer(value.Integer, 2),
            ("primitive:i4" or "primitive:u4", _) => Integer(value.Integer, 4),
            ("primitive:i8" or "primitive:u8", _) => Integer(value.Integer, 8),
            ("primitive:f4", _) => Integer(BitConverter.SingleToInt32Bits((float)value.Real), 4),
            ("primitive:f8", _) => Integer(BitConverter.DoubleToInt64Bits(value.Real), 8),
            _ => throw Contract($"preinitialized field '{field.Field}' has no static data form for '{field.Storage}'"),
        };
    }

    private static byte[] Integer(long value, int size)
    {
        var bytes = new byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
        return bytes[..size];
    }

    private static CompilerException Contract(string message) =>
        new(new CompilerDiagnostic(DiagnosticCode.RuntimeContract, message));
}

internal sealed class EmptyPreinitializedStaticDataBuilder : IPreinitializedStaticDataBuilder
{
    public static EmptyPreinitializedStaticDataBuilder Instance { get; } = new();

    private EmptyPreinitializedStaticDataBuilder()
    {
    }

    public void Build()
    {
    }
}
