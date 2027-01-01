// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm
{
    // What C# or a program may name and a barebones program cannot have. nwc refuses a program that reaches one, and says why.
    internal static class Unsupported
    {
        internal static string Text() => null;
        internal static string BuilderText() => null;
        internal static void ValueText() { }
        internal static int Digits() => 0;
        internal static System.Collections.Generic.EqualityComparer<T> Comparer<T>() => null;
        internal static System.Collections.Generic.Comparer<T> OrderComparer<T>() => null;
        internal static int Order() => 0;
        internal static System.Collections.Generic.IEnumerator<T> Enumerator<T>() => null;
    }
}
