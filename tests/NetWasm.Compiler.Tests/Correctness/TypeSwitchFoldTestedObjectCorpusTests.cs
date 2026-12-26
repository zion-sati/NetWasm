// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A type the program tests for or casts to and also makes: the object, or the Type object, comes from somewhere else, and
// the type switch fold keeps its arm.
public sealed class TypeSwitchFoldTestedObjectCorpusTests(CorrectnessTestRunner runner)
{
    private const string Structs = "public struct A { public int F; }\npublic sealed class B { }\npublic sealed class C { }";

    private const string Tested = "[MethodImpl(MethodImplOptions.NoInlining)] private static int Test(object value) => value is A ? 100 : 200;\n";

    private static readonly TypeSwitchFoldCase[] s_cases =
    [
        new("TestedObject", "object value = input == 0 ? new A() : \"text\"; return Test(value) + Resolve(value.GetType()) + input;", "ArmA")
        {
            Members = Tested,
        },
        new("PatternSwitch", """
            object value = input == 0 ? new A { F = 7 } : new B();
            return (value switch { A a when value.GetType() == typeof(A) => a.F, B when value.GetType() == typeof(B) => 20, C => 30, _ => 40 }) +
                Resolve(value.GetType());
            """, "ArmA", "ArmB")
        {
            Declarations = Structs,
        },
        new("UnboxedStruct", "object value = new A { F = input }; return ((A)value).F + ((A?)value)!.Value.F + Resolve(value.GetType());", "ArmA")
        {
            Declarations = Structs,
        },
        new("TypeInAField", "s_type = typeof(A); return Test(\"text\") + Resolve(s_type) + input;", "ArmA") { Members = Tested },
        new("SharedTypeof", "return Test(\"text\") + Resolve(input == 0 ? Of<A>() : Of<string>()) + input;", "ArmA")
        {
            Members = Tested + "[MethodImpl(MethodImplOptions.NoInlining)] private static Type Of<T>() => typeof(T);",
        },
        new("ArrayElement", "object value = Make(input); return (value is A[] ? 100 : 200) + Resolve(value.GetType().GetElementType()!) + input;", "ArmA")
        {
            Members = "[MethodImpl(MethodImplOptions.NoInlining)] private static Array Make(int input) => input == 0 ? new A[2] : new string[1];",
        },
        new("BoxedElement", "Array values = new A[2]; var value = values.GetValue(input)!; return Test(value) + Resolve(value.GetType());", "ArmA")
        {
            Declarations = Structs,
            Members = Tested,
        },
        new("CreatedArray", "var value = Array.CreateInstance(typeof(A), 2); return (value is A[] ? 100 : 200) + Resolve(value.GetType().GetElementType()!) + input;", "ArmA"),
        new("GenericArgument", "object value = new List<A>(); return (value is List<A> ? 100 : 200) + Resolve(value.GetType().GetGenericArguments()[0]) + input;", "ArmA"),
        new("BaseType", "object value = new A2(); return Test(value) + Resolve(value.GetType().BaseType!) + input;", "ArmA")
        {
            Declarations = "public class A { }\npublic sealed class A2 : A { }\npublic sealed class B { }\npublic sealed class C { }",
            Members = Tested,
        },
        new("Interface", "object value = new C(); return Test(value) + Resolve(value.GetType().GetInterfaces()[0]) + input;", "ArmA", "ArmC")
        {
            Declarations = "public interface A { }\npublic sealed class B { }\npublic sealed class C : A { }",
            Members = Tested,
        },
        new("NullableGetType", "A? value = new A { F = input }; return Test(\"text\") + Resolve(TypeOf(value)) + input;", "ArmA")
        {
            Declarations = Structs,
            Members = Tested + "[MethodImpl(MethodImplOptions.NoInlining)] private static Type TypeOf<T>(T value) => value!.GetType();",
        },
        new("DefaultInterfaceMethod", "return Resolve(TypeOf(new A())) + input;", "ArmA")
        {
            Declarations = "public interface ITyped { Type Get() => GetType(); }\npublic struct A : ITyped { }\npublic sealed class B { }\npublic sealed class C { }",
            Members = "[MethodImpl(MethodImplOptions.NoInlining)] private static Type TypeOf<T>(T value) where T : ITyped => value.Get();",
        },
        new("DelegateOverAStruct", "Func<int> get = new A { F = input }.Get; return Resolve(get.Target!.GetType()) + get();", "ArmA")
        {
            Declarations = "public struct A { public int F; public int Get() => F; }\npublic sealed class B { }\npublic sealed class C { }",
        },
        new("CreatedInstance", "var value = Activator.CreateInstance<A>(); return Test(value) + Resolve(value.GetType()) + input;", "ArmA") { Members = Tested },
        new("UninitializedObject", "var value = RuntimeHelpers.GetUninitializedObject(typeof(A)); return Test(value) + Resolve(value.GetType()) + input;", "ArmA")
        {
            Members = Tested,
        },
        new("ThrownException", """
            try { if (input == 0) throw new A(); return 10 / (input - 1); }
            catch (A exception) { return Resolve(exception.GetType()); }
            catch (Exception exception) { return Resolve(exception.GetType()) + 5; }
            """, "ArmA")
        {
            Declarations = "public class A : Exception { }\npublic sealed class B { }\npublic sealed class C { }",
        },
        new("RuntimeException", """
            try { return input == 0 ? 10 / input : ((string)Self(5)).Length; }
            catch (Exception exception) { return Resolve(exception.GetType()) + 5; }
            """, "ArmA", "ArmB")
        {
            Members = "[MethodImpl(MethodImplOptions.NoInlining)] private static object Self(object value) => value;",
            Resolve = """
                if (t == typeof(DivideByZeroException)) return ArmA();
                if (t == typeof(InvalidCastException)) return ArmB();
                if (t == typeof(TimeoutException)) return ArmC();
                return -1;
                """,
        },
        new("EnumUnderlyingType", """
            object value = input == 0 ? Small.One : Wide.One;
            return (value is Small ? 100 : 200) + Resolve(Enum.GetUnderlyingType(value.GetType())) + Resolve(value.GetType().GetEnumUnderlyingType());
            """, "ArmA", "ArmB")
        {
            Declarations = "public enum Small : byte { One = 1 }\npublic enum Wide : ulong { One = 1 }",
            Resolve = """
                if (t == typeof(byte)) return ArmA();
                if (t == typeof(ulong)) return ArmB();
                if (t == typeof(TimeSpan)) return ArmC();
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
