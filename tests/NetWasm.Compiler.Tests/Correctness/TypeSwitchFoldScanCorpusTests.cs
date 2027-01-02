// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// The type switch fold keeps every arm once the program can scan the type table, which can make any type's Type
// object: Assembly.GetTypes, GetNestedTypes and MakeGenericType; MakeArrayType makes only arrays, which are never
// folded (row 16 of the #283 design's corpus), at every level against desktop.
public sealed class TypeSwitchFoldScanCorpusTests(CorrectnessTestRunner runner)
{
    // The types the scanning program keeps as made.
    private static readonly string[] s_keptTypes = ["A", "B", "C"];

    private static readonly TypeSwitchFoldCase[] s_cases =
    [
        // The types' names need the names sidecar, so the sum of the arms' answers picks A, B and C out.
        new("AssemblyTypes", """
            var sum = 0;
            foreach (var type in typeof(EntryPoint).Assembly.GetTypes())
            {
                var answer = Resolve(type);
                if (answer > 0) sum += answer;
            }
            return sum + input;
            """, "ArmA", "ArmB", "ArmC"),
        new("NestedTypes", "return Resolve(typeof(A).GetNestedTypes()[0]) + input;", "ArmA", "ArmB", "ArmC")
        {
            Declarations = "public class A { public sealed class Nested { } }\npublic sealed class B { }\npublic sealed class C { }",
            Resolve = """
                if (t == typeof(A)) return ArmA();
                if (t == typeof(A.Nested)) return ArmB();
                if (t == typeof(C)) return ArmC();
                return -1;
                """,
        },
        new("MakeGenericType", "return Resolve(typeof(Holder<>).MakeGenericType(typeof(B))) + input;", "ArmA", "ArmB", "ArmC")
        {
            Declarations = "public class A { }\npublic sealed class B { }\npublic sealed class C { }\npublic sealed class Holder<T> { }",
            Resolve = """
                if (t == typeof(Holder<A>)) return ArmA();
                if (t == typeof(Holder<B>)) return ArmB();
                if (t == typeof(C)) return ArmC();
                return -1;
                """,
        },
        new("MakeArrayType", "return Resolve(typeof(A).MakeArrayType()) + input;", "ArmA")
        {
            Resolve = """
                if (t == typeof(A[])) return ArmA();
                if (t == typeof(B)) return ArmB();
                if (t == typeof(C)) return ArmC();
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

    // Type.GetType by name scans the type table (Type.FindByName), so every type can be made: nothing folds, the census
    // says why, and every arm stays. Its names need the sidecar, which corpus runs do not mount, so it is compiled only, for a
    // host that can load them: for any other the lookup always throws, and no arm runs.
    [Theory]
    [MemberData(nameof(Levels))]
    public void TypeGetTypeByNameFoldsNothing(FinalWasmOptimization optimization)
    {
        var log = Path.Combine(Path.GetTempPath(), $"type-switch-gettype-{Guid.NewGuid():N}.log");
        try
        {
            TypeSwitchFoldCorpus.AssertKeptArms(s_byName, optimization, log);

            var census = TypeSwitchFoldCorpus.FoldCensus(log);
            Assert.NotEmpty(census);
            Assert.All(census.Where(static line => line.Contains(" comparisons with typeof in ", StringComparison.Ordinal)),
                line => Assert.Contains(" 0 types folded as never made", line, StringComparison.Ordinal));
            Assert.Contains(census, static line => line.EndsWith("the program scans the type table, so every type can be made",
                StringComparison.Ordinal));
            Assert.Contains(census, line => line.Contains("folded as never made: none; kept as made: ", StringComparison.Ordinal) &&
                s_keptTypes.All(type =>
                    line.Contains(TypeSwitchFoldCorpus.Namespace(s_byName) + "." + type, StringComparison.Ordinal)));
        }
        finally
        {
            File.Delete(log);
        }
    }

    public static TheoryData<FinalWasmOptimization> Levels => [.. TypeSwitchFoldCorpus.Levels];

    private static readonly TypeSwitchFoldCase s_byName = new("TypeByName",
        "return Resolve(Type.GetType(\"NetWasm.Correctness.TypeSwitchFold.TypeByName.\" + (input == 0 ? \"A\" : \"B\"))!) + input;",
        "ArmA", "ArmB", "ArmC")
    {
        LoadsTypeNames = true,
    };

    private static TypeSwitchFoldCase Case(string id) => s_cases.Single(testCase => testCase.Id == id);
}
