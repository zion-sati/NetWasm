// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// A struct's own operators and conversions, lifted over its nullable: the node's type is the nullable of what the operator
// returns, for an enum as for a number, a char, a bool and a struct.
public sealed class ExpressionLiftedOperatorCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void LiftedOperatorsGiveTheNullableOfTheirResult() =>
        runner.Run(ExpressionShapesFixture.Create("LiftedOperators", Cases));

    private const string Cases = """
            public enum Level { Low = 1, High = 2 }
            public enum Small : byte { A = 1, B = 200 }
            // Nothing names Unnamed?, so NetWasm can't type the node and says so; the enum's number would be a wrong type.
            public enum Unnamed { One = 1 }
            public static class Plain { public static Unnamed Add(Money a, Money b) => Unnamed.One; }
            public enum Wide : ulong { Top = ulong.MaxValue }
            public struct Money
            {
                public int V;
                public Money(int v) { V = v; }
                public static Level operator +(Money a, Money b) => a.V + b.V > 3 ? Level.High : Level.Low;
                public static Small operator *(Money a, Money b) => Small.B;
                public static char operator -(Money a, Money b) => (char)('a' + a.V - b.V);
                public static bool operator /(Money a, Money b) => a.V == b.V;
                public static Level? operator %(Money a, Money b) => a.V == 0 ? null : Level.Low;
                public static Wide operator &(Money a, Money b) => Wide.Top;
                public static decimal operator |(Money a, Money b) => a.V + 0.5m;
                public static Money operator ^(Money a, Money b) => new Money(a.V ^ b.V);
                public static Level operator -(Money a) => Level.High;
                public static Small operator ~(Money a) => Small.A;
                public static char operator +(Money a) => 'p';
                public static bool operator !(Money a) => a.V == 0;
                public static explicit operator Level(Money a) => (Level)a.V;
                public static implicit operator Small(Money a) => (Small)a.V;
                public static explicit operator char(Money a) => (char)a.V;
            }
            private static object Two<R>(Expression<Func<Money?, Money?, R>> tree)
            {
                var run = tree.Compile();
                return new object[] { tree.Body.Type == typeof(R), run(new Money(5), new Money(3)), run(null, new Money(1)), run(new Money(1), null) };
            }
            private static object One<R>(Expression<Func<Money?, R>> tree)
            {
                var run = tree.Compile();
                return new object[] { tree.Body.Type == typeof(R), run(new Money(65)), run(null) };
            }

            public static object AddGivesAnEnum() => Two<Level?>((a, b) => a + b);
            public static object MultiplyGivesAByteEnum() => Two<Small?>((a, b) => a * b);
            public static object SubtractGivesAChar() => Two<char?>((a, b) => a - b);
            public static object DivideGivesABool() => Two<bool?>((a, b) => a / b);
            public static object AndGivesAnUnsignedLongEnum() => Two<Wide?>((a, b) => a & b);
            public static object OrGivesADecimal() => Two<decimal?>((a, b) => a | b);
            public static object XorGivesAStruct()
            {
                Expression<Func<Money?, Money?, Money?>> tree = (a, b) => a ^ b;
                var run = tree.Compile();
                return new object[] { tree.Body.Type == typeof(Money?), run(new Money(5), new Money(3)).Value.V, run(null, new Money(1)).HasValue };
            }
            public static object ModuloGivesANullableEnum()
            {
                Expression<Func<Money, Money, Level?>> tree = (a, b) => a % b;
                var run = tree.Compile();
                return new object[] { tree.Body.Type == typeof(Level?), run(new Money(1), new Money()), run(new Money(), new Money()) };
            }
            public static object NegateGivesAnEnum() => One<Level?>(a => -a);
            public static object ComplementGivesAByteEnum() => One<Small?>(a => ~a);
            public static object PlusGivesAChar() => One<char?>(a => +a);
            public static object NotGivesABool() => One<bool?>(a => !a);
            public static object ConvertsToAnEnum() => One<Level?>(a => (Level?)a);
            public static object ConvertsToAByteEnum() => One<Small?>(a => a);
            public static object ConvertsToAChar() => One<char?>(a => (char?)a);
            public static object CoalescesTheEnum() => One<Level>(a => (a + a) ?? Level.Low);
            public static object CoalescesToANullableEnum() => One<Level?>(a => (a + a) ?? (Level?)Level.Low);
            public static object ComparesTheEnum() => One<bool>(a => (a + a) == Level.High);
            public static object AddsToTheEnum() => One<Level?>(a => (a + a) + 1);
            public static object CombinesTheEnum() => One<Level?>(a => (a + a) | Level.Low);
            public static object ConditionalEnum() => One<Level?>(a => a == null ? null : a + a);
            public static object AnArrayOfNullableEnums()
            {
                Expression<Func<Level?[], Money?, Level?[]>> tree = (levels, a) => new[] { levels[0], a + a };
                return new object[] { tree.Compile()(new Level?[] { Level.Low }, new Money(5))[1], tree.Compile()(new Level?[] { null }, null)[0] };
            }
            public static object ShiftByANullableCount()
            {
                Expression<Func<int, int?, int?>> tree = (value, count) => value << count;
                return new object[] { tree.Body.Type == typeof(int?), tree.Compile()(3, 2), tree.Compile()(3, null) };
            }
            public static object AnEnumWhoseNullableNothingNamesIsNoNumber()
            {
                Expression<Func<Money, Money, Unnamed>> call = (a, b) => Plain.Add(a, b);
                var operand = Expression.Parameter(typeof(Money?));
                try
                {
                    var type = Expression.Add(operand, operand, ((MethodCallExpression)call.Body).Method).Type;
                    return type != typeof(int?) && Nullable.GetUnderlyingType(type) == typeof(Unnamed);
                }
                catch (NotSupportedException exception)
                {
                    return exception.Message.StartsWith("Lifting needs the nullable form of a value type", StringComparison.Ordinal);
                }
            }
            public static object ALiftedDecimalFoundByName()
            {
                var value = Expression.Parameter(typeof(decimal?));
                var sum = Expression.Add(value, value);
                var less = Expression.LessThan(value, value, true, null);
                return new object[] { sum.Type == typeof(decimal?), less.Type == typeof(bool?), Expression.LessThan(value, value).Type == typeof(bool),
                    Expression.Lambda<Func<decimal?, decimal?>>(sum, value).Compile()(1.5m), Expression.Lambda<Func<decimal?, bool?>>(less, value).Compile()(null) };
            }
        """;
}
