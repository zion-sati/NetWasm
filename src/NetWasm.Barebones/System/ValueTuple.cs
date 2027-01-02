// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Generic;

namespace System
{
    // What C# makes of tuples: the elements, and nothing that formats them. C# compares two tuples element by element itself; a record
    // with a tuple in it calls Equals. The core library's own file needs hash codes and its resources. A tuple of more than seven
    // elements keeps the others in Rest, which is a tuple again.
    public struct ValueTuple<T1> : IEquatable<ValueTuple<T1>>
    {
        public T1 Item1;

        public ValueTuple(T1 item1)
        {
            Item1 = item1;
        }

        public readonly bool Equals(ValueTuple<T1> other) =>
            EqualityComparer<T1>.Default.Equals(Item1, other.Item1);

        public override readonly int GetHashCode() => HashCode.Combine(Item1);
    }

    public struct ValueTuple<T1, T2> : IEquatable<ValueTuple<T1, T2>>
    {
        public T1 Item1;
        public T2 Item2;

        public ValueTuple(T1 item1, T2 item2)
        {
            Item1 = item1;
            Item2 = item2;
        }

        public readonly bool Equals(ValueTuple<T1, T2> other) =>
            EqualityComparer<T1>.Default.Equals(Item1, other.Item1) &&
            EqualityComparer<T2>.Default.Equals(Item2, other.Item2);

        public override readonly int GetHashCode() => HashCode.Combine(Item1, Item2);
    }

    public struct ValueTuple<T1, T2, T3> : IEquatable<ValueTuple<T1, T2, T3>>
    {
        public T1 Item1;
        public T2 Item2;
        public T3 Item3;

        public ValueTuple(T1 item1, T2 item2, T3 item3)
        {
            Item1 = item1;
            Item2 = item2;
            Item3 = item3;
        }

        public readonly bool Equals(ValueTuple<T1, T2, T3> other) =>
            EqualityComparer<T1>.Default.Equals(Item1, other.Item1) &&
            EqualityComparer<T2>.Default.Equals(Item2, other.Item2) &&
            EqualityComparer<T3>.Default.Equals(Item3, other.Item3);

        public override readonly int GetHashCode() => HashCode.Combine(Item1, Item2, Item3);
    }

    public struct ValueTuple<T1, T2, T3, T4> : IEquatable<ValueTuple<T1, T2, T3, T4>>
    {
        public T1 Item1;
        public T2 Item2;
        public T3 Item3;
        public T4 Item4;

        public ValueTuple(T1 item1, T2 item2, T3 item3, T4 item4)
        {
            Item1 = item1;
            Item2 = item2;
            Item3 = item3;
            Item4 = item4;
        }

        public readonly bool Equals(ValueTuple<T1, T2, T3, T4> other) =>
            EqualityComparer<T1>.Default.Equals(Item1, other.Item1) &&
            EqualityComparer<T2>.Default.Equals(Item2, other.Item2) &&
            EqualityComparer<T3>.Default.Equals(Item3, other.Item3) &&
            EqualityComparer<T4>.Default.Equals(Item4, other.Item4);

        public override readonly int GetHashCode() => HashCode.Combine(Item1, Item2, Item3, Item4);
    }

    public struct ValueTuple<T1, T2, T3, T4, T5> : IEquatable<ValueTuple<T1, T2, T3, T4, T5>>
    {
        public T1 Item1;
        public T2 Item2;
        public T3 Item3;
        public T4 Item4;
        public T5 Item5;

        public ValueTuple(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5)
        {
            Item1 = item1;
            Item2 = item2;
            Item3 = item3;
            Item4 = item4;
            Item5 = item5;
        }

        public readonly bool Equals(ValueTuple<T1, T2, T3, T4, T5> other) =>
            EqualityComparer<T1>.Default.Equals(Item1, other.Item1) &&
            EqualityComparer<T2>.Default.Equals(Item2, other.Item2) &&
            EqualityComparer<T3>.Default.Equals(Item3, other.Item3) &&
            EqualityComparer<T4>.Default.Equals(Item4, other.Item4) &&
            EqualityComparer<T5>.Default.Equals(Item5, other.Item5);

        public override readonly int GetHashCode() => HashCode.Combine(Item1, Item2, Item3, Item4, Item5);
    }

    public struct ValueTuple<T1, T2, T3, T4, T5, T6> : IEquatable<ValueTuple<T1, T2, T3, T4, T5, T6>>
    {
        public T1 Item1;
        public T2 Item2;
        public T3 Item3;
        public T4 Item4;
        public T5 Item5;
        public T6 Item6;

        public ValueTuple(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6)
        {
            Item1 = item1;
            Item2 = item2;
            Item3 = item3;
            Item4 = item4;
            Item5 = item5;
            Item6 = item6;
        }

        public readonly bool Equals(ValueTuple<T1, T2, T3, T4, T5, T6> other) =>
            EqualityComparer<T1>.Default.Equals(Item1, other.Item1) &&
            EqualityComparer<T2>.Default.Equals(Item2, other.Item2) &&
            EqualityComparer<T3>.Default.Equals(Item3, other.Item3) &&
            EqualityComparer<T4>.Default.Equals(Item4, other.Item4) &&
            EqualityComparer<T5>.Default.Equals(Item5, other.Item5) &&
            EqualityComparer<T6>.Default.Equals(Item6, other.Item6);

        public override readonly int GetHashCode() => HashCode.Combine(Item1, Item2, Item3, Item4, Item5, Item6);
    }

    public struct ValueTuple<T1, T2, T3, T4, T5, T6, T7> : IEquatable<ValueTuple<T1, T2, T3, T4, T5, T6, T7>>
    {
        public T1 Item1;
        public T2 Item2;
        public T3 Item3;
        public T4 Item4;
        public T5 Item5;
        public T6 Item6;
        public T7 Item7;

        public ValueTuple(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6, T7 item7)
        {
            Item1 = item1;
            Item2 = item2;
            Item3 = item3;
            Item4 = item4;
            Item5 = item5;
            Item6 = item6;
            Item7 = item7;
        }

        public readonly bool Equals(ValueTuple<T1, T2, T3, T4, T5, T6, T7> other) =>
            EqualityComparer<T1>.Default.Equals(Item1, other.Item1) &&
            EqualityComparer<T2>.Default.Equals(Item2, other.Item2) &&
            EqualityComparer<T3>.Default.Equals(Item3, other.Item3) &&
            EqualityComparer<T4>.Default.Equals(Item4, other.Item4) &&
            EqualityComparer<T5>.Default.Equals(Item5, other.Item5) &&
            EqualityComparer<T6>.Default.Equals(Item6, other.Item6) &&
            EqualityComparer<T7>.Default.Equals(Item7, other.Item7);

        public override readonly int GetHashCode() => HashCode.Combine(Item1, Item2, Item3, Item4, Item5, Item6, Item7);
    }

    public struct ValueTuple<T1, T2, T3, T4, T5, T6, T7, TRest> : IEquatable<ValueTuple<T1, T2, T3, T4, T5, T6, T7, TRest>> where TRest : struct
    {
        public T1 Item1;
        public T2 Item2;
        public T3 Item3;
        public T4 Item4;
        public T5 Item5;
        public T6 Item6;
        public T7 Item7;
        public TRest Rest;

        public ValueTuple(T1 item1, T2 item2, T3 item3, T4 item4, T5 item5, T6 item6, T7 item7, TRest rest)
        {
            Item1 = item1;
            Item2 = item2;
            Item3 = item3;
            Item4 = item4;
            Item5 = item5;
            Item6 = item6;
            Item7 = item7;
            Rest = rest;
        }

        public readonly bool Equals(ValueTuple<T1, T2, T3, T4, T5, T6, T7, TRest> other) =>
            EqualityComparer<T1>.Default.Equals(Item1, other.Item1) &&
            EqualityComparer<T2>.Default.Equals(Item2, other.Item2) &&
            EqualityComparer<T3>.Default.Equals(Item3, other.Item3) &&
            EqualityComparer<T4>.Default.Equals(Item4, other.Item4) &&
            EqualityComparer<T5>.Default.Equals(Item5, other.Item5) &&
            EqualityComparer<T6>.Default.Equals(Item6, other.Item6) &&
            EqualityComparer<T7>.Default.Equals(Item7, other.Item7) &&
            EqualityComparer<TRest>.Default.Equals(Rest, other.Rest);

        public override readonly int GetHashCode() => HashCode.Combine(Item1, Item2, Item3, Item4, Item5, Item6, Item7, Rest);
    }
}
