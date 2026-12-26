// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

// Equal answers can be written differently: one type identity says how its enum is stored where the enum's own assembly named it, and
// does not where another did, and which of the two a layout has is which the analysis met first. So answers whose bytes differ are read
// and compared as a compiled unit's are, by the names of their types.
internal sealed class KeptLayoutMatcher : IKeptLayoutMatcher
{
    private static readonly NoMethods Methods = new();
    private static readonly NoFields Fields = new();

    public bool Match(UnitQueryKind kind, ReadOnlyMemory<byte> first, ReadOnlyMemory<byte> second)
    {
        if (first.Span.SequenceEqual(second.Span)) return true;
        var (one, other) = (Read(kind, first), Read(kind, second));
        return one.Answer.Equals(other.Answer) && StoredAlike(one.Type, other.Type);
    }

    // Two types of one name. An enum shows how it is stored only in its own assembly, so where one of them does not, nothing differs.
    private static bool StoredAlike(CliTypeIdentity? first, CliTypeIdentity? second) => first is null ||
        first.IsValueType == second!.IsValueType &&
        (first.StackStorageType is not { } storage || second.StackStorageType is not { } other || storage.Equals(other)) &&
        StoredAlike(first.ElementType, second.ElementType) &&
        (first.TypeArguments.IsDefault || first.TypeArguments.Zip(second.TypeArguments).All(static pair => StoredAlike(pair.First, pair.Second)));

    private static (UnitAnswer Answer, CliTypeIdentity? Type) Read(UnitQueryKind kind, ReadOnlyMemory<byte> bytes)
    {
        var answer = new UnitFingerprintBuilder();
        CliTypeIdentity? type = null;
        switch (UnitAnswerCodec.Decode(kind, "", bytes.Span, Methods, Fields))
        {
            case ObjectLayout layout: answer.Add(layout); break;
            case ValueLayout layout: answer.Add(layout); type = layout.Type; break;
            case FieldLayout layout: answer.Add(layout); type = layout.Type; break;
            default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "The answer is not about how objects are laid out.");
        }
        return (answer.Answer(), type);
    }
}
