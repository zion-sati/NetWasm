// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/coreclr/System.Private.CoreLib/src/System/Collections/Generic/Comparer.CoreCLR.cs
// NetWasm: the runtime part of Comparer<T> (CoreCLR's file), with NetWasm's Default.

using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    public abstract partial class Comparer<T> : IComparer, IComparer<T>
    {
#if NETWASM
        // NetWasm: the compiler replaces this call for each closed T with the comparer upstream's ComparerHelpers would
        // create (DefaultComparerCallRewriter), and devirtualizes calls on Default; code it cannot close keeps the
        // object comparer, as there is no reflection to create one.
        [Intrinsic]
        private static Comparer<T> CreateDefaultComparer() => new ObjectComparer<T>();

        public static Comparer<T> Default { [Intrinsic] get; } = CreateDefaultComparer();
#else
        // This method is special cased in R2R, with its implementation replaced by IL helper
        [Intrinsic]
        private static Comparer<T> Create() => (Comparer<T>)ComparerHelpers.CreateDefaultComparer(typeof(T));

        // To minimize generic instantiation overhead of creating the comparer per type, we keep the generic portion of the code as small
        // as possible and define most of the creation logic in a non-generic class.
        public static Comparer<T> Default { [Intrinsic] get; } = Create();
#endif
    }

    internal sealed partial class EnumComparer<T> : Comparer<T> where T : struct, Enum
    {
        public override int Compare(T x, T y)
        {
            return RuntimeHelpers.EnumCompareTo(x, y);
        }
    }
}
