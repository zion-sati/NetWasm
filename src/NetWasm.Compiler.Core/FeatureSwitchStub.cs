// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Core;

// One feature switch condition of an ILLink.Substitutions.xml element: the switch has the value, or, for a value marked
// featuredefault="true", the project does not set the switch at all.
public readonly record struct FeatureSwitchCondition(string Feature, bool Value, bool IsDefault = false)
{
    public bool Holds(ImmutableDictionary<string, bool> switches) =>
        switches.TryGetValue(Feature, out var value) ? value == Value : IsDefault;
}

// An ILLink.Substitutions.xml method stub: where every condition holds (a feature switch with the given value, from the
// substitution's assembly, type and method elements), a Boolean method returns Result and a void method does nothing
// (its Result is false and unused).
public sealed record FeatureSwitchStub(ImmutableArray<FeatureSwitchCondition> Conditions, bool Result)
{
    public bool Equals(FeatureSwitchStub? other) =>
        other is not null && Result == other.Result && Conditions.SequenceEqual(other.Conditions);

    public override int GetHashCode() =>
        Conditions.Aggregate(Result.GetHashCode(), (hash, condition) => HashCode.Combine(hash, condition));

    // The stub's result where the folded switches meet every condition, or null.
    public bool? Select(ImmutableDictionary<string, bool> switches) =>
        Conditions.All(condition => condition.Holds(switches)) ? Result : null;
}
