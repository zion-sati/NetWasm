// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.DeadValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DeadValues;

// The eliminator removes what the marker says goes and adds the pops it asks for: a branch to a removed instruction
// lands on the next one that stays, and a branch to the instruction after a live one and its added pop lands after the
// pop. A body with a protected region or a proof, or the pass turned off, is left alone without asking the marker, and
// a body the marker keeps whole comes back as it was.
public sealed class DeadValueEliminatorTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Plain = CliTypeIdentity.Named(Assembly, "Fixture", "Plain", isValueType: false);
    private static readonly MethodDefinitionModel Next = new(new(Assembly, 0x06000011), Owner, "Next", true,
        MethodSignatureModel.Create(CliValueKind.I4, []), 1);

    [Fact]
    public void BranchToARemovedInstructionLandsOnTheNextThatStays()
    {
        // if (a) { x = 1; } y = 2; return 0;  with y's store removed.
        var body = Body(code => code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "after")
            .Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 0).Label("after").Op(CilOperation.LoadInt32, 2)
            .Local(CilOperation.StoreLocal, 1).Op(CilOperation.LoadInt32, 0).Return());
        var marker = new FixedMarker(Marks("++++--++", "--------"));

        var rewritten = Eliminator(marker).Rewrite(body);

        Assert.Equal("LoadArgument BranchIfFalse>4 LoadInt32 StoreLocal LoadInt32 Return", Render(rewritten));
        Assert.Equal(1, marker.Calls);
        Validator().Validate(Graphs().Build(rewritten));
    }

    [Fact]
    public void BranchPastALiveInstructionAndItsPopLandsAfterThePop()
    {
        // if (a) { x = Next(); } return 0;  with x's store removed and Next's value popped.
        var body = Body(code => code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "after")
            .Op(CilOperation.Call, new CilOperand.MethodInstance(new(Next, Plain, [], Next.Signature)))
            .Local(CilOperation.StoreLocal, 0).Label("after").Op(CilOperation.LoadInt32, 0).Return());
        var marker = new FixedMarker(Marks("+++-++", "--+---"));

        var rewritten = Eliminator(marker).Rewrite(body);

        Assert.Equal("LoadArgument BranchIfFalse>4 Call Pop LoadInt32 Return", Render(rewritten));
        Validator().Validate(Graphs().Build(rewritten));
    }

    [Fact]
    public void BodyTheMarkerKeepsWholeComesBackAsItWas()
    {
        var body = Body(code => code.Op(CilOperation.LoadInt32, 0).Return());
        var marker = new FixedMarker(null);

        Assert.Same(body, Eliminator(marker).Rewrite(body));
        Assert.Equal(1, marker.Calls);
    }

    public static TheoryData<string> LeftAlone() =>
        ["turned off", "protected region", "array bounds proof", "integer check proof", "array store proof"];

    [Theory]
    [MemberData(nameof(LeftAlone))]
    public void BodyLeftAloneIsNotMarked(string reason)
    {
        var plain = Body(code => code.Op(CilOperation.LoadInt32, 0).Return());
        var body = reason switch
        {
            "protected region" => plain with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] },
            "array bounds proof" => plain with { ArrayBoundsProof = new(plain.Instructions, plain.Locals, plain.LocalSignatureTypes, []) },
            "integer check proof" => plain with { IntegerCheckProof = new(plain.Instructions, [], []) },
            "array store proof" => plain with { ArrayStoreProof = new(plain.Instructions, []) },
            _ => plain,
        };
        var marker = new FixedMarker(Marks("--", "--"));

        Assert.Same(body, Eliminator(marker, enabled: reason != "turned off").Rewrite(body));
        Assert.Equal(0, marker.Calls);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var marker = new FixedMarker(null);
        Assert.Throws<ArgumentNullException>(() => Eliminator(marker).Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => new DeadValueEliminator(null!, Validator(), new StackValueOriginAnalysis(), marker, true));
        Assert.Throws<ArgumentNullException>(() => new DeadValueEliminator(Graphs(), null!, new StackValueOriginAnalysis(), marker, true));
        Assert.Throws<ArgumentNullException>(() => new DeadValueEliminator(Graphs(), Validator(), null!, marker, true));
        Assert.Throws<ArgumentNullException>(() => new DeadValueEliminator(Graphs(), Validator(), new StackValueOriginAnalysis(), null!, true));
    }

    // One character per instruction: + for live (or a pop after it), - otherwise.
    private static LiveInstructions Marks(string live, string popAfter) =>
        new([.. live.Select(static mark => mark == '+')], [.. popAfter.Select(static mark => mark == '+')]);

    // Each instruction's operation, with a branch's target after >: a rewritten body numbers its instructions from 0.
    private static string Render(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction =>
        instruction.Operand is CilOperand.BranchTarget target ? $"{instruction.Operation}>{target.Offset}" : instruction.Operation.ToString()));

    private static DeadValueEliminator Eliminator(ILiveInstructionMarker marker, bool enabled = true) =>
        new(Graphs(), Validator(), new StackValueOriginAnalysis(), marker, enabled);

    private static IControlFlowGraphBuilder Graphs() => new ControlFlowGraphBuilderFactory().Create();

    private static ITypedStackValidator Validator()
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }

    // static int Run(int), with two int locals.
    private static CilMethodBody Body(Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), Owner, "Run", true,
            MethodSignatureModel.Create(CliValueKind.I4, [CliValueKind.I4]), 1);
        return new(method, 8, [CliValueKind.I4, CliValueKind.I4], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [Int32, Int32],
        };
    }

    private sealed class FixedMarker(LiveInstructions? marks) : ILiveInstructionMarker
    {
        public int Calls { get; private set; }

        public LiveInstructions? Mark(ValidatedControlFlowGraph validated, StackValueOrigins origins)
        {
            Calls++;
            return marks;
        }
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Fixture", "Plain", false, [], []);

        public FieldDefinitionModel GetField(EntityKey key) => throw new KeyNotFoundException();

        public MethodDefinitionModel GetMethod(EntityKey key) => key == Next.Key ? Next : throw new KeyNotFoundException();
    }
}
