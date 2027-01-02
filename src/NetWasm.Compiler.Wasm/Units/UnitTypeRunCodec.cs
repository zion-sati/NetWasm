// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

namespace NetWasm.Compiler.Wasm.Units;

// The runs of type ids that a type test compares with.
internal static class UnitTypeRunCodec
{
    internal static void Write(UnitModelWriter writer, ImmutableArray<TypeRun> runs)
    {
        writer.Int(runs.Length);
        foreach (var run in runs)
        {
            writer.Bool(run.IsOneType);
            Number(writer, run.First);
            Number(writer, run.Last);
        }
    }

    internal static ImmutableArray<TypeRun> Read(UnitModelReader reader)
    {
        var runs = ImmutableArray.CreateBuilder<TypeRun>();
        for (var left = reader.Int(); left > 0; left--)
        {
            var isOneType = reader.Bool();
            var first = Number(reader);
            runs.Add(new(first, Number(reader), isOneType));
        }
        return runs.ToImmutable();
    }

    // A type's number or its last subtype's.
    internal static void Number(UnitModelWriter writer, ProgramNumber number)
    {
        writer.Byte((byte)number.Kind);
        writer.Number(number);
    }

    internal static ProgramNumber Number(UnitModelReader reader) => reader.Number((ProgramNumberKind)reader.Byte());
}
