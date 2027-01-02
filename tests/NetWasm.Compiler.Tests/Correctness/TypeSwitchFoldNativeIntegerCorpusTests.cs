// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// The type switch fold drops the arm of a native integer the program never makes the Type object of, and keeps it for
// each way to make one without naming it: a box, an array's element, a generic argument, a member's type and the boxes
// the runtime makes for a result. At every level against desktop.
public sealed class TypeSwitchFoldNativeIntegerCorpusTests(CorrectnessTestRunner runner)
{
    private const string Switch = """
        if (t == typeof(nint)) return ArmA();
        if (t == typeof(nuint)) return ArmB();
        if (t == typeof(C)) return ArmC();
        return -1;
        """;

    private const string Trees = "using System.Linq.Expressions;";

    private static readonly TypeSwitchFoldCase[] s_cases =
    [
        // The program computes with native integers and makes neither's Type.
        Case("NativeNeverMade", "nint size = input; nuint count = (nuint)size + 1; return Resolve(size > 100 ? typeof(int) : typeof(string)) + (int)count;"),
        Case("NativeTypeof", "s_type = typeof(nint); return Resolve(s_type) + input;", "ArmA"),
        Case("NativeByItsOtherName", "s_type = typeof(UIntPtr); return Resolve(s_type) + input;", "ArmB"),
        Case("NativeBox", "object boxed = (nint)input; return Resolve(boxed.GetType()) + input;", "ArmA"),
        Case("NativeNullableBox", "nuint? value = input > 100 ? null : (nuint)input; object? boxed = value; return Resolve(boxed!.GetType()) + input;", "ArmB"),
        Case("NativeConstrainedGetType", "return Resolve(TypeOf((nint)input)) + input;", "ArmA") with
        {
            Members = "private static Type TypeOf<T>(T value) => value!.GetType();",
        },
        Case("NativeGenericTypeof", "return Resolve(TypeOf((nuint)input)) + input;", "ArmB") with
        {
            Members = "[MethodImpl(MethodImplOptions.NoInlining)] private static Type TypeOf<T>(T value) => typeof(T);",
        },
        Case("NativeArrayElement", "object array = new nint[1 + input]; return Resolve(array.GetType().GetElementType()!) + input;", "ArmA"),
        Case("NativeArrayValue", "Array array = new nuint[1 + input]; return Resolve(array.GetValue(0)!.GetType()) + input;", "ArmB"),
        Case("NativeGenericArgument", "object list = new List<nint>(); return Resolve(list.GetType().GetGenericArguments()[0]) + input;", "ArmA"),
        Case("NativeNullableUnderlyingType", "return Resolve(Nullable.GetUnderlyingType(typeof(nuint?))!) + input;", "ArmB"),
        Case("NativeActivator", "return Resolve(Make<nint>().GetType()) + input;", "ArmA") with
        {
            Members = "[MethodImpl(MethodImplOptions.NoInlining)] private static object Make<T>() where T : new() => new T();",
        },
        Case("NativeInterfaceCall", "IFormattable value = (nint)input; return Resolve(value.GetType()) + input;", "ArmA"),
        Case("NativeDynamicInvokeResult", "Func<int, nint> size = value => value; return Resolve(((Delegate)size).DynamicInvoke(input)!.GetType()) + input;", "ArmA"),
        Case("NativeFieldType", """
            Expression<Func<Holder, nint>> read = holder => holder.Field;
            return Resolve(((FieldInfo)((MemberExpression)read.Body).Member).FieldType) + input;
            """, "ArmA") with
        {
            Usings = Trees,
            Declarations = "public sealed class C { }\npublic sealed class Holder { public nint Field; }",
        },
        Case("NativeReturnType", """
            Expression<Func<nuint>> call = () => Count();
            return Resolve(((MethodCallExpression)call.Body).Method.ReturnType) + input;
            """, "ArmB") with
        {
            Usings = Trees,
            Members = "public static nuint Count() => 3;",
        },
        Case("NativePropertyType", """
            Expression<Func<Holder, nuint>> read = holder => holder.Property;
            return Resolve(((PropertyInfo)((MemberExpression)read.Body).Member).PropertyType) + input;
            """, "ArmB") with
        {
            Usings = Trees,
            Declarations = "public sealed class C { }\npublic sealed class Holder { public nuint Property { get; set; } }",
        },
        Case("NativeParameterType", """
            Expression<Action> call = () => Take(default);
            return Resolve(((MethodCallExpression)call.Body).Method.GetParameters()[0].ParameterType) + input;
            """, "ArmA") with
        {
            Usings = Trees,
            Members = "public static void Take(nint value) { }",
        },
        Case("NativeAttributeArgument", "return Resolve(typeof(Marked).GetCustomAttribute<MarkAttribute>()!.Type) + input;", "ArmB") with
        {
            Declarations = """
                public sealed class C { }
                [AttributeUsage(AttributeTargets.Class)]
                public sealed class MarkAttribute(Type type) : Attribute { public Type Type { get; } = type; }
                [Mark(typeof(nuint))]
                public sealed class Marked { }
                """,
        },
        Case("NativePointerElement", "return Resolve(typeof(nint*).GetElementType()!) + input;", "ArmA") with { AllowUnsafe = true },
        Case("NativeJaggedArrayElement", "object array = new nuint[1 + input][]; return Resolve(array.GetType().GetElementType()!.GetElementType()!) + input;", "ArmB"),
        Case("NativeRectangularArrayElement", "object array = new nint[1 + input, 2]; return Resolve(array.GetType().GetElementType()!) + input;", "ArmA"),
        Case("NativeTupleItem", "ITuple pair = (input, (nint)input); return Resolve(pair[1]!.GetType()) + input;", "ArmA"),
        Case("NativeInterfaceArgument", """
            object keyed = new Keyed();
            return Resolve(keyed.GetType().GetInterfaces()[0].GetGenericArguments()[0]) + input;
            """, "ArmB") with
        {
            Declarations = "public sealed class C { }\npublic interface IKeyed<T> { }\npublic sealed class Keyed : IKeyed<nuint> { }",
        },
        Case("NativeMethodDeclaringType", """
            Expression<Func<string, nint>> call = text => nint.Parse(text);
            return Resolve(((MethodCallExpression)call.Body).Method.DeclaringType!) + input;
            """, "ArmA") with
        {
            Usings = Trees,
        },
    ];

    // The library code these reach makes both types itself, so only their answers are pinned: reading an array field has an
    // arm that creates an array of each element type, and binding a tree's field looks through the table of types.
    private static readonly TypeSwitchFoldCase[] s_libraryCases =
    [
        Case("NativeMarshalledArrayElement", """
            var memory = Marshal.AllocHGlobal(64);
            try
            {
                for (var offset = 0; offset < 64; offset++) Marshal.WriteByte(memory, offset, 0);
                return Resolve(((object)Marshal.PtrToStructure<Row>(memory).Cells).GetType().GetElementType()!) + input;
            }
            finally
            {
                Marshal.FreeHGlobal(memory);
            }
            """, "ArmA") with
        {
            Usings = "using System.Runtime.InteropServices;",
            Declarations = "public sealed class C { }\npublic struct Row { [MarshalAs(UnmanagedType.ByValArray, SizeConst = 2)] public nint[] Cells; }",
        },
        // The interpreter boxes the field's value, and no typeof(nint) in the program names its type.
        Case("NativeTreeResult", """
            Expression<Func<Holder, object>> read = holder => holder.Field;
            return Resolve(read.Compile()(new Holder { Field = input }).GetType()) + input;
            """, "ArmA") with
        {
            Usings = Trees,
            Declarations = "public sealed class C { }\npublic sealed class Holder { public nint Field; }",
        },
    ];

    public static TheoryData<string, FinalWasmOptimization> Cases => TypeSwitchFoldCorpus.Rows(s_cases);

    public static MatrixTheoryData<string, FinalWasmOptimization> Answers => new(
        s_cases.Concat(s_libraryCases).Select(testCase => testCase.Id),
        [FinalWasmOptimization.None, FinalWasmOptimization.Oz, FinalWasmOptimization.O3]);

    // The fold is one analysis for every level; Oz and O3 run the most of what comes after it.
    [Theory]
    [MemberData(nameof(Answers))]
    public void AnswersAsDesktop(string id, FinalWasmOptimization optimization) =>
        runner.Run(TypeSwitchFoldCorpus.Fixture(Find(id), optimization));

    [Theory]
    [MemberData(nameof(Cases))]
    public void KeepsTheArmsOfTypesTheProgramMakes(string id, FinalWasmOptimization optimization) =>
        TypeSwitchFoldCorpus.AssertKeptArms(Find(id), optimization);

    // A name can be any type's. Its lookup needs the names' sidecar, which corpus runs do not mount, so it is compiled only.
    [Theory]
    [MemberData(nameof(Levels))]
    public void ALookupByNameKeepsBothArms(FinalWasmOptimization optimization) => TypeSwitchFoldCorpus.AssertKeptArms(
        Case("NativeByName", "return Resolve(Type.GetType(input == 0 ? \"System.IntPtr\" : \"System.UIntPtr\")!) + input;", "ArmA", "ArmB", "ArmC") with
        {
            LoadsTypeNames = true,
        },
        optimization);

    public static TheoryData<FinalWasmOptimization> Levels => [.. TypeSwitchFoldCorpus.Levels];

    private static TypeSwitchFoldCase Case(string id, string run, params string[] keptArms) =>
        new(id, run, keptArms) { Resolve = Switch, Declarations = "public sealed class C { }" };

    private static TypeSwitchFoldCase Find(string id) => s_cases.Concat(s_libraryCases).Single(testCase => testCase.Id == id);
}
