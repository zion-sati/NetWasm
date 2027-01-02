// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// An extern member without an attribute is one nwc implements.
#pragma warning disable CS0626
// There is no hash code.
#pragma warning disable CS0659, CS0661
using System.Collections;
using System.Collections.Generic;

namespace System
{
    public sealed class String : IEnumerable<char>, IEquatable<string>
    {
        [System.Runtime.CompilerServices.IndexerName("Chars")]
        public extern char this[int index] { get; }

        public extern int Length { get; }

        // A new string of the characters, which the program deletes, also when there are none.
#pragma warning disable CS0824 // The constructor is extern: a new string's size depends on the characters.
        public extern String(ReadOnlySpan<char> value);
#pragma warning restore CS0824

        // What nwc calls for the constructor. A string is the number of its type, its length, its characters and a zero.
        private static unsafe string Ctor(ReadOnlySpan<char> value)
        {
            string text = NetWasm.ObjectAllocator.AllocateString(value.Length);
            fixed (char* characters = text) value.CopyTo(new Span<char>(characters, value.Length));
            return text;
        }

        public static implicit operator ReadOnlySpan<char>(string value) => MemoryExtensions.AsSpan(value);

        // An interpolated string or a text of values is one that nobody sees being made.
        internal static string Format(string format, object value0, object value1) => NetWasm.Unsupported.Text();

        // By the characters, as every comparison here is.
        public static unsafe bool Equals(string left, string right)
        {
            if ((object)left == (object)right) return true;
            if ((object)left == null || (object)right == null || left.Length != right.Length) return false;
            fixed (char* first = left, second = right)
            {
                for (int i = 0; i < left.Length; i++)
                {
                    if (first[i] != second[i]) return false;
                }
            }

            return true;
        }

        public static bool operator ==(string left, string right) => Equals(left, right);
        public static bool operator !=(string left, string right) => !Equals(left, right);

        public bool Equals(string value) => Equals(this, value);
        public override bool Equals(object value) => Equals(this, value as string);

        // The same in every run, unlike .NET's.
        public override int GetHashCode()
        {
            uint hash = 2166136261;
            foreach (char value in this.AsSpan()) hash = (hash ^ value) * 16777619;
            return (int)hash;
        }

        // C# asks for these before it takes a loop over a string, and then loops without them.
        IEnumerator<char> IEnumerable<char>.GetEnumerator() => NetWasm.Unsupported.Enumerator<char>();

        IEnumerator IEnumerable.GetEnumerator() => NetWasm.Unsupported.Enumerator<char>();

        internal static unsafe bool IsLiteral(void* text) => (nuint)text - (nuint)LiteralsStart() < (nuint)(LiteralsEnd() - LiteralsStart());

        // The addresses between which the compiler puts the program's literals.
        private static extern nint LiteralsStart();

        private static extern nint LiteralsEnd();
    }
}
