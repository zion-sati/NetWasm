// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// The type switch fold drops the arms of a type the program only names: a type test, a cast, an unboxing, a catch clause
// or a load of a value makes no object of the type and no Type object, even where the arm itself would make one.
public sealed class TypeSwitchFoldNamedTypeCorpusTests(CorrectnessTestRunner runner)
{
    private const string Values = """
        private static readonly object[] s_values = { "text", 5, new Other() };
        """;

    private const string Structs = "public struct A { public int F; }\npublic sealed class B { }\npublic sealed class C { }\npublic sealed class Other { }";

    private const string Classes = "public class A { }\npublic sealed class B { }\npublic sealed class C { }\npublic sealed class Other { }";

    private static readonly TypeSwitchFoldCase[] s_cases =
    [
        new("TestedOnly", "return (Test(s_values[input]) ? 100 : 0) + Resolve(s_values[input].GetType()) + input;")
        {
            Declarations = Classes,
            Members = Values + "[MethodImpl(MethodImplOptions.NoInlining)] private static bool Test(object value) => value is A;",
            ArmA = "s_kept = new A(); return 11;",
        },
        new("TestedNullable", "return (Test(s_values[input]) ? 100 : 0) + Resolve(s_values[input].GetType()) + input;")
        {
            Declarations = Structs,
            Members = Values + "[MethodImpl(MethodImplOptions.NoInlining)] private static bool Test(object value) => value is A?;",
            ArmA = "s_kept = new A(); return 11;",
        },
        new("PatternSwitchOnly", "return Test(s_values[input]) + Resolve(s_values[input].GetType()) + input;")
        {
            Declarations = "public struct A { public int F; }\npublic interface B { }\npublic sealed class C { }\npublic sealed class Other { }",
            Members = Values + """
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Test(object value) => value switch
                {
                    A a => a.F, B => 200, C => 300, string text => text.Length, int number => number, _ => 9,
                };
                """,
            ArmA = "s_kept = new A(); return 11;",
        },
        new("CastOnly", """
            try { return Cast(s_values[input]) is null ? 1 : 2; }
            catch (InvalidCastException) { return Resolve(s_values[input].GetType()) + input; }
            """)
        {
            Declarations = Classes,
            Members = Values + "[MethodImpl(MethodImplOptions.NoInlining)] private static A Cast(object value) => (A)value;",
            ArmA = "s_kept = new A(); return 11;",
        },
        new("UnboxedOnly", """
            try { return Cast(s_values[input]); }
            catch (InvalidCastException) { return Resolve(s_values[input].GetType()) + input; }
            """)
        {
            Declarations = Structs,
            Members = Values + "[MethodImpl(MethodImplOptions.NoInlining)] private static int Cast(object value) => ((A)value).F + (((A?)value)?.F ?? 0);",
            ArmA = "s_kept = new A(); return 11;",
        },
        new("CaughtOnly", """
            try { return 10 / input; }
            catch (A) { return 100; }
            catch (Exception exception) { return Resolve(exception.GetType()) + 5; }
            """)
        {
            Declarations = "public class A : Exception { }\npublic sealed class B { }\npublic sealed class C { }",
            ArmA = "s_kept = new A(); return 11;",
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
