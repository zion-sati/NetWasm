// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// Which of a tail call's arguments is the parameter of its position, loaded since the last branch target and not stored
// since. F(a, b) calls itself; bodies number their instructions in order, a branch naming its target's index.
public sealed class UnchangedTailArgumentFinderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Declaring = CliTypeIdentity.Named(Assembly, "Fixture", "Recursion", false);
    private static readonly MethodDefinitionModel Self = Method(0x06000001, CliValueKind.I4, CliValueKind.I4);
    // Unknown to the stack effects, as an indirect call or a call nothing resolves is.
    private static readonly MethodDefinitionModel Other = Method(0x06000002, CliValueKind.I4);

    [Fact]
    public void ParametersLoadedInTheirPositionsAreUnchanged() =>
        Assert.Equal([true, true], Find(Arg(0), Arg(1), Call(Self), Op(CilOperation.Return)));

    // b loaded, then stored: the value passed is b's old value. b stored, then loaded: the value passed is b's.
    [Fact]
    public void AParameterStoredAfterItsLoadIsChangedAndOneStoredBeforeIsNot()
    {
        Assert.Equal([true, false], Find(Arg(0), Arg(1), Int(5), StoreArg(1), Call(Self), Op(CilOperation.Return)));
        Assert.Equal([true, true], Find(Arg(0), Int(5), StoreArg(1), Arg(1), Call(Self), Op(CilOperation.Return)));
    }

    [Fact]
    public void AnotherPositionsParameterOrAComputedValueIsChanged()
    {
        Assert.Equal([false, false], Find(Arg(1), Arg(0), Call(Self), Op(CilOperation.Return)));
        Assert.Equal([false, true], Find(Arg(0), Int(1), Op(CilOperation.Subtract), Arg(1), Call(Self), Op(CilOperation.Return)));
    }

    // dup's values are not a load of their own.
    [Fact]
    public void AValuePushedWithAnotherIsChanged() =>
        Assert.Equal([false, false], Find(Arg(0), Op(CilOperation.Duplicate), Call(Self), Op(CilOperation.Return)));

    [Fact]
    public void AnInstructionOfUnknownEffectLeavesEveryArgumentChanged() =>
        Assert.Equal([false, false], Find(Arg(0), Call(Other), Arg(1), Call(Self), Op(CilOperation.Return)));

    // The call is a branch target: the values on the stack there came from more than one place.
    [Fact]
    public void TheRunStartsAtTheLastBranchTarget()
    {
        Assert.Equal([false, false],
            Find(Arg(0), Arg(1), Arg(1), Branch(CilOperation.BranchIfFalse, 4), Call(Self), Op(CilOperation.Return)));
        Assert.Equal([true, true], Find(Arg(0), Arg(1), Arg(1), Op(CilOperation.Pop), Call(Self), Op(CilOperation.Return)));
    }

    [Fact]
    public void AMissingArgumentFails()
    {
        var finder = new UnchangedTailArgumentFinder(new StackEffectResolver(new Calls()));
        CilInstruction[] instructions = [Op(CilOperation.Return)];
        Assert.Throws<ArgumentNullException>(() => finder.Find([.. instructions], null!, new HashSet<int>(), 0, 0));
        Assert.Throws<ArgumentNullException>(() => finder.Find([.. instructions], StackDictionary.Empty, null!, 0, 0));
    }

    private static bool[] Find(params CilInstruction[] code)
    {
        var instructions = code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 }).ToArray();
        var body = new CilMethodBody(Self, 4, [], [.. instructions]) { MethodInstance = Instance(Self) };
        var program = new Program();
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(body)).InstructionEntryStacks;
        var targets = instructions.Select(static instruction => instruction.Operand).OfType<CilOperand.BranchTarget>()
            .Select(static target => target.Offset).ToHashSet();
        var call = Array.FindLastIndex(instructions, static instruction => instruction.Operation == CilOperation.Call);
        return new UnchangedTailArgumentFinder(new StackEffectResolver(new Calls())).Find([.. instructions], stacks, targets, call, 2);
    }

    private static MethodDefinitionModel Method(int token, params CliValueKind[] parameters) =>
        new(new(Assembly, token), new(Assembly, 0x02000001), "F", true, MethodSignatureModel.Create(CliValueKind.I4, parameters), 0);

    private static MethodInstanceModel Instance(MethodDefinitionModel method) => new(method, Declaring, [], method.Signature);

    private static CilInstruction Op(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private static CilInstruction Arg(int index) => new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilInstruction StoreArg(int index) => new(0, 1, CilOperation.StoreArgument, new CilOperand.Index(index));

    private static CilInstruction Int(int value) => new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Branch(CilOperation operation, int target) => new(0, 1, operation, new CilOperand.BranchTarget(target));

    private static CilInstruction Call(MethodDefinitionModel method) =>
        new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(Instance(method)));

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method && method.Value.Definition != Other ? method.Value : null;
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
