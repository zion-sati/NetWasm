// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// NetWasm's runtime part of string, as String.CoreCLR.cs is CoreCLR's; String.cs and its partials
// are upstream's. The compiler supplies FastAllocateString, Length, the indexer and
// GetRawStringData, so their bodies only stand for the lowering, and Intern keeps its strings in
// a managed table.

using System.Numerics;
using System.Runtime.CompilerServices;

namespace System
{
    public sealed partial class String
    {
        // The allocation every string comes from, as CoreCLR's FCall: the compiler allocates a
        // zeroed string of the length, and throws OverflowException past MaxLength.
        [MethodImpl(MethodImplOptions.InternalCall)]
        internal static extern string FastAllocateString(int length);

        // Upstream Equals(a, b, StringComparison.OrdinalIgnoreCase) without the comparison switch, whose
        // culture-aware branches would make CultureInfo reachable from every case-insensitive dictionary.
        internal static bool EqualsOrdinalIgnoreCase(string? a, string? b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

            if (a is null || b is null || a.Length != b.Length)
            {
                return false;
            }

            return EqualsOrdinalIgnoreCaseNoLengthCheck(a, b);
        }

        public static readonly string Empty = "";

        public int Length
        {
            [Intrinsic]
            get { return 0; }
        }

        [Runtime.CompilerServices.IndexerName("Chars")]
        public char this[int index]
        {
            [Intrinsic]
            get { return default(char); }
        }

        // The interned strings, the program's own literals among them, as CoreCLR interns those: open addressing over a power
        // of two slots, at most half of them used. Hashed without a seed, as CoreCLR's table is; a HashSet would bring the
        // string comparers, array pools and locks into the application.
        private static string?[]? s_internedStrings;
        private static int s_internedStringCount;

        internal ref char GetRawStringData() =>
            throw new PlatformNotSupportedException();

        public static string Intern(string str)
        {
            ArgumentNullException.ThrowIfNull(str);
            return AddInternedString(s_internedStrings ?? InternLiterals(), str);
        }

        public static string? IsInterned(string str)
        {
            ArgumentNullException.ThrowIfNull(str);
            var table = s_internedStrings ?? InternLiterals();
            return table[FindInternedSlot(table, str)];
        }

        // The addresses between which the compiler puts the program's literals, one string object after another.
        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern nint LiteralsStart();

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern nint LiteralsEnd();

        // The table with every literal the program holds. CoreCLR interns a literal when code that names it first runs; here
        // they are all there from the first call.
        private static string?[] InternLiterals()
        {
            s_internedStrings = new string?[16];
            var end = LiteralsEnd();
            for (var address = LiteralsStart(); address < end;)
            {
                var literal = Unsafe.As<nint, string>(ref address);
                AddInternedString(s_internedStrings, literal);
                // The object's header, its length, its characters and the NUL after them, up to the next object.
                address = (address + nint.Size + sizeof(int) + ((literal.Length + 1) * sizeof(char)) + nint.Size - 1) & -nint.Size;
            }
            return s_internedStrings;
        }

        private static string AddInternedString(string?[] table, string str)
        {
            var slot = FindInternedSlot(table, str);
            if (table[slot] is { } interned)
            {
                return interned;
            }
            table[slot] = str;
            if (++s_internedStringCount > table.Length / 2)
            {
                s_internedStrings = GrowInternedStrings(table);
            }
            return str;
        }

        // The slot that holds an equal string, or the free one where it belongs. The multiplication carries every bit of the
        // hash into the high bits the slot is taken from: a string's last character may change only the hash's upper half.
        private static int FindInternedSlot(string?[] table, string str)
        {
            var slot = (int)((uint)str.GetNonRandomizedHashCode() * 0x9E3779B9 >> (BitOperations.LeadingZeroCount((uint)table.Length) + 1));
            while (table[slot] is { } interned && !Equals(interned, str))
            {
                slot = (slot + 1) & (table.Length - 1);
            }
            return slot;
        }

        private static string?[] GrowInternedStrings(string?[] table)
        {
            var grown = new string?[table.Length * 2];
            foreach (var interned in table)
            {
                if (interned is not null)
                {
                    grown[FindInternedSlot(grown, interned)] = interned;
                }
            }
            return grown;
        }
    }
}
