// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// static void Run(int[] a, object[] o, int k), locals i and j: each shape is one access, and the finder names the local
// its index is, directly or through an InBoundsIndex mark, or none when the index is computed.
public sealed class ElementIndexLocalFinderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Named(new("System.Private.CoreLib"), "System", "Object", false);
    private static readonly MethodInstanceModel InBounds = Method(0x06000098, "Of", Int32, Int32, CliTypeIdentity.SzArray(Int32));
    private static readonly MethodInstanceModel Other = Method(0x06000099, "Next", Int32, Int32, CliTypeIdentity.SzArray(Int32));
    private const int Counter = 0;

    // The local each shape's access names, or -1 for none.
    public static TheoryData<string, int> Shapes() => new()
    {
        { "load at i", Counter },
        { "store at i", Counter },
        { "address at i", Counter },
        { "reference load at i", Counter },
        { "reference store at i", Counter },
        { "load at a marked i", Counter },
        { "load at i marked twice", Counter },
        { "load at j", 1 },
        { "load at i - 1", -1 },
        { "load at a marked i - 1", -1 },
        { "store at a marked i - 1", -1 },
        { "load at an argument", -1 },
        { "load at another call's result", -1 },
        { "load at i or j, after a join", -1 },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void NamesTheLocalAnAccessIndexesBy(string shape, int local)
    {
        var flow = Flow(Shape(shape));
        var access = flow.Graph.MethodBody.Instructions.Single(instruction => instruction.Operation is
            CilOperation.LoadArrayElement or CilOperation.LoadArrayElementAddress or CilOperation.LoadArrayElementReference or
            CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference);

        var found = Finder().Find(flow);

        Assert.Equal(local < 0 ? [] : [KeyValuePair.Create(access.Offset, local)], found.ToArray());
    }

    // Every access in a body, each by its own offset.
    [Fact]
    public void NamesEachAccessInTheBody()
    {
        var flow = Flow(Load(Load(I(new CilBuilder().Local(CilOperation.LoadArgument, 0)))
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 1)));
        var accesses = flow.Graph.MethodBody.Instructions.Where(instruction => instruction.Operation == CilOperation.LoadArrayElement)
            .Select(instruction => instruction.Offset).ToArray();

        var found = Finder().Find(flow);

        Assert.Equal([KeyValuePair.Create(accesses[0], Counter), KeyValuePair.Create(accesses[1], 1)],
            found.OrderBy(pair => pair.Key).ToArray());
    }

    [Fact]
    public void RequiresItsCollaboratorsAndAGraph()
    {
        Assert.Throws<ArgumentNullException>(() => new ElementIndexLocalFinder(null!, new Marks()));
        Assert.Throws<ArgumentNullException>(() => new ElementIndexLocalFinder(new StackValueOriginAnalysis(), null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    private static ElementIndexLocalFinder Finder() => new(new StackValueOriginAnalysis(), new Marks());

    private static CilBuilder Shape(string shape)
    {
        var code = new CilBuilder();
        return shape switch
        {
            "load at i" => Load(I(code.Local(CilOperation.LoadArgument, 0))),
            "store at i" => I(code.Local(CilOperation.LoadArgument, 0)).Op(CilOperation.LoadInt32, 0)
                .Op(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(Int32)),
            "address at i" => I(code.Local(CilOperation.LoadArgument, 0))
                .Op(CilOperation.LoadArrayElementAddress, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.Pop),
            "reference load at i" => I(code.Local(CilOperation.LoadArgument, 1))
                .Op(CilOperation.LoadArrayElementReference).Op(CilOperation.Pop),
            "reference store at i" => I(code.Local(CilOperation.LoadArgument, 1)).Op(CilOperation.LoadNull)
                .Op(CilOperation.StoreArrayElementReference),
            "load at a marked i" => Load(Mark(I(code.Local(CilOperation.LoadArgument, 0)))),
            "load at i marked twice" => Load(Mark(Mark(I(code.Local(CilOperation.LoadArgument, 0))))),
            "load at i - 1" => Load(Less(I(code.Local(CilOperation.LoadArgument, 0)))),
            "load at a marked i - 1" => Load(Mark(Less(I(code.Local(CilOperation.LoadArgument, 0))))),
            "store at a marked i - 1" => Mark(Less(I(code.Local(CilOperation.LoadArgument, 0)))).Op(CilOperation.LoadInt32, 0)
                .Op(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(Int32)),
            "load at j" => Load(code.Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 1)),
            "load at an argument" => Load(code.Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 2)),
            "load at another call's result" => Load(I(code.Local(CilOperation.LoadArgument, 0)).Local(CilOperation.LoadArgument, 0)
                .Op(CilOperation.Call, new CilOperand.MethodInstance(Other))),
            "load at i or j, after a join" => Load(code.Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 2)
                .Branch(CilOperation.BranchIfTrue, "j").Local(CilOperation.LoadLocal, Counter).Branch(CilOperation.Branch, "load")
                .Label("j").Local(CilOperation.LoadLocal, 1).Label("load")),
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };
    }

    private static CilBuilder I(CilBuilder code) => code.Local(CilOperation.LoadLocal, Counter);

    private static CilBuilder Less(CilBuilder code) => code.Op(CilOperation.LoadInt32, 1).Op(CilOperation.Subtract);

    // InBoundsIndex.Of(index, a).
    private static CilBuilder Mark(CilBuilder code) =>
        code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.Call, new CilOperand.MethodInstance(InBounds));

    private static CilBuilder Load(CilBuilder code) =>
        code.Op(CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.Pop);

    private static ValidatedControlFlowGraph Flow(CilBuilder code)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void),
            CliTypeIdentity.SzArray(Int32), CliTypeIdentity.SzArray(Object), Int32);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 1);
        var body = new CilMethodBody(method, 8, [CliValueKind.I4, CliValueKind.I4], code.Return().Build())
        {
            LocalSignatureTypes = [Int32, Int32],
        };
        var program = new Program();
        var validator = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        return validator.Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
    }

    private static MethodInstanceModel Method(int token, string name, CliTypeIdentity result, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(result, [.. parameters]);
        var definition = new MethodDefinitionModel(new(Assembly, token), new(Assembly, 0x02000002), name, true, signature, 1);
        return new(definition, CliTypeIdentity.Named(Assembly, "Test", "Marks", false), [Int32], signature);
    }

    // InBoundsIndex.Of takes two arguments and returns the first; nothing else is a mark.
    private sealed class Marks : IVersionMarkReader
    {
        public int Read(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } && method == InBounds ? 2 : 0;
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
