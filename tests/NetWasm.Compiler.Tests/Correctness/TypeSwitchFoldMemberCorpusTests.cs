// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// The type switch fold keeps an arm whose type a member descriptor or an attribute argument makes: a method's return,
// parameter and declaring types, a field's and a property's type, and typeof in an attribute (rows 14 and 15 of the
// #283 design's corpus), at every level against desktop. The descriptors come from expression trees: a delegate's Method
// throws PlatformNotSupportedException on NetWasm.
public sealed class TypeSwitchFoldMemberCorpusTests(CorrectnessTestRunner runner)
{
    private static readonly TypeSwitchFoldCase[] s_cases =
    [
        // 14: a called method's return type, through an expression tree (a delegate's Method is not supported).
        new("ReturnType", """
            Expression<Func<A?>> call = () => Make();
            return Resolve(((MethodCallExpression)call.Body).Method.ReturnType) + input;
            """, "ArmA")
        {
            Usings = "using System.Linq.Expressions;",
            Members = "public static A? Make() => null;",
        },
        // 14: a called method's parameter type, through an expression tree.
        new("ParameterType", """
            Expression<Action> call = () => Take(null);
            return Resolve(((MethodCallExpression)call.Body).Method.GetParameters()[0].ParameterType) + input;
            """, "ArmA")
        {
            Usings = "using System.Linq.Expressions;",
            Members = "public static void Take(A? value) { }",
        },
        // 14: a called method's declaring type, through an expression tree.
        new("MethodDeclaringType", """
            Expression<Func<int>> call = () => A.Value();
            return Resolve(((MethodCallExpression)call.Body).Method.DeclaringType!) + input;
            """, "ArmA")
        {
            Usings = "using System.Linq.Expressions;",
            Declarations = "public class A { public static int Value() => 1; }\npublic sealed class B { }\npublic sealed class C { }",
        },
        // 14: a field's type, through an expression tree.
        new("FieldType", """
            Expression<Func<Holder, A?>> read = holder => holder.Field;
            return Resolve(((FieldInfo)((MemberExpression)read.Body).Member).FieldType) + input;
            """, "ArmA")
        {
            Usings = "using System.Linq.Expressions;",
            Declarations = "public class A { }\npublic sealed class B { }\npublic sealed class C { }\npublic sealed class Holder { public A? Field; }",
        },
        // 14: a property's type, through an expression tree.
        new("PropertyType", """
            Expression<Func<Holder, A?>> read = holder => holder.Property;
            return Resolve(((PropertyInfo)((MemberExpression)read.Body).Member).PropertyType) + input;
            """, "ArmA")
        {
            Usings = "using System.Linq.Expressions;",
            Declarations = "public class A { }\npublic sealed class B { }\npublic sealed class C { }\npublic sealed class Holder { public A? Property { get; set; } }",
        },
        // 15: typeof as an attribute's argument, read through GetCustomAttribute.
        new("AttributeArgument", "return Resolve(typeof(Marked).GetCustomAttribute<MarkAttribute>()!.Type) + input;", "ArmA")
        {
            Declarations = """
                public class A { }
                public sealed class B { }
                public sealed class C { }
                [AttributeUsage(AttributeTargets.Class)]
                public sealed class MarkAttribute(Type type) : Attribute { public Type Type { get; } = type; }
                [Mark(typeof(A))]
                public sealed class Marked { }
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
