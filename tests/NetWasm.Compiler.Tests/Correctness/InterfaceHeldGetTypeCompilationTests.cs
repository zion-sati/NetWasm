// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// GetType() answers the runtime type of a boxed value held through an interface-, object-, ValueType- or Enum-typed
// holder (a parameter, a local, a generic parameter constrained to an interface, a field, an array element, an out
// parameter), and Type equality (ReferenceEquals, ==, Equals) and is/as on the same values agree with desktop .NET.
// The sole-allocated-type reduction once named the program's only allocated reference type that implements the holder's
// interface (string, for IConvertible), leaving out the boxed value types the program also creates.
public sealed class InterfaceHeldGetTypeCompilationTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void GetTypeOfBoxedValuesThroughHoldersBehavesAsDesktop() =>
        runner.Run(new("InterfaceHeldGetType", "InterfaceHeldGetType", Source, [0, 1, 7])
        {
            ExposesLegacyTrace = false,
            // DateTime's IConvertible.ToType(typeof(string)) formats the date, which reaches local time and WASI.
            PlatformWorld = true,
            Matrix = new(CorpusMatrixProfile.Extended),
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace InterfaceHeldGetType;

        public enum Color { Red, Green }

        public struct Point : IComparable
        {
            public int X;
            public int CompareTo(object? other) => 0;
        }

        public sealed class Holder
        {
            public IConvertible Convertible = 1.5;
            public object Value = new Point();
            public IComparable Comparable = Color.Green;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool SameConvertible(IConvertible a, Type b) => ReferenceEquals(a.GetType(), b);
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool SameObject(object a, Type b) => ReferenceEquals(a.GetType(), b);
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool SameValueType(ValueType a, Type b) => a.GetType() == b;
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool SameEnum(Enum a, Type b) => a.GetType().Equals(b);
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool SameComparable(IComparable a, Type b) => a.GetType() == b;
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool SameConstrained<T>(T a, Type b) where T : IConvertible => ReferenceEquals(a.GetType(), b);
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool IsString(IConvertible a) => a.GetType() == typeof(string);
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool IsDateTime(IConvertible a) => a.GetType() == typeof(DateTime);
            [MethodImpl(MethodImplOptions.NoInlining)] private static void Out(int input, out IConvertible value) => value = input > 3 ? "text" : (IConvertible)new DateTime(2024, 2, 29);

            private static int Bits(params bool[] values)
            {
                var bits = 0;
                for (var index = 0; index < values.Length; index++) bits |= values[index] ? 1 << index : 0;
                return bits;
            }

            public static int Run(int input)
            {
                var hash = 17;
                var date = new DateTime(2024, 2, 29, 12, 30, 45, DateTimeKind.Utc);
                IConvertible convertible = date;
                hash = hash * 31 + Bits(SameConvertible(convertible, typeof(string)), SameConvertible(convertible, typeof(DateTime)),
                    SameConvertible("text", typeof(string)), SameConvertible(input, typeof(int)), SameConvertible(Color.Red, typeof(Color)));
                hash = hash * 31 + Bits(SameObject(date, typeof(DateTime)), SameObject(new Point(), typeof(Point)), SameObject("s", typeof(string)),
                    SameValueType(date, typeof(DateTime)), SameValueType(input, typeof(string)), SameEnum(Color.Green, typeof(Color)),
                    SameComparable(Color.Red, typeof(Color)), SameComparable(new Point(), typeof(Point)), SameComparable("s", typeof(string)));
                hash = hash * 31 + Bits(SameConstrained(date, typeof(DateTime)), SameConstrained(input, typeof(int)), SameConstrained("x", typeof(string)),
                    IsString(convertible), IsDateTime(convertible), IsString("y"), IsDateTime(1.5));

                IConvertible local = input > 3 ? "text" : (IConvertible)date;
                hash = hash * 31 + Bits(local.GetType() == typeof(string), local.GetType() == typeof(DateTime), local is string, local is DateTime,
                    local as string != null, local.GetType().Equals(typeof(DateTime)), ReferenceEquals(local.GetType(), typeof(string)));

                var holder = new Holder();
                hash = hash * 31 + Bits(holder.Convertible.GetType() == typeof(double), holder.Convertible.GetType() == typeof(string),
                    holder.Value.GetType() == typeof(Point), holder.Comparable.GetType() == typeof(Color), holder.Comparable is Color,
                    holder.Convertible is double, holder.Value is Point);

                IConvertible[] array = { date, "a", input, Color.Red, 2.5m };
                foreach (var item in array)
                {
                    hash = hash * 31 + Bits(item.GetType() == typeof(string), item.GetType() == typeof(DateTime), item.GetType() == typeof(int),
                        item.GetType() == typeof(Color), item.GetType() == typeof(decimal), item is string, item is ValueType, item as string == null);
                }
                object[] objects = { date, new Point(), "b", Color.Green };
                foreach (var item in objects)
                {
                    hash = hash * 31 + Bits(item.GetType() == typeof(string), item.GetType() == typeof(DateTime), item.GetType() == typeof(Point),
                        item.GetType() == typeof(Color), item.GetType().IsValueType, item.GetType().IsEnum);
                }

                Out(input, out var produced);
                hash = hash * 31 + Bits(produced.GetType() == typeof(string), produced.GetType() == typeof(DateTime), produced is DateTime);

                object converted = convertible.ToType(typeof(string), null);
                hash = hash * 31 + Bits(converted is string, converted is DateTime, ReferenceEquals(convertible.ToType(typeof(object), null).GetType(), typeof(DateTime)));
                return hash;
            }
        }
        """;
}
