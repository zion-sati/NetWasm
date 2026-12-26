// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;

namespace NetWasm.Compiler.Core;

// The kinds of known values; compiled units write a value's kind before its parts.
public enum KnownValueKind : byte
{
    Null,
    ExactObject,
    Delegate,
    Constant,
    TypeAnswers,
    ObjectOrNull,
}

// A value the compiler knows an argument holds at every call that reaches a known-argument copy
// (MethodInstanceModel.KnownArguments). Values do not nest: a delegate's target is never a delegate, so every value is
// one an allocation, ldftn or getter in the program makes, a constant its parameter's type defines, or answers to type tests
// the program holds, and the copies a program can have are finite.
public abstract record KnownValue
{
    private protected KnownValue()
    {
    }

    public abstract KnownValueKind Kind { get; }

    // Deterministic text from canonical names; part of the copy's canonical name.
    public abstract string CanonicalText { get; }

    // The class the value's object has exactly, where it is an object (null for null).
    public abstract CliTypeIdentity? ExactType { get; }
}

// ldnull.
public sealed record KnownNull : KnownValue
{
    public static KnownNull Instance { get; } = new();

    private KnownNull()
    {
    }

    public override KnownValueKind Kind => KnownValueKind.Null;

    public override string CanonicalText => "null";

    public override CliTypeIdentity? ExactType => null;
}

// An object, not null, whose class is exactly Type: what newobj of a class makes.
public sealed record KnownExactObject : KnownValue
{
    public KnownExactObject(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        Type = type;
    }

    public CliTypeIdentity Type { get; }

    public override KnownValueKind Kind => KnownValueKind.ExactObject;

    public override string CanonicalText => $"exact:{Type.CanonicalName}";

    public override CliTypeIdentity? ExactType => Type;
}

// A delegate of exactly Type over Method, never multicast: what newobj of the delegate type makes from ldftn of the
// method (or ldvirtftn over an object of a known class). Invoking it calls the method: an instance method with the
// delegate's target as its this, a static one with the target as its first argument when it takes one more parameter
// than Invoke (closed over it), or with Invoke's arguments alone.
public sealed record KnownDelegateObject : KnownValue
{
    public KnownDelegateObject(CliTypeIdentity type, MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(method);
        if (method.KnownArguments is not null)
        {
            throw new ArgumentException("A delegate binds a method, never a known-argument copy.", nameof(method));
        }
        Type = type;
        Method = method;
    }

    public CliTypeIdentity Type { get; }

    public MethodInstanceModel Method { get; }

    public override KnownValueKind Kind => KnownValueKind.Delegate;

    public override string CanonicalText => $"delegate:{Type.CanonicalName}:{Method.CanonicalName}";

    public override CliTypeIdentity? ExactType => Type;

    public bool Equals(KnownDelegateObject? other) =>
        other is not null && Type.Equals(other.Type) && Method.CanonicalName == other.Method.CanonicalName;

    public override int GetHashCode() => HashCode.Combine(Type, Method.CanonicalName);
}

// An int32 as ldc.i4 pushes it, for an enum or bool parameter: one of the values the parameter's type defines.
public sealed record KnownInt32(int Value) : KnownValue
{
    public override KnownValueKind Kind => KnownValueKind.Constant;

    public override string CanonicalText => $"i4:{Value.ToString(CultureInfo.InvariantCulture)}";

    public override CliTypeIdentity? ExactType => null;
}

// Null, or an object whose class is exactly Type, as what a value's declared type says where no class derives from it.
public sealed record KnownObjectOrNull : KnownValue
{
    public KnownObjectOrNull(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        Type = type;
    }

    public CliTypeIdentity Type { get; }

    public override KnownValueKind Kind => KnownValueKind.ObjectOrNull;

    public override string CanonicalText => $"exactOrNull:{Type.CanonicalName}";

    public override CliTypeIdentity? ExactType => null;
}

// Whether every object an argument can hold passes a test for a type (isinst), or none does.
public readonly record struct KnownTypeAnswer(CliTypeIdentity Tested, bool Passes);

// Null, or an object each of the tests has the answer for: what a value's declared type decides of the tests a callee
// makes. The answers name the value, not the type that decided them, so callers that pass a List<int> and a
// HashSet<int> to a method that tests for ICollection<int> share one copy of it. Null has no answer: isinst leaves it null.
public sealed record KnownTypeAnswers : KnownValue
{
    public KnownTypeAnswers(IEnumerable<KnownTypeAnswer> answers)
    {
        ArgumentNullException.ThrowIfNull(answers);
        Answers = [.. answers.OrderBy(static answer => answer.Tested.CanonicalName, StringComparer.Ordinal)];
        if (Answers.IsEmpty)
        {
            throw new ArgumentException("A value of known answers has at least one.", nameof(answers));
        }
        CanonicalText = $"tests:{string.Join(',', Answers.Select(static answer => $"{(answer.Passes ? '+' : '-')}{answer.Tested.CanonicalName}"))}";
    }

    // One for each type tested, ordered by its canonical name.
    public ImmutableArray<KnownTypeAnswer> Answers { get; }

    public override KnownValueKind Kind => KnownValueKind.TypeAnswers;

    public override string CanonicalText { get; }

    public override CliTypeIdentity? ExactType => null;

    // Whether an object of the value passes a test for the type, where the value says.
    public bool? AnswerOf(CliTypeIdentity tested)
    {
        ArgumentNullException.ThrowIfNull(tested);
        foreach (var answer in Answers)
        {
            if (answer.Tested.Equals(tested))
            {
                return answer.Passes;
            }
        }
        return null;
    }

    public bool Equals(KnownTypeAnswers? other) =>
        other is not null && StringComparer.Ordinal.Equals(CanonicalText, other.CanonicalText);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(CanonicalText);
}
