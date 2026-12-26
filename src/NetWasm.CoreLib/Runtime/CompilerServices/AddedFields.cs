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

    [StackTraceHidden]
    internal static T Load<T>(object owner, string field) => Reference<T>(owner, field);

    [StackTraceHidden]
    internal static void Store<T>(object owner, T value, string field) => Reference<T>(owner, field) = value;

    [StackTraceHidden]
    internal static ref T Reference<T>(object owner, string field)
    {
        if (owner is null) throw new NullReferenceException();
        // The list's head holds no field.
        if (!s_values.TryGetValue(owner, out Value? value)) s_values.Add(owner, value = new Value(""));
        while (value.Next is { } next)
        {
            if (next.Field == field) return ref ((Value<T>)next).Held;
            value = next;
        }
        var added = new Value<T>(field);
        value.Next = added;
        return ref added.Held;
    }

    private class Value(string field)
    {
        internal readonly string Field = field;
        internal Value? Next;
    }

    private sealed class Value<T>(string field) : Value(field)
    {
        internal T Held = default!;
    }
}
