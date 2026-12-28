// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// The type switch fold where the program looks an instantiation up in the type table. A lifted operator's expression node
// looks up Nullable<E> with the definition as a typeof, so only the arms for instantiations of Nullable<> stay: here the
// node's Type is the one place the program gets typeof(E?) from. With a definition the program has only as a value
// (MakeGenericType), every arm stays. At every level against desktop.
public sealed class TypeSwitchFoldLookupCorpusTests(CorrectnessTestRunner runner)
{
    private const string Declarations = """
        public enum E { One = 1 }
        public struct M { public int Value; public static E Join(M left, M right) => E.One; }
        public sealed class Box<T> { }
        public class A { }
        """;

    private const string Lifted = """
        Expression<Func<M, M, E>> call = (left, right) => M.Join(left, right);
        var operand = Expression.Parameter(typeof(M?));
        var lifted = Expression.Add(operand, operand, ((MethodCallExpression)call.Body).Method).Type;
        """;

    private const string Arms = """
        if (t == typeof(E?)) return ArmA();
        if (t == typeof(A)) return ArmB();
        if (t == typeof(Box<A>)) return ArmC();
        return -1;
        """;

    private static readonly TypeSwitchFoldCase[] s_cases =
    [
        new("KnownDefinition", Lifted + "\nreturn Resolve(lifted) + input;", "ArmA")
        {
            Usings = "using System.Linq.Expressions;",
            Declarations = Declarations,
            Resolve = Arms,
        },
        new("KnownAndUnknownDefinition", Lifted + """

            var definitions = new Type[] { typeof(Box<>), typeof(Box<>) };
            return Resolve(lifted) + Resolve(definitions[input].MakeGenericType(typeof(A))) + input;
            """, "ArmA", "ArmB", "ArmC")
        {
            Usings = "using System.Linq.Expressions;",
            Declarations = Declarations,
            Resolve = Arms,
        },
        // What a found instantiation's own facts give: its underlying type. The array puts E? in the type table, where
        // the lookup finds it; a local of that type would not.
        new("ALookedUpTypesUnderlyingType", Lifted + "\nvar used = new E?[input];\nreturn Resolve(Nullable.GetUnderlyingType(lifted)!) + input + used.Length;", "ArmA")
        {
            Usings = "using System.Linq.Expressions;",
            Declarations = Declarations,
            Resolve = """
                if (t == typeof(E)) return ArmA();
                if (t == typeof(A)) return ArmB();
                if (t == typeof(Box<A>)) return ArmC();
                return -1;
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
