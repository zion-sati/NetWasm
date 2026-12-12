// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Core;

// One argument a known-argument copy fixes: its index as ldarg numbers it (an instance method's this is 0).
public readonly record struct KnownArgument(int Index, KnownValue Value);

// The arguments a known-argument copy fixes, ordered by index, compared by content: two copies of one method over the
// same values are one copy. Each value is the argument's on entry; the body may store another to it.
public sealed class KnownArgumentSet : IEquatable<KnownArgumentSet>
{
    private KnownArgumentSet(ImmutableArray<KnownArgument> arguments, string canonicalText)
    {
        Arguments = arguments;
        CanonicalText = canonicalText;
    }

    public ImmutableArray<KnownArgument> Arguments { get; }

    // "[index=value;...]", appended to the copy's canonical name.
    public string CanonicalText { get; }

    public static KnownArgumentSet Of(IEnumerable<KnownArgument> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var ordered = arguments.OrderBy(static argument => argument.Index).ToImmutableArray();
        if (ordered.IsEmpty)
        {
            throw new ArgumentException("A known-argument copy fixes at least one argument.", nameof(arguments));
        }
        for (var index = 0; index < ordered.Length; index++)
        {
            ArgumentNullException.ThrowIfNull(ordered[index].Value, nameof(arguments));
            ArgumentOutOfRangeException.ThrowIfNegative(ordered[index].Index, nameof(arguments));
            if (index > 0 && ordered[index - 1].Index == ordered[index].Index)
            {
                throw new ArgumentException($"Argument {ordered[index].Index} is fixed twice.", nameof(arguments));
            }
        }
        return new(ordered, $"[{string.Join(';', ordered.Select(static argument => $"{argument.Index}={argument.Value.CanonicalText}"))}]");
    }

    // The value the copy fixes for an argument, if it fixes one.
    public KnownValue? ValueOf(int index)
    {
        foreach (var argument in Arguments)
        {
            if (argument.Index == index)
            {
                return argument.Value;
            }
        }
        return null;
    }

    public bool Equals(KnownArgumentSet? other) =>
        other is not null && StringComparer.Ordinal.Equals(CanonicalText, other.CanonicalText);

    public override bool Equals(object? obj) => Equals(obj as KnownArgumentSet);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(CanonicalText);

    public override string ToString() => CanonicalText;
}
