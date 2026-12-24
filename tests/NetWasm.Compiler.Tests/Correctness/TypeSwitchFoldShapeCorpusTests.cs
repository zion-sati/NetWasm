// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// The type switch fold folds an arm whose type nothing makes, also when the only maker is a folded arm, and finds the
// comparison in every shape C# gives it: negated, reversed, as a ternary, in a loop, in a try, a filter and a finally,
// before a successor both sides share, through ReferenceEquals and through a pattern's local (rows 17 to 19 of the
// #283 design's corpus), at every level against desktop.
public sealed class TypeSwitchFoldShapeCorpusTests(CorrectnessTestRunner runner)
{
    private static readonly TypeSwitchFoldCase[] s_cases =
    [
        // 17: nothing makes A, B or C.
        new("NothingMade", "return Resolve(input > 100 ? typeof(int) : typeof(string)) + input;"),
        // 18: B is made only in A's arm, which A's typeof keeps.
        new("MadeInAKeptArm", "s_type = typeof(A); return Resolve(s_type) * 100 + Resolve(s_kept?.GetType() ?? typeof(string)) + input;",
            "ArmA", "ArmB")
        {
            ArmA = "s_kept = new B(); return 11;",
        },
        // 18: B is made only in A's arm, which nothing keeps.
        new("MadeInAFoldedArm", """
            s_type = input > 100 ? typeof(int) : typeof(string);
            return Resolve(s_type) * 100 + Resolve(s_kept?.GetType() ?? typeof(string)) + input;
            """)
        {
            ArmA = "s_kept = new B(); return 11;",
        },
        // 19: the shapes, each with A made and B not.
        new("Negated", "s_type = typeof(A); return Resolve(s_type) * 100 + Resolve(typeof(string)) + input;", "ArmA")
        {
            Resolve = """
                if (t != typeof(A))
                {
                    if (t != typeof(B)) return -1;
                    return ArmB();
                }
                return ArmA();
                """,
        },
        new("Reversed", "s_type = typeof(A); return Resolve(s_type) * 100 + Resolve(typeof(string)) + input;", "ArmA")
        {
            Resolve = """
                if (typeof(A) == t) return ArmA();
                if (typeof(B) == t) return ArmB();
                return -1;
                """,
        },
        new("Ternary", "s_type = typeof(A); return Resolve(s_type) * 100 + Resolve(typeof(string)) + input;", "ArmA")
        {
            Resolve = "return t == typeof(A) ? ArmA() : t == typeof(B) ? ArmB() : -1;",
        },
        new("Loop", "s_type = typeof(A); return Resolve(s_type) * 100 + Resolve(typeof(string)) + input;", "ArmA")
        {
            Resolve = """
                var sum = 0;
                for (var i = 0; i < 3; i++)
                {
                    if (t == typeof(A)) sum += ArmA();
                    if (t == typeof(B)) sum += ArmB();
                }
                return sum;
                """,
        },
        new("Regions", "s_type = typeof(A); return Resolve(s_type) * 100 + Resolve(typeof(string)) + input;", "ArmA")
        {
            Resolve = """
                try
                {
                    if (t == typeof(A)) return ArmA();
                    throw new InvalidOperationException();
                }
                catch (InvalidOperationException) when (t == typeof(B) && ArmB() > 0)
                {
                    return -2;
                }
                catch (InvalidOperationException)
                {
                    return -1;
                }
                finally
                {
                    if (t == typeof(C)) s_count += ArmC();
                    s_count++;
                }
                """,
        },
        // 19: a handler inside an arm, whose catch type the arm's group holds.
        new("HandlerInAnArm", "s_type = typeof(A); return Resolve(s_type) * 100 + Resolve(typeof(string)) + input;", "ArmA")
        {
            Declarations = "public class A { }\npublic sealed class B { }\npublic sealed class C { }\n" +
                "public sealed class ArmFailure : Exception { }",
            Resolve = """
                if (t == typeof(A))
                {
                    try { return ArmA(); }
                    catch (ArmFailure) { return -3; }
                }
                if (t == typeof(B))
                {
                    try { return ArmB(); }
                    catch (ArmFailure) { return -4; }
                }
                return -1;
                """,
        },
        // 19: allocations the managed optimizer removes from arms: each type stays required with its arm's comparison,
        // with the first of two comparisons with the same type, and with the unguarded code when the optimizer erases
        // the comparison itself, also in a method that has no other comparison.
        new("RemovedAllocations", "s_type = typeof(A); return Resolve(s_type) * 100 + Resolve(typeof(string)) + input;", "ArmA")
        {
            Declarations = "public class A { }\npublic sealed class B { }\npublic sealed class C { }\n" +
                "public sealed class MarkA { }\npublic sealed class MarkB { }\npublic sealed class MarkC { }",
            Resolve = """
                if (t == typeof(A)) { _ = new MarkA(); return ArmA(); }
                if (t == typeof(B)) { _ = new MarkB(); return ArmB(); }
                if (Never() && t == typeof(C)) { _ = new MarkC(); return ArmC(); }
                if (t == typeof(A)) { _ = new MarkA(); return -5; }
                return Erased(t) - 1;
                """,
            Members = """
                private static bool Never() => false;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Erased(Type t)
                {
                    if (Never() && t == typeof(C)) { _ = new MarkC(); return 1; }
                    return 0;
                }
                """,
        },
        // 19: an arm whose type only a call the receiver flow admits makes: the flow holds the arm's call site, the call
        // it reaches and the function whose address it stores until the arm's comparison opens, then takes them; the
        // address an arm open from the start stores joins at once.
        new("HeldByTheFlow", """
            s_type = typeof(A);
            s_kept = s_maker.Make<int>();
            return Resolve(s_type) * 100 + Resolve(s_kept.GetType()) + input;
            """, "ArmA", "ArmB")
        {
            AllowUnsafe = true,
            // ArmA makes nothing; it counts its runs, as a call that only returned a constant would be dropped.
            ArmA = "s_armARuns++; return 11;",
            Declarations = """
                public class A { }
                public sealed class B { }
                public sealed class C { }
                public abstract class Maker { public abstract object Make<T>(); }
                public sealed class MakesB : Maker { public override object Make<T>() => new B(); }
                """,
            Resolve = """
                if (t == typeof(A))
                {
                    unsafe { s_later = &Later; }
                    return ArmA();
                }
                if (t == typeof(B))
                {
                    unsafe { s_later = &Later; }
                    return ArmB() + (s_maker.Make<long>() is B ? 1 : 0) + Called();
                }
                return -1;
                """,
            Members = """
                private static Maker s_maker = new MakesB();
                private static unsafe delegate*<int> s_later;
                private static int s_armARuns;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Later() => 7;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static unsafe int Called() => s_later == null ? 0 : s_later();
                """,
        },
        new("SharedSuccessor", "s_type = typeof(A); return Resolve(s_type) * 100 + Resolve(typeof(string)) + input;", "ArmA", "ArmC")
        {
            Resolve = """
                var result = 0;
                if (t == typeof(B)) result = ArmB();
                else if (t == typeof(A)) result = ArmA();
                return result + ArmC();
                """,
        },
        new("ReferenceEquals", "s_type = typeof(A); return Resolve(s_type) * 100 + Resolve(typeof(string)) + input;", "ArmA")
        {
            Resolve = """
                if (ReferenceEquals(t, typeof(A))) return ArmA();
                if (ReferenceEquals(typeof(B), t)) return ArmB();
                return -1;
                """,
        },
        new("PatternLocal", "s_type = typeof(A); return Resolve(s_type) * 100 + Resolve(typeof(string)) + input;", "ArmA")
        {
            Resolve = """
                switch (t)
                {
                    case var x when x == typeof(A): return ArmA();
                    case var x when x == typeof(B): return ArmB();
                    default: return -1;
                }
                """,
        },
        // A folded arm's call adds nothing to the receiver flow: Pick returns only the Square its open path makes, so the
        // call on its result dispatches to Square alone, and Circle's override (which calls ArmC) is not compiled.
        new("FlowInAFoldedArm", "return Pick(input > 100 ? typeof(int) : typeof(string)).Area() + (s_circle is null ? 0 : 1) + input;")
        {
            Declarations = """
                public class A { }
                public sealed class B { }
                public sealed class C { }
                public abstract class Shape { public abstract int Area(); }
                public sealed class Square : Shape { public override int Area() => 4; }
                public sealed class Circle : Shape { public override int Area() => EntryPoint.Circled(); }
                """,
            Resolve = "return 0;",
            Members = """
                private static Shape s_circle = new Circle();

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Shape Elsewhere() => s_circle;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Shape Pick(Type t)
                {
                    if (t == typeof(B)) return Elsewhere();
                    return new Square();
                }

                internal static int Circled() => ArmC();
                """,
        },
    ];

    public static TheoryData<string, FinalWasmOptimization> Cases => TypeSwitchFoldCorpus.Rows(s_cases);

    [Theory]
    [MemberData(nameof(Cases))]
    public void AnswersAsDesktop(string id, FinalWasmOptimization optimization) =>
        runner.Run(TypeSwitchFoldCorpus.Fixture(Case(id), optimization));

    [Theory]
    [MemberData(nameof(Cases))]
    public void KeepsTheArmsOfTypesTheProgramMakes(string id, FinalWasmOptimization optimization) =>
        TypeSwitchFoldCorpus.AssertKeptArms(Case(id), optimization);

    private static TypeSwitchFoldCase Case(string id) => s_cases.Single(testCase => testCase.Id == id);
}
