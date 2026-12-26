// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// The log the cases compare by, and the helpers that build trees from the methods and members C# names.
internal static class ExpressionShapesLog
{
    public const string Source = """
        public static class Log
        {
            private static readonly List<(int Id, long Payload)> Records = new();
            public static int Case;
            public static int Count => Records.Count;
            public static int Id(int index) => Records[index].Id;
            public static long Payload(int index) => Records[index].Payload;
            public static void Clear() => Records.Clear();

            // The record's case, and whether it is a step (0), a result (1), a result's type (2) or an exception (3).
            private static void Add(int kind, long payload) => Records.Add((Case * 10 + kind, payload));

            public static int Step(int value) { Add(0, value); return value; }
            public static bool Ask(int value, bool answer) { Add(0, value); return answer; }

            public static void Result(object value)
            {
                if (value is object[] many)
                {
                    foreach (var item in many) Result(item);
                    return;
                }
                Add(2, value switch
                {
                    null => 0, bool => 1, char => 2, sbyte => 3, byte => 4, short => 5, ushort => 6, int => 7, uint => 8,
                    long => 9, ulong => 10, float => 11, double => 12, decimal => 13, string => 14, Enum => 15, _ => 16,
                });
                Add(1, value switch
                {
                    null => -1,
                    int number => number,
                    bool flag => flag ? 1 : 0,
                    _ => Text(value),
                });
            }

            private static long Text(object value)
            {
                long hash = 17;
                var text = value is DateTime time ? time.Ticks.ToString() : value.ToString();
                foreach (var letter in text) hash = unchecked(hash * 31 + letter);
                return hash;
            }

            public static void Raised(Exception exception) => Add(3, exception switch
            {
                PlatformNotSupportedException => 90,
                NotSupportedException => 91,
                Stop stop => 100 + stop.Reason,
                ArgumentNullException => 1,
                ArgumentOutOfRangeException => 2,
                ArgumentException => 3,
                OverflowException => 4,
                DivideByZeroException => 5,
                InvalidOperationException => 6,
                NullReferenceException => 7,
                InvalidCastException => 8,
                IndexOutOfRangeException => 9,
                _ => 10,
            });
        }

        // An exception a case throws, telling where from.
        public sealed class Stop : Exception
        {
            public readonly int Reason;
            public Stop(int reason) => Reason = reason;
        }

        public static class Tree
        {
            public static Expression Const(object value) => Expression.Constant(value);
            public static Expression Const<T>(T value) => Expression.Constant(value, typeof(T));
            public static ParameterExpression Var<T>(string name = null) => Expression.Variable(typeof(T), name);
            public static T Run<T>(Expression body, params ParameterExpression[] none) => Expression.Lambda<Func<T>>(body).Compile()();
            public static void Do(Expression body) => Expression.Lambda<Action>(body).Compile()();
            public static MethodInfo Method<T>(Expression<Func<T>> call) => ((MethodCallExpression)call.Body).Method;
            public static MethodInfo Method<T, U>(Expression<Func<T, U>> call) => ((MethodCallExpression)call.Body).Method;
            public static MemberInfo Member<T, U>(Expression<Func<T, U>> read) => ((MemberExpression)read.Body).Member;
            public static readonly MethodInfo StepMethod = Method(() => Log.Step(0));
            public static readonly MethodInfo AskMethod = Method(() => Log.Ask(0, true));
            public static Expression Step(int value) => Expression.Call(StepMethod, Expression.Constant(value));
            public static Expression Ask(int value, bool answer) =>
                Expression.Call(AskMethod, Expression.Constant(value), Expression.Constant(answer));
            public static Expression Throw(int reason) => Expression.Throw(Expression.Constant(new Stop(reason), typeof(Stop)));
            public static Expression Throw<T>(int reason) => Expression.Throw(Expression.Constant(new Stop(reason), typeof(Stop)), typeof(T));
        }
        """;
}
