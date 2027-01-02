// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// Catch filters, and jumps and exceptions through nested try blocks: which filters run, in what order against the finally
// blocks, what a filter that throws or changes its variable does, and which handler ends up with which exception.
public sealed class ExpressionTryShapesCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void FiltersFinallyBlocksAndJumpsRunAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("Try", Cases));

    private const string Cases = """
            private static readonly MethodInfo ReasonOf = Tree.Method(() => Reason(null));
            private static readonly MethodInfo NestedCall = Tree.Method(() => CallNested(0));
            public static int Reason(Stop stop) => Log.Step(stop.Reason);
            public static bool Thrower() { Log.Step(77); throw new Stop(77); }
            public static int CallNested(int value) { Log.Step(value); throw new Stop(value); }
            private static CatchBlock Filtered(int step, bool answer, int result) =>
                Expression.Catch(typeof(Stop), Expression.Block(Tree.Step(result), Tree.Const(result)), Tree.Ask(step, answer));
            private static CatchBlock Plain(int result) =>
                Expression.Catch(typeof(Exception), Expression.Block(Tree.Step(result), Tree.Const(result)));

            public static object Passes() => Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(1), Filtered(1, true, 10)));
            public static object Fails() => Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(1), Filtered(1, false, 10)));
            public static object SecondFilter() =>
                Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(1), Filtered(1, false, 10), Filtered(2, true, 20), Filtered(3, true, 30)));
            public static object FallsToPlain() => Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(1), Filtered(1, false, 10), Plain(20)));
            public static object NoException() => Tree.Run<int>(Expression.TryCatch(Tree.Const(5), Filtered(1, true, 10)));
            public static object OtherTypeSkipsFilter() =>
                Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(1),
                    Expression.Catch(typeof(ArgumentException), Tree.Const(1), Tree.Ask(1, true)), Plain(2)));
            public static object ReadsVariable()
            {
                var stop = Tree.Var<Stop>();
                return Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(7),
                    Expression.Catch(stop, Tree.Const(1), Expression.Equal(Expression.Call(ReasonOf, stop), Tree.Const(6))),
                    Expression.Catch(stop, Expression.Call(ReasonOf, stop), Expression.Equal(Expression.Call(ReasonOf, stop), Tree.Const(7)))));
            }
            public static object FilterThrows() =>
                Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(1),
                    Expression.Catch(typeof(Stop), Tree.Const(1), Expression.Call(Tree.Method(() => Thrower()))), Plain(2)));
            public static object FilterThrowsUncaught() =>
                Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(1),
                    Expression.Catch(typeof(Stop), Tree.Const(1), Expression.Call(Tree.Method(() => Thrower())))));
            public static object FilterAssignsAndPasses()
            {
                var stop = Tree.Var<Stop>();
                return Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(1),
                    Expression.Catch(stop, Expression.Call(ReasonOf, stop),
                        Expression.Block(Expression.Assign(stop, Tree.Const(new Stop(9))), Tree.Ask(1, true)))));
            }
            public static object FilterAssignsAndFails()
            {
                var stop = Tree.Var<Stop>();
                return Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(1),
                    Expression.Catch(stop, Tree.Const(5),
                        Expression.Block(Expression.Assign(stop, Tree.Const(new Stop(9))), Tree.Ask(1, false))),
                    Expression.Catch(stop, Expression.Call(ReasonOf, stop))));
            }
            public static object FilterReadsLocals()
            {
                var wanted = Tree.Var<int>();
                var stop = Tree.Var<Stop>();
                return Tree.Run<int>(Expression.Block([wanted], Expression.Assign(wanted, Tree.Const(4)),
                    Expression.TryCatch(Tree.Throw<int>(4),
                        Expression.Catch(stop, Expression.Add(wanted, Tree.Const(1)), Expression.Equal(Expression.Call(ReasonOf, stop), wanted)))));
            }
            public static object FilterChangesLocal()
            {
                var count = Tree.Var<int>();
                return Tree.Run<int>(Expression.Block([count],
                    Expression.TryCatch(Tree.Throw(4),
                        Expression.Catch(typeof(Stop), Expression.Empty(),
                            Expression.Block(Expression.Assign(count, Tree.Const(6)), Tree.Const(false))),
                        Expression.Catch(typeof(Stop), Expression.Empty(), Tree.Const(true))),
                    count));
            }
            public static object RethrowInFiltered() =>
                Tree.Run<int>(Expression.TryCatch(Expression.TryCatch(Tree.Throw<int>(3),
                    Expression.Catch(typeof(Stop), Expression.Block(Tree.Step(1), Expression.Rethrow(typeof(int))), Tree.Ask(2, true))), Plain(4)));
            public static object RethrowKeepsTheThrown()
            {
                var stop = Tree.Var<Stop>();
                return Tree.Run<int>(Expression.TryCatch(Expression.TryCatch(Tree.Throw<int>(3),
                        Expression.Catch(stop, Expression.Block(Expression.Assign(stop, Tree.Const(new Stop(8))), Expression.Rethrow(typeof(int))))),
                    Expression.Catch(stop, Expression.Call(ReasonOf, stop))));
            }
            public static object TryInsideFilter() =>
                Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(3),
                    Expression.Catch(typeof(Stop), Tree.Const(6),
                        Expression.TryCatch(Tree.Throw<bool>(4), Expression.Catch(typeof(Stop), Tree.Ask(5, true))))));
            public static object TryFinallyInsideFilter() =>
                Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(3),
                    Expression.Catch(typeof(Stop), Tree.Const(6), Expression.TryFinally(Tree.Ask(5, true), Tree.Step(6)))));
            public static object FilterBeforeInnerFinally() =>
                Tree.Run<int>(Expression.TryCatch(Expression.TryFinally(Tree.Throw<int>(1), Tree.Step(2)), Filtered(3, true, 4)));
            public static object FiltersBeforeInnerFinallies() =>
                Tree.Run<int>(Expression.TryCatch(
                    Expression.TryCatchFinally(
                        Expression.TryFinally(Tree.Throw<int>(1), Tree.Step(2)), Tree.Step(3), Filtered(4, false, 5)),
                    Filtered(6, false, 7), Filtered(8, true, 9)));
            public static object FilterBeforeFault() =>
                Tree.Run<int>(Expression.TryCatch(Expression.TryFault(Tree.Throw<int>(1), Tree.Step(2)), Filtered(3, true, 4)));
            public static object UnhandledRunsFiltersThenFinally() =>
                Tree.Run<int>(Expression.TryCatchFinally(Tree.Throw<int>(1), Tree.Step(2), Filtered(3, false, 4)));
            public static object CallerFilterBeforeFinally()
            {
                var run = Expression.Lambda<Func<int>>(Expression.TryFinally(Tree.Throw<int>(1), Tree.Step(2))).Compile();
                try { return run(); } catch (Stop stop) when (Log.Ask(3, true)) { return stop.Reason; }
            }
            public static object CallerFilterAfterFilter()
            {
                var run = Expression.Lambda<Func<int>>(
                    Expression.TryCatchFinally(Tree.Throw<int>(1), Tree.Step(2), Filtered(3, false, 4))).Compile();
                try { return run(); } catch (Stop stop) when (Log.Ask(5, true)) { return stop.Reason; }
            }
            public static object NestedLambdaThrows() =>
                Tree.Run<int>(Expression.TryCatch(
                    Expression.TryFinally(Expression.Invoke(Expression.Lambda<Func<int>>(
                        Expression.TryFinally(Expression.Call(NestedCall, Tree.Const(1)), Tree.Step(2)))), Tree.Step(3)),
                    Filtered(4, true, 5)));
            public static object CompiledLambdaThrows()
            {
                var inner = Expression.Lambda<Func<int>>(Expression.TryFinally(Tree.Throw<int>(1), Tree.Step(2))).Compile();
                Inner = inner;
                return Tree.Run<int>(Expression.TryCatch(Expression.Call(Tree.Method(() => CallInner())), Filtered(3, true, 4)));
            }
            private static Func<int> Inner;
            public static int CallInner() => Inner();
            public static object FinallyThrowReplaces() =>
                Tree.Run<int>(Expression.TryCatch(
                    Expression.TryFinally(Tree.Throw<int>(1), Tree.Throw(2)),
                    Expression.Catch(Tree.Var<Stop>(), Tree.Const(3), Tree.Ask(4, true))));
            public static object FinallyThrowReplacesReason()
            {
                var stop = Tree.Var<Stop>();
                return Tree.Run<int>(Expression.TryCatch(
                    Expression.TryFinally(Tree.Throw<int>(1), Tree.Throw(2)),
                    Expression.Catch(stop, Expression.Call(ReasonOf, stop))));
            }
            public static object HandlerThrowRunsFinally() =>
                Tree.Run<int>(Expression.TryCatch(
                    Expression.TryCatchFinally(Tree.Throw<int>(1), Tree.Step(2), Expression.Catch(typeof(Stop), Tree.Throw<int>(5))),
                    Filtered(3, true, 4)));
            public static object CapturedVariable()
            {
                var stop = Tree.Var<Stop>();
                var nested = Expression.Lambda<Func<int>>(Expression.Call(ReasonOf, stop));
                return Tree.Run<Func<int>>(Expression.TryCatch(Tree.Throw<Func<int>>(8),
                    Expression.Catch(stop, nested, Expression.Equal(Expression.Call(ReasonOf, stop), Tree.Const(8)))))();
            }
            public static object ReturnFromTryFinally()
            {
                var end = Expression.Label(typeof(int));
                return Tree.Run<int>(Expression.Block(
                    Expression.TryFinally(Expression.Block(Tree.Step(1), Expression.Return(end, Tree.Const(5)), Tree.Step(2)), Tree.Step(3)),
                    Tree.Step(4), Expression.Label(end, Tree.Const(6))));
            }
            public static object ReturnFromCatchFinally()
            {
                var end = Expression.Label(typeof(int));
                return Tree.Run<int>(Expression.Block(
                    Expression.TryCatchFinally(Expression.Block(typeof(void), Tree.Throw(1)), Tree.Step(3),
                        Expression.Catch(typeof(Stop), Expression.Block(typeof(void), Tree.Step(2), Expression.Return(end, Tree.Const(5))))),
                    Tree.Step(4), Expression.Label(end, Tree.Const(6))));
            }
            public static object ReturnThroughNestedFinallies()
            {
                var end = Expression.Label(typeof(int));
                return Tree.Run<int>(Expression.Block(
                    Expression.TryFinally(
                        Expression.TryFinally(
                            Expression.TryFinally(Expression.Return(end, Tree.Const(5)), Tree.Step(1)), Tree.Step(2)), Tree.Step(3)),
                    Tree.Step(4), Expression.Label(end, Tree.Const(6))));
            }
            public static object ReturnThroughFault()
            {
                var end = Expression.Label(typeof(int));
                return Tree.Run<int>(Expression.Block(
                    Expression.TryFault(Expression.Return(end, Tree.Const(5)), Tree.Step(1)),
                    Tree.Step(4), Expression.Label(end, Tree.Const(6))));
            }
            public static object BreakAndContinueThroughFinally()
            {
                var index = Tree.Var<int>();
                var done = Expression.Label();
                var next = Expression.Label();
                return Tree.Run<int>(Expression.Block([index],
                    // The label is after the try: a compiled tree on desktop .NET skips the finally block on a jump
                    // back to a loop's continue label.
                    Expression.Loop(Expression.Block(Expression.TryFinally(
                        Expression.Block(
                            Expression.PreIncrementAssign(index),
                            Expression.IfThen(Expression.Equal(index, Tree.Const(2)), Expression.Goto(next)),
                            Expression.IfThen(Expression.Equal(index, Tree.Const(4)), Expression.Break(done)),
                            Expression.Call(Tree.StepMethod, index)),
                        Expression.Call(Tree.StepMethod, Expression.Negate(index))), Expression.Label(next)), done),
                    index));
            }
            public static object ReturnReplacedByFinallyThrow()
            {
                var end = Expression.Label(typeof(int));
                return Tree.Run<int>(Expression.Block(
                    Expression.TryFinally(Expression.Return(end, Tree.Const(5)), Tree.Throw(2)), Expression.Label(end, Tree.Const(6))));
            }
            public static object JumpWithinFinally()
            {
                var skip = Expression.Label();
                return Tree.Run<int>(Expression.TryFinally(Tree.Const(5),
                    Expression.Block(Tree.Step(1), Expression.Goto(skip), Tree.Step(2), Expression.Label(skip), Tree.Step(3))));
            }
            public static object JumpOutOfFinally()
            {
                var end = Expression.Label();
                return Tree.Run<int>(Expression.Block(
                    Expression.TryFinally(Tree.Step(1), Expression.Goto(end)), Expression.Label(end), Tree.Const(5)));
            }
            public static object JumpOutOfFilter()
            {
                var end = Expression.Label();
                return Tree.Run<int>(Expression.Block(
                    Expression.TryCatch(Tree.Throw<int>(1), Expression.Catch(typeof(Stop), Tree.Const(1), Expression.Block(Expression.Goto(end), Tree.Const(true)))),
                    Expression.Label(end), Tree.Const(5)));
            }
            public static object JumpToUndefinedLabel() =>
                Tree.Run<int>(Expression.Block(Expression.Goto(Expression.Label()), Tree.Const(5)));
            public static object JumpIntoTry()
            {
                var inside = Expression.Label();
                return Tree.Run<int>(Expression.Block(Expression.Goto(inside),
                    Expression.TryFinally(Expression.Block(Tree.Step(1), Expression.Label(inside)), Tree.Step(2)), Tree.Const(5)));
            }
            public static object JumpIntoBlock()
            {
                var inside = Expression.Label();
                return Tree.Run<int>(Expression.Block(Expression.Goto(inside),
                    Expression.Block(Tree.Step(1), Expression.Label(inside), Tree.Step(2)), Tree.Const(5)));
            }
            public static object JumpIntoArgument()
            {
                var inside = Expression.Label();
                return Tree.Run<int>(Expression.Block(Expression.Goto(inside),
                    Expression.Add(Tree.Const(1), Expression.Block(Expression.Label(inside), Tree.Const(2)))));
            }
            public static object JumpOutOfArgument()
            {
                var end = Expression.Label(typeof(int));
                return Tree.Run<int>(Expression.Label(end, Expression.Add(Tree.Step(1),
                    Expression.TryFinally(Expression.Return(end, Tree.Const(7), typeof(int)), Tree.Step(2)))));
            }
            public static object RethrowOutsideCatch() => Tree.Run<int>(Expression.Rethrow(typeof(int)));
            public static object RethrowInFinallyOfCatch() =>
                Tree.Run<int>(Expression.TryCatch(Tree.Throw<int>(1),
                    Expression.Catch(typeof(Stop), Expression.TryFinally(Tree.Const(2), Expression.Rethrow()))));
            public static object RethrowInTryOfCatch() =>
                Tree.Run<int>(Expression.TryCatch(
                    Expression.TryCatch(Tree.Throw<int>(1), Expression.Catch(typeof(Stop),
                        Expression.TryCatch(Expression.Rethrow(typeof(int)),
                            Expression.Catch(typeof(Stop), Expression.Block(Tree.Step(2), Expression.Rethrow(typeof(int))), Tree.Ask(3, true))))),
                    Filtered(4, true, 5)));
            public static object FilterKeepsLocalsOfInnerFinally()
            {
                var inside = Tree.Var<int>();
                var scratch = Tree.Var<int>();
                return Tree.Run<int>(Expression.TryCatch(
                    Expression.Block([inside], Expression.Assign(inside, Tree.Const(41)),
                        Expression.TryFinally(Tree.Throw<int>(1), Expression.Call(Tree.StepMethod, inside))),
                    Expression.Catch(typeof(Stop), Tree.Const(2),
                        Expression.Block([scratch], Expression.Assign(scratch, Tree.Const(42)), Tree.Ask(3, true)))));
            }
            public static object FilterOfThrowDeepInArguments()
            {
                Expression sum = Tree.Throw<int>(1);
                for (var depth = 0; depth < 12; depth++) sum = Expression.Add(Tree.Step(depth), sum);
                return Tree.Run<int>(Expression.TryCatch(sum, Filtered(20, false, 21), Filtered(22, true, 23)));
            }
            public static object CapturedByFilterAndHandler()
            {
                var stop = Tree.Var<Stop>();
                var reads = Tree.Var<Func<int>>();
                var nested = Expression.Lambda<Func<int>>(Expression.Call(ReasonOf, stop));
                Expression changes = Expression.Block(Expression.Assign(stop, Tree.Const(new Stop(9))),
                    Expression.Call(Tree.Method(() => Run(null)), reads));
                return Tree.Run<int>(Expression.Block([reads], Expression.TryCatch(Tree.Throw<int>(8), Expression.Catch(stop, changes,
                    Expression.Block(Expression.Assign(reads, nested), Tree.Const(true))))));
            }
            public static int Run(Func<int> function) => function();
            public static object TryAsArgument() =>
                Tree.Run<int>(Expression.Add(Tree.Const(100), Expression.TryCatch(Tree.Throw<int>(1), Filtered(1, true, 10))));
            public static object RecursionRunsItsOwnFinally()
            {
                Func<int, int> self = null;
                var n = Expression.Parameter(typeof(int));
                var call = Expression.Call(Tree.Method(() => Again(0)), Expression.Subtract(n, Tree.Const(1)));
                self = Expression.Lambda<Func<int, int>>(Expression.TryFinally(
                    Expression.Condition(Expression.Equal(n, Tree.Const(0)), Tree.Throw<int>(1), call),
                    Expression.Call(Tree.StepMethod, n)), n).Compile();
                Recurse = self;
                try { return self(3); } catch (Stop stop) { return stop.Reason; }
            }
            private static Func<int, int> Recurse;
            public static int Again(int n) => Recurse(n);
        """;
}
