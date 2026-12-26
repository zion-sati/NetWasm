// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Text
{
    // What value.ToString() becomes where the compiler knows the few types the value can be of and each prints its type's
    // name: one call for each type but the last, whose name the first call is given. A null value throws, as ToString() does.
    internal static class KnownTypeText
    {
        internal static string Choose<T>(string otherwise, object value, string name) =>
            value.GetType() == typeof(T) ? name : otherwise;
    }
}
