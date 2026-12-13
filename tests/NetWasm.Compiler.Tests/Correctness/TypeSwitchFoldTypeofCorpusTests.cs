// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// The type switch fold keeps an arm whose type a typeof, a type handle or a GetType makes (rows 1 to 6 of the #283
// design's corpus), at every level against desktop.
public sealed class TypeSwitchFoldTypeofCorpusTests(CorrectnessTestRunner runner)
{
    private static readonly TypeSwitchFoldCase[] s_cases =
    [
        // 1: typeof stored in a field, then compared.
        new("TypeofInField", "s_type = typeof(A); return Resolve(s_type) + input;", "ArmA"),
        // 2: a type handle, its class constructor run, then its Type.
        new("TypeHandle", """
            var handle = typeof(A).TypeHandle;
            RuntimeHelpers.RunClassConstructor(handle);
            return Resolve(Type.GetTypeFromHandle(handle)!) + input;
            """, "ArmA"),
        // 3: GetType of an allocated object of a type with a subclass.
        new("GetTypeOfAllocated", "return Resolve(Make(input).GetType()) + input;", "ArmA")
        {
            Declarations = "public class A { }\npublic sealed class A2 : A { }\npublic sealed class B { }\npublic sealed class C { }",
            Members = "[MethodImpl(MethodImplOptions.NoInlining)] private static object Make(int input) => input > 5 ? new A2() : new A();",
        },
        // 4: GetType of a sealed type's object, which is exact.
        new("GetTypeOfSealed", "return Resolve(Make().GetType()) + input;", "ArmA")
        {
            Declarations = "public sealed class A { }\npublic sealed class B { }\npublic sealed class C { }",
            Members = "[MethodImpl(MethodImplOptions.NoInlining)] private static A Make() => new A();",
        },
        // 5: GetType of a boxed struct.
        new("GetTypeOfBoxedStruct", "object boxed = new A(); return Resolve(boxed.GetType()) + input;", "ArmA")
        {
            Declarations = "public struct A { }\npublic sealed class B { }\npublic sealed class C { }",
        },
        // 6: a constrained GetType in generic code.
        new("ConstrainedGetType", "return Resolve(TypeOf(new A())) + input;", "ArmA")
        {
            Declarations = "public struct A { }\npublic sealed class B { }\npublic sealed class C { }",
            Members = "[MethodImpl(MethodImplOptions.NoInlining)] private static Type TypeOf<T>(T value) => value!.GetType();",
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
