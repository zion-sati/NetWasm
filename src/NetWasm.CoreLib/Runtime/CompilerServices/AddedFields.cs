// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Diagnostics;

namespace System.Runtime.CompilerServices;

/// <summary>
/// The fields hot reload added to classes of the running program. Its objects have no room for them, so an object's values are
/// kept beside it, as desktop .NET does: one never written reads as the type's default, and MemberwiseClone does not copy them.
/// The compiler calls this for each access of such a field (AddedFieldAccessRewriter); no other program holds it.
/// </summary>
internal static class AddedFields
{
    private static readonly ConditionalWeakTable<object, Value> s_values = new();

    // Reading a field that nothing wrote keeps nothing for its object.
    [StackTraceHidden]
    internal static T Load<T>(object owner, string field) => Look(owner, field) is { } value ? Storage<T>(value) : default!;

    [StackTraceHidden]
    internal static void Store<T>(object owner, T value, string field) => Reference<T>(owner, field) = value;

    [StackTraceHidden]
    internal static ref T Reference<T>(object owner, string field) => ref Storage<T>(Find(owner, field));

    // A reference is in the value's one field and a T without references in an array of its size, so a first field of its
    // type brings the program no new type. Only a struct with references does.
    [StackTraceHidden]
    private static ref T Storage<T>(Value value)
    {
        if (!RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            return ref Unsafe.As<byte, T>(ref Bytes(value, Unsafe.SizeOf<T>())[0]);
        if (!typeof(T).IsValueType) return ref Unsafe.As<object?, T>(ref value.Held);
        return ref ((StrongBox<T>)(value.Held ??= new StrongBox<T>())).Value!;
    }

    [StackTraceHidden]
    private static byte[] Bytes(Value value, int size) => Unsafe.As<byte[]>(value.Held ??= new byte[size]);

    [StackTraceHidden]
    private static Value Find(object owner, string field)
    {
        if (Look(owner, field) is { } found) return found;
        s_values.TryGetValue(owner, out Value? first);
        var added = new Value(field) { Next = first };
        s_values.AddOrUpdate(owner, added);
        return added;
    }

    [StackTraceHidden]
    private static Value? Look(object owner, string field)
    {
        if (owner is null) throw new NullReferenceException();
        s_values.TryGetValue(owner, out Value? value);
        while (value is not null && value.Field != field) value = value.Next;
        return value;
    }

    private sealed class Value(string field)
    {
        internal readonly string Field = field;
        internal Value? Next { get; init; }
        internal object? Held;
    }
}
