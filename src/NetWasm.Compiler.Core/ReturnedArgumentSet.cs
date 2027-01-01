// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Core;

// The arguments a returned-argument copy takes by value and returns: their indexes as ldarg numbers them, in order, what the copy
// returns, the method's own result first if it has one, and the method's own signature, which takes each by reference. Two copies of one method over the same arguments are one copy.
public sealed class ReturnedArgumentSet : IEquatable<ReturnedArgumentSet>
{
    public ReturnedArgumentSet(ImmutableArray<int> arguments, ImmutableArray<CliTypeIdentity> values, MethodSignatureModel signature)
    {
        if (arguments.IsDefaultOrEmpty || !arguments.SequenceEqual(arguments.Distinct().Order()))
            throw new ArgumentException("A returned-argument copy returns at least one argument, each once and in order.", nameof(arguments));
        if (values.IsDefault || values.Length < arguments.Length)
            throw new ArgumentException("A returned-argument copy returns a value for each argument.", nameof(values));
        Arguments = arguments;
        Values = values;
        Signature = signature ?? throw new ArgumentNullException(nameof(signature));
        CanonicalText = $"[returns {string.Join(',', arguments)}]";
    }

    public ImmutableArray<int> Arguments { get; }

    public ImmutableArray<CliTypeIdentity> Values { get; }

    public MethodSignatureModel Signature { get; }

    // Appended to the copy's canonical name.
    public string CanonicalText { get; }

    public bool Equals(ReturnedArgumentSet? other) => other is not null && Arguments.SequenceEqual(other.Arguments);

    public override bool Equals(object? obj) => Equals(obj as ReturnedArgumentSet);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(CanonicalText);

    public override string ToString() => CanonicalText;
}
