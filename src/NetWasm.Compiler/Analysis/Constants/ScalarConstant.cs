// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal abstract record ScalarConstant
{
    internal sealed record Int32(int Value) : ScalarConstant;
    internal sealed record Null : ScalarConstant;
    // A reference that is not null: an object newobj or newarr made, or a literal. It is a fact, not a value: a
    // parameter every caller passes one for keeps its loads and loses only its tests against null.
    internal sealed record NonNull : ScalarConstant;
    // A span of characters with no elements: default(ReadOnlySpan<char>), ReadOnlySpan<char>.Empty or "" converted. A
    // callee reading only its Length or IsEmpty sees 0 and true whichever it is.
    internal sealed record EmptySpan : ScalarConstant;
    // A literal from ldstr; its identity follows the runtime's literal interning.
    internal sealed record String(string Value) : ScalarConstant;
    // A ReadOnlySpan<byte> over read-only static data, such as a UTF-8 literal.
    internal sealed record Bytes(ImmutableArray<byte> Value) : ScalarConstant
    {
        public bool Equals(Bytes? other) => other is not null && Value.SequenceEqual(other.Value);
        public override int GetHashCode() => Value.Aggregate(Value.Length, (hash, value) => hash * 31 + value);
    }
}

internal sealed record ConstantCallEvaluation(
    MethodInstanceModel Method,
    ImmutableArray<ScalarConstant?> Arguments)
{
    // For each argument, the declared parameter of the calling method whose value it passes on unchanged, or -1;
    // default when the call passes on none.
    public ImmutableArray<int> ForwardedParameters { get; init; }

    // A virtual call's dispatch site key (DispatchCallSiteModel.Key): Method is its declaration, and its targets are
    // the site's. Null for a call with one target.
    public string? DispatchSite { get; init; }
}
