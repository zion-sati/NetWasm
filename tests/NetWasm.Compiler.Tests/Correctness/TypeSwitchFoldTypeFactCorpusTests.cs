// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// The type switch fold keeps an arm whose type a type fact read makes from another type: an array's element, a generic
// argument, a base type, an interface, a generic definition, a declaring type and Nullable's underlying type (rows 7 to
// 13 of the #283 design's corpus), at every level against desktop.
public sealed class TypeSwitchFoldTypeFactCorpusTests(CorrectnessTestRunner runner)
{
    private static readonly TypeSwitchFoldCase[] s_cases =
    [
        // 7a: the element type of a shared array's type.
        new("SharedArrayElement", "object array = new A[1 + input]; return Resolve(array.GetType().GetElementType()!) + input;", "ArmA"),
        // 7b: an array type, which is never folded.
        new("ArrayType", "object array = new A[1]; return Resolve(array.GetType()) + input;", "ArmA")
        {
            Resolve = """
                if (t == typeof(A[])) return ArmA();
                if (t == typeof(B)) return ArmB();
                if (t == typeof(C)) return ArmC();
                return -1;
                """,
        },
        // 8: a generic argument of an allocated-only instantiation.
        new("GenericArgument", "object holder = new Holder<A>(); return Resolve(holder.GetType().GetGenericArguments()[0]) + input;", "ArmA")
        {
            Declarations = "public class A { }\npublic sealed class B { }\npublic sealed class C { }\npublic sealed class Holder<T> { }",
        },
        // 9: the base type of an allocated-only subclass.
        new("BaseType", "object derived = new D(); return Resolve(derived.GetType().BaseType!) + input;", "ArmA")
        {
            Declarations = "public class A { }\npublic sealed class D : A { }\npublic sealed class B { }\npublic sealed class C { }",
        },
        // 10: an interface of an allocated-only type.
        new("Interface", "object implementation = new Implementation(); return Resolve(implementation.GetType().GetInterfaces()[0]) + input;", "ArmA")
        {
            Declarations = "public interface A { }\npublic sealed class Implementation : A { }\npublic sealed class B { }\npublic sealed class C { }",
        },
        // 11: a generic definition, which is never folded.
        new("GenericDefinition", "object holder = new Holder<int>(); return Resolve(holder.GetType().GetGenericTypeDefinition()) + input;", "ArmA")
        {
            Declarations = "public sealed class B { }\npublic sealed class C { }\npublic sealed class Holder<T> { }",
            Resolve = """
                if (t == typeof(Holder<>)) return ArmA();
                if (t == typeof(B)) return ArmB();
                if (t == typeof(C)) return ArmC();
                return -1;
                """,
        },
        // 12: the declaring type of an allocated nested type.
        new("DeclaringType", "object inner = new A.Inner(); return Resolve(inner.GetType().DeclaringType!) + input;", "ArmA")
        {
            Declarations = "public class A { public sealed class Inner { } }\npublic sealed class B { }\npublic sealed class C { }",
        },
        // 13: Nullable's underlying type.
        new("NullableUnderlyingType", "return Resolve(Nullable.GetUnderlyingType(typeof(A?))!) + input;", "ArmA")
        {
            Declarations = "public struct A { }\npublic sealed class B { }\npublic sealed class C { }",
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
