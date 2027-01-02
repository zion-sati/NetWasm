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
    internal record NonNull : ScalarConstant;
    // Such an object whose exact class is known, a boxed value's included: a callee every caller passes one of the same
    // class knows what the parameter's GetType() returns.
    internal sealed record ExactObject(CliTypeIdentity Type) : NonNull;
    // Objects of two or more classes known apart. It says no more of the parameter than NonNull does; it is kept apart
    // from it so that a callee that relied on one class is not passed another unseen (IBrokenRelianceFinder).
    internal sealed record ObjectOfSeveralTypes : NonNull;
    // A span of a known length, whatever it holds: a callee's reads of its Length and IsEmpty are constants, and its other
    // reads are left as they are.
    internal sealed record SpanLength(int Length) : ScalarConstant;
    // A struct whose every field is zero or null, as default(T) is: a callee's reads of its fields are constants.
    internal sealed record DefaultStruct : ScalarConstant;
    // A literal from ldstr; its identity follows the runtime's literal interning.
    internal sealed record String(string Value) : ScalarConstant;
    // typeof(T), for a T with no generic parameters: what ConstantCallEvaluator holds while it follows a method that
    // compares types. No call is replaced by one.
    internal sealed record TypeOf(CliTypeIdentity Type) : ScalarConstant;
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
