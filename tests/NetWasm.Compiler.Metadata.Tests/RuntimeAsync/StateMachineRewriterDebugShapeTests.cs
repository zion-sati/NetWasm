// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

// A Debug build's await stores its result into a hoisted local's field (`ldarg.0; ldloca awaiter; call GetResult;
// stfld`): the rewrite takes the awaitable's Await in place of the awaiter and moves the `ldarg.0` behind it, so control
// must not reach that `ldarg.0` by a branch. Roslyn's machine is rewritten; one with a branch to it keeps the machine.
public sealed class StateMachineRewriterDebugShapeTests : IDisposable
{
    private const string Source = """
        using System.Threading.Tasks;

        public sealed class Machines
        {
            public static async Task<int> Known(int input)
            {
                var first = await Task.FromResult(input);
                if (input > 3) first++;
                var second = await Task.FromResult(first);
                return first + second;
            }
        }
        """;

    private readonly TestAssets _assets = TestAssets.Create();
    private readonly IMetadataCompilationLease _lease;
    private readonly IMethodRepository _methods;
    private readonly StateMachineRewriter _rewriter;

    public StateMachineRewriterDebugShapeTests()
    {
        var assembly = _assets.CompileSourceWithCompiler("MachineDebugShapes", Source, TestAssets.RepositorySdkVersion, "latest",
            optimize: false);
        _lease = MetadataCompilationTestFactory.Load(assembly, [_assets.CoreLib]);
        _methods = MetadataCapabilityTestData.Methods(_lease.Snapshot);
        var members = MetadataCapabilityTestData.RuntimeAsyncMembers(_lease.Snapshot);
        var definitions = MetadataCapabilityTestData.TypeDefinitions(_lease.Snapshot);
        _rewriter = new StateMachineRewriter(() => members, MetadataCapabilityTestData.Fields(_lease.Snapshot), new CilBodyLayout(),
            new MetadataStackTypeResolver(definitions));
    }

    public void Dispose()
    {
        _lease.Dispose();
        _assets.Dispose();
    }

    [Fact]
    public void ABranchToTheAwaitsMovedReceiverKeepsTheMachine()
    {
        var (kickoff, kickoffBody, moveNext, moveNextBody) = Machine();
        var instructions = moveNextBody.Instructions;
        var getResults = Enumerable.Range(0, instructions.Length).Where(index => IsCall(instructions[index], "GetResult")).ToArray();
        // The second await's `ldarg.0; ldloca awaiter; call GetResult`: the receiver the store takes, before the awaiter's
        // address.
        Assert.Equal(CilOperation.LoadArgument, instructions[getResults[1] - 2].Operation);
        var receiver = new CilOperand.BranchTarget(instructions[getResults[1] - 2].Offset);
        // The if between the awaits.
        var branch = Enumerable.Range(getResults[0], getResults[1] - getResults[0])
            .First(index => instructions[index].Operation is CilOperation.BranchIfFalse or CilOperation.BranchIfTrue);

        Assert.False(Kept(_rewriter.Rewrite(kickoff, kickoffBody, (moveNext, moveNextBody))));
        Assert.True(Kept(_rewriter.Rewrite(kickoff, kickoffBody,
            (moveNext, moveNextBody with { Instructions = instructions.SetItem(branch, instructions[branch] with { Operand = receiver }) }))));
    }

    // A switch the rewrite keeps is laid out with its targets: the if's `brfalse` as `switch [target]`, which branches
    // on zero as brfalse does.
    [Fact]
    public void ASwitchItKeepsIsLaidOutWithItsTargets()
    {
        var (kickoff, kickoffBody, moveNext, moveNextBody) = Machine();
        var instructions = moveNextBody.Instructions;
        var getResults = Enumerable.Range(0, instructions.Length).Where(index => IsCall(instructions[index], "GetResult")).ToArray();
        var test = Enumerable.Range(getResults[0], getResults[1] - getResults[0])
            .First(index => instructions[index].Operation == CilOperation.BranchIfFalse);
        var target = ((CilOperand.BranchTarget)instructions[test].Operand).Offset;

        var rewritten = _rewriter.Rewrite(kickoff, kickoffBody, (moveNext, moveNextBody with
        {
            Instructions = instructions.SetItem(test, instructions[test] with { Operation = CilOperation.Switch, Operand = new CilOperand.SwitchTargets([target]) }),
        }));

        Assert.False(Kept(rewritten));
        Assert.Contains(rewritten.Instructions, instruction => instruction.Operation == CilOperation.Switch);
    }

    private (MethodInstanceModel Kickoff, CilMethodBody KickoffBody, MethodInstanceModel MoveNext, CilMethodBody MoveNextBody) Machine()
    {
        var owner = MetadataCapabilityTestData.TypeFinder(_lease.Snapshot).FindType("Machines");
        var kickoff = owner.Methods.Select(_methods.GetMethod).Single(candidate => candidate.Name == "Known");
        var moveNext = _methods.GetMethod(kickoff.StateMachineMoveNext!.Value);
        var machine = MetadataCapabilityTestData.Types(_lease.Snapshot).GetTypeDefinition(moveNext.DeclaringType);
        var kickoffInstance = new MethodInstanceModel(kickoff, CliTypeIdentity.FromDefinition(owner), [], kickoff.Signature);
        var moveNextInstance = new MethodInstanceModel(moveNext, CliTypeIdentity.FromDefinition(machine), [], moveNext.Signature);
        var reader = MetadataCapabilityTestData.MethodBodies(_lease.Snapshot);
        // The kickoff as Roslyn wrote it: the reader gives the rewritten body, so it is decoded with the reader's decoder.
        object KeptBy(Type type) => reader.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == type).GetValue(reader)!;
        var decoders = (ICilDecoderFactory)KeptBy(typeof(ICilDecoderFactory));
        var assemblies = (IManagedAssemblyResolver)KeptBy(typeof(IManagedAssemblyResolver));
        var kickoffBody = decoders.Create().Decode(assemblies.Resolve(kickoff.Key.Assembly), kickoffInstance);
        return (kickoffInstance, kickoffBody, moveNextInstance, reader.ReadMethodBody(moveNextInstance));
    }

    private static bool Kept(CilMethodBody body) => body.Instructions.Any(instruction => IsCall(instruction, "Start"));

    private static bool IsCall(CilInstruction instruction, string name) => instruction is
    {
        Operation: CilOperation.Call or CilOperation.CallVirtual,
        Operand: CilOperand.MethodInstance { Value.Definition.Name: var called },
    } && called == name;
}
