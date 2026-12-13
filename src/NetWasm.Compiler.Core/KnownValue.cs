// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;

namespace NetWasm.Compiler.Core;

// The kinds of known values; compiled units write a value's kind before its parts.
public enum KnownValueKind : byte
{
    Null,
    ExactObject,
    Delegate,
    Constant,
}

// A value the compiler knows an argument holds at every call that reaches a known-argument copy
// (MethodInstanceModel.KnownArguments). Values do not nest: a delegate's target is never a delegate, so every value is
// one an allocation, ldftn or getter in the program makes, or a constant its parameter's type defines, and the copies a
// program can have are finite.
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
