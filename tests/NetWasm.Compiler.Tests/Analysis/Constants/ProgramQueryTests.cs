// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.StaticArrays.StaticArrayTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NetWasm.Compiler.Tests.Analysis.StaticArrays.StaticArrayTestSupport;

// The calls of a query the compiler answers for the whole program: which instructions they are, which bodies hold them,
// and those bodies with the answer loaded.
public sealed class ProgramQueryTests
{
    private const string FactsType = "System.Facts";
    private static readonly AssemblyIdentity CoreLib = new("CoreLibQueries");
    private static readonly EntityKey FactsKey = new(CoreLib, 0x02000001);
    private static readonly EntityKey OtherKey = new(CoreLib, 0x02000002);
    private static readonly MethodDefinitionModel Query = Method(0x06000001, FactsKey, "MayChange");
    private static readonly MethodDefinitionModel InstanceNamesake = Method(0x06000002, FactsKey, "MayChange", isStatic: false);
    private static readonly MethodDefinitionModel Namesake = Method(0x06000003, OtherKey, "MayChange");
    private static readonly MethodDefinitionModel Other = Method(0x06000004, FactsKey, "Run");

    private readonly Library _library = new();
    private readonly CountingSpecializer _rewrites = new();

    private ProgramQueryCallClassifier Classifier() => new(_library, _library, FactsType, "MayChange", "a test");

    [Fact]
    public void OnlyACallOfTheQueryCallsIt()
    {
        var calls = Classifier();

        Assert.True(calls.Calls(I(0, CilOperation.Call, Operand(Query))));
        Assert.False(calls.Calls(I(0, CilOperation.LoadFunction, Operand(Query))));
        Assert.False(calls.Calls(I(0, CilOperation.Call, Operand(Namesake))));
        Assert.False(calls.Calls(I(0, CilOperation.Call, Operand(InstanceNamesake))));
        Assert.False(calls.Calls(I(0, CilOperation.Return)));
        Assert.Equal(["a test"], _library.Features);
    }

    [Fact]
    public void AnotherNameAsksTheLibraryNothing()
    {
        Assert.False(Classifier().Calls(I(0, CilOperation.Call, Operand(Other))));

        Assert.Empty(_library.Features);
    }

    // A constructed method is among the program's methods too, and counts once.
    [Fact]
    public void FindsEachCallerOnce()
    {
        var asking = Body("Asking", I(0, CilOperation.Call, Operand(Query)), I(1, CilOperation.Return));
        var quiet = Body("Quiet", I(0, CilOperation.Return));
        var program = Program(asking, quiet);
        program = program with { ConstructedMethods = program.ConstructedMethods.Add(asking.Method.CanonicalName, asking) };

        Assert.Equal([asking], new ProgramQueryCallFinder(Classifier()).Find(program));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void EachCallLoadsTheAnswer(bool answer, int loaded)
    {
        var asking = Body("Asking", I(0, CilOperation.Call, Operand(Query)), I(1, CilOperation.Call, Operand(Namesake)),
            I(2, CilOperation.Pop), I(3, CilOperation.Pop), I(4, CilOperation.Return));

        var answered = Assert.Single(new ProgramQueryAnswerer(Classifier(), _rewrites).Answer([asking], answer));

        Assert.Equal(asking.Method.CanonicalName, answered.Key);
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Call, CilOperation.Pop, CilOperation.Pop, CilOperation.Return],
            answered.Value.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(loaded), answered.Value.Instructions[0].Operand);
        Assert.Equal(1, _rewrites.Calls);
    }

    [Fact]
    public void AnAnsweredCallDropsItsArguments()
    {
        var type = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
        var query = Query with { Signature = new MethodSignatureModel(Query.Signature.ReturnSignatureType, [type, type]) };
        var asking = Body("Asking", I(0, CilOperation.LoadNull), I(1, CilOperation.LoadNull), I(2, CilOperation.Call, Operand(query)),
            I(3, CilOperation.Pop), I(4, CilOperation.Return));

        var answered = Assert.Single(new ProgramQueryAnswerer(Classifier(), _rewrites).Answer([asking], true)).Value;

        Assert.Equal([CilOperation.LoadNull, CilOperation.LoadNull, CilOperation.Pop, CilOperation.Pop, CilOperation.LoadInt32,
            CilOperation.Pop, CilOperation.Return], answered.Instructions.Select(instruction => instruction.Operation));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var calls = Classifier();

        Assert.Throws<ArgumentNullException>("types", () => new ProgramQueryCallClassifier(null!, _library, "", "", ""));
        Assert.Throws<ArgumentNullException>("methods", () => new ProgramQueryCallClassifier(_library, null!, "", "", ""));
        Assert.Throws<ArgumentNullException>("declaringType", () => new ProgramQueryCallClassifier(_library, _library, null!, "", ""));
        Assert.Throws<ArgumentNullException>("name", () => new ProgramQueryCallClassifier(_library, _library, "", null!, ""));
        Assert.Throws<ArgumentNullException>("feature", () => new ProgramQueryCallClassifier(_library, _library, "", "", null!));
        Assert.Throws<ArgumentNullException>("instruction", () => calls.Calls(null!));
        Assert.Throws<ArgumentNullException>("calls", () => new ProgramQueryCallFinder(null!));
        Assert.Throws<ArgumentNullException>("program", () => new ProgramQueryCallFinder(calls).Find(null!));
        Assert.Throws<ArgumentNullException>("calls", () => new ProgramQueryAnswerer(null!, _rewrites));
        Assert.Throws<ArgumentNullException>("rewrites", () => new ProgramQueryAnswerer(calls, null!));
        Assert.Throws<ArgumentNullException>("callers", () => new ProgramQueryAnswerer(calls, _rewrites).Answer(null!, true));
    }

    private static MethodDefinitionModel Method(int token, EntityKey owner, string name, bool isStatic = true) =>
        new(new(CoreLib, token), owner, name, isStatic, new MethodSignatureModel(CliTypeIdentity.Primitive("bool", CliValueKind.I4), []), 1);

    private static CilOperand.MethodInstance Operand(MethodDefinitionModel method) => new(new MethodInstanceModel(method,
        CliTypeIdentity.Named(CoreLib, "System", method.DeclaringType == FactsKey ? "Facts" : "Other", false), [], method.Signature));

    private static ReachableProgram Program(params ManagedMethodBody[] bodies) => new(null,
        bodies.ToImmutableDictionary(body => body.Method.Definition.Key).ToProgramDictionary(), [], [], [], [], [], [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);

    private static ManagedMethodBody Body(string name, params CilInstruction[] instructions)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var definition = new MethodDefinitionModel(new(CoreLib, 0x06000010 + name.Length), OtherKey, name, true, signature, 1);
        var method = new MethodInstanceModel(definition, CliTypeIdentity.Named(CoreLib, "", "Program", false), [], signature);
        return Managed(new CilMethodBody(definition, 2, [], [.. instructions]) { MethodInstance = method });
    }

    private sealed class Library : ITypeFinder, IMethodRepository
    {
        public List<string> Features { get; } = [];

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Assert.Equal(FactsType, fullName);
            Features.Add(feature);
            return new(FactsKey, "System", "Facts", false, [], [InstanceNamesake.Key, Other.Key, Query.Key]);
        }

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new[] { Query, InstanceNamesake, Other }.Single(method => method.Key == key);
    }

    private sealed class CountingSpecializer : IMethodSpecializer
    {
        public int Calls { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Calls++;
            return body;
        }
    }
}
