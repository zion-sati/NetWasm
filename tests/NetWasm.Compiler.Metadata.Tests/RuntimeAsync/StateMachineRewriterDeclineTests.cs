// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

// The state machine rewrite takes a kickoff and its MoveNext only as Roslyn writes them; anything else keeps the machine
// (the kickoff awaiting the task it returns, which still starts the machine). Each case changes Roslyn's kickoff or
// MoveNext in place, offsets kept, and the rewrite keeps the machine; a struct's async method keeps it too.
public sealed class StateMachineRewriterDeclineTests : IDisposable
{
    private const string Source = """
        using System;
        using System.Threading.Tasks;

        public sealed class Machines
        {
            public static async Task<string> Shown(int input)
            {
                try
                {
                    await Task.Yield();
                }
                catch (InvalidOperationException error) when (error.Message.Length > input)
                {
                }
                return input.ToString();
            }

            public static async Task<int> Sum(int input, int other)
            {
                var total = input;
                await Task.Yield();
                total += other;
                await Task.Yield();
                return total;
            }

            public static async Task<int> Known(int input)
            {
                var first = await Task.FromResult(input);
                var second = await new ValueTask<int>(input + 1);
                return first + second;
            }

            public static async ValueTask<int> Deferred(int input)
            {
                await Task.Yield();
                return input;
            }
        }

        public struct Valued
        {
            public async Task<int> Get(int input)
            {
                await Task.Yield();
                return input;
            }
        }
        """;

    private readonly TestAssets _assets = TestAssets.Create();
    private readonly IMetadataCompilationLease _lease;
    private readonly IMethodRepository _methods;
    private readonly IStateMachineRewriter _rewriter;

    public StateMachineRewriterDeclineTests()
    {
        var assembly = _assets.CompileSourceWithCompiler("MachineDeclines", Source, TestAssets.RepositorySdkVersion, "latest",
            optimize: true);
        _lease = MetadataCompilationTestFactory.Load(assembly, [_assets.CoreLib]);
        _methods = MetadataCapabilityTestData.Methods(_lease.Snapshot);
        var members = MetadataCapabilityTestData.RuntimeAsyncMembers(_lease.Snapshot);
        var definitions = MetadataCapabilityTestData.TypeDefinitions(_lease.Snapshot);
        _rewriter = StateMachineRewriterFactory.Create(() => members, MetadataCapabilityTestData.Fields(_lease.Snapshot), new CilBodyLayout(),
            new MetadataStackTypeResolver(definitions), new IntegerComparisonOperationDecider());
    }

    public void Dispose()
    {
        _lease.Dispose();
        _assets.Dispose();
    }

    [Fact]
    public void RoslynsMachineIsRewrittenAndAStructsIsKept()
    {
        var (kickoff, kickoffBody, moveNext, moveNextBody) = Machine("Machines", "Sum");
        Assert.False(Kept(_rewriter.Rewrite(kickoff, kickoffBody, (moveNext, moveNextBody))));
        // A struct's async method is no kickoff the rewrite takes, whatever machine it is given.
        var owner = MetadataCapabilityTestData.TypeFinder(_lease.Snapshot).FindType("Valued", "a test");
        var get = owner.Methods.Select(_methods.GetMethod).Single(candidate => candidate.Name == "Get");
        var valued = new MethodInstanceModel(get, CliTypeIdentity.FromDefinition(owner), [], get.Signature);
        Assert.True(Kept(_rewriter.Rewrite(valued, Decoded(valued), (moveNext, moveNextBody))));
        Assert.True(Kept(_rewriter.Rewrite(kickoff, kickoffBody, null)));
    }

    // A filtered handler inside MoveNext's catch, and an argument read through its field's address.
    [Fact]
    public void AMachineWithAFilterAndAnArgumentsAddressIsRewritten()
    {
        var (kickoff, kickoffBody, moveNext, moveNextBody) = Machine("Machines", "Shown");
        Assert.Contains(moveNextBody.ExceptionRegions, region => region.FilterOffset is not null);

        var rewritten = _rewriter.Rewrite(kickoff, kickoffBody, (moveNext, moveNextBody));

        Assert.False(Kept(rewritten));
        Assert.Contains(rewritten.Instructions, instruction => instruction.Operation == CilOperation.LoadArgumentAddress);
    }

    // A generic machine names its fields as instances of its instantiation.
    [Fact]
    public void AMachineOfFieldInstancesIsRewrittenAsOneOfDefinitions()
    {
        var (kickoff, kickoffBody, moveNext, moveNextBody) = Machine("Machines", "Sum");
        var fields = MetadataCapabilityTestData.Fields(_lease.Snapshot);
        var instances = moveNextBody with
        {
            Instructions = [.. moveNextBody.Instructions.Select(instruction => instruction is
            {
                Operation: CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.StoreField,
                Operand: CilOperand.Entity { Key: var key },
            } && fields.GetField(key) is var definition
                ? instruction with { Operand = new CilOperand.FieldInstance(new(definition, moveNext.DeclaringType, definition.SignatureType)) }
                : instruction)],
        };

        Assert.Equal(
            _rewriter.Rewrite(kickoff, kickoffBody, (moveNext, moveNextBody)).Instructions.Select(instruction => instruction.Operation),
            _rewriter.Rewrite(kickoff, kickoffBody, (moveNext, instances)).Instructions.Select(instruction => instruction.Operation));
    }

    // A kept machine whose task is a struct awaits it through a temporary, as a caller awaits a ValueTask.
    [Fact]
    public void AKeptValueTaskIsAwaitedThroughATemporary()
    {
        var (kickoff, kickoffBody, _, _) = Machine("Machines", "Deferred");

        var kept = _rewriter.Rewrite(kickoff, kickoffBody, null);

        Assert.True(Kept(kept));
        Assert.Contains(kept.Instructions, instruction => instruction.Operation == CilOperation.LoadLocalAddress);
        Assert.Contains(kept.Instructions, instruction => instruction.Operation == CilOperation.StoreLocal);
    }

    public static TheoryData<string> KickoffChanges =>
    [
        "no return", "a return before the start", "a statement of another kind", "a stored value of another kind",
        "an address of another field", "the task before the start", "a start of no machine",
    ];

    [Theory]
    [MemberData(nameof(KickoffChanges))]
    public void AKickoffWrittenOtherwiseKeepsTheMachine(string change)
    {
        var (kickoff, kickoffBody, moveNext, moveNextBody) = Machine("Machines", "Sum");
        var instructions = kickoffBody.Instructions;
        int Find(Func<CilInstruction, bool> match) => instructions.IndexOf(instructions.First(match));
        var start = Find(instruction => IsCall(instruction, "Start"));
        var task = Find(instruction => IsCall(instruction, "get_Task"));
        var argument = Find(instruction => instruction.Operation == CilOperation.LoadArgument);
        var changed = change switch
        {
            "no return" => instructions[..^1],
            "a return before the start" => Replace(instructions, argument - 1, CilOperation.Return, new CilOperand.None()),
            "a statement of another kind" => Replace(instructions, argument - 1, CilOperation.Nop, new CilOperand.None()),
            "a stored value of another kind" => Replace(instructions, argument, CilOperation.LoadNull, new CilOperand.None()),
            "an address of another field" => Replace(instructions, start - 2, CilOperation.LoadNull, new CilOperand.None()),
            // The start's statement and the task's change places.
            "the task before the start" => [.. instructions[..(start - 3)], .. instructions[(task - 2)..(task + 1)],
                .. instructions[(start - 3)..(start + 1)], .. instructions[(task + 1)..]],
            "a start of no machine" => Replace(instructions, start - 1, CilOperation.LoadNull, new CilOperand.None()),
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };

        Assert.True(Kept(_rewriter.Rewrite(kickoff, kickoffBody with { Instructions = changed }, (moveNext, moveNextBody))));
    }

    public static TheoryData<string> MoveNextChanges =>
    [
        "too short", "no catch", "a region outside the catch", "no fault", "a result not returned",
        "a result on another field", "a state local stored", "a field of no machine", "the state's address",
        "the builder read", "an argument stored", "a field operand of another kind", "a branch back carrying a value",
    ];

    [Theory]
    [MemberData(nameof(MoveNextChanges))]
    public void AMoveNextWrittenOtherwiseKeepsTheMachine(string change)
    {
        var (kickoff, kickoffBody, moveNext, moveNextBody) = Machine("Machines", "Sum");
        var instructions = moveNextBody.Instructions;
        int Find(Func<CilInstruction, bool> match) => instructions.IndexOf(instructions.First(match));
        bool Named(CilInstruction instruction, string name) => instruction.Operand switch
        {
            CilOperand.FieldInstance { Value: var field } => field.Definition.Name == name,
            CilOperand.Entity { Key: var key } when instruction.Operation is CilOperation.LoadField or CilOperation.LoadFieldAddress or
                CilOperation.StoreField => MetadataCapabilityTestData.Fields(_lease.Snapshot).GetField(key).Name == name,
            _ => false,
        };
        var setException = Find(instruction => IsCall(instruction, "SetException"));
        var setResult = Find(instruction => IsCall(instruction, "SetResult"));
        var hoisted = Find(instruction => instruction.Operation == CilOperation.LoadField && Named(instruction, "<total>5__2"));
        var builder = instructions.First(instruction => instruction.Operation == CilOperation.LoadFieldAddress &&
            Named(instruction, "<>t__builder")).Operand;
        var state = instructions[1].Operand;
        var stateLocal = ((CilOperand.Index)instructions[2].Operand).Value;
        var catchRegion = moveNextBody.ExceptionRegions.Single(region => region.Kind == CilExceptionRegionKind.Catch);
        var body = change switch
        {
            "too short" => moveNextBody with { Instructions = instructions[..1] },
            "no catch" => moveNextBody with { ExceptionRegions = [] },
            "a region outside the catch" => moveNextBody with
            {
                ExceptionRegions = [catchRegion, catchRegion with { TryOffset = 0, TryLength = 1 }],
            },
            "no fault" => With(instructions, setException, CilOperation.Call, Renamed(instructions[setException], "SetResultOther")),
            "a result not returned" => With(instructions, setResult + 1, CilOperation.Nop, new CilOperand.None()),
            "a result on another field" => With(instructions, setResult - 2, CilOperation.LoadFieldAddress, state),
            "a state local stored" => With(instructions, Find(instruction => instruction is
            {
                Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local },
            } && local == stateLocal && instructions.IndexOf(instruction) > 2), CilOperation.LoadLocalAddress, new CilOperand.Index(stateLocal)),
            "a field of no machine" => With(instructions, hoisted - 1, CilOperation.LoadNull, new CilOperand.None()),
            "the state's address" => With(instructions, hoisted, CilOperation.LoadFieldAddress, state),
            "the builder read" => With(instructions, hoisted, CilOperation.LoadField, builder),
            "an argument stored" => With(instructions, Find(instruction => instruction.Operation == CilOperation.StoreLocal &&
                instructions.IndexOf(instruction) > 2), CilOperation.StoreArgument, new CilOperand.Index(0)),
            "a field operand of another kind" => With(instructions, hoisted, CilOperation.LoadField, new CilOperand.None()),
            // The state's load becomes a branch to itself with the machine's address on the stack.
            "a branch back carrying a value" => With(instructions, 1, CilOperation.Branch, new CilOperand.BranchTarget(instructions[1].Offset)),
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };
        CilMethodBody With(ImmutableArray<CilInstruction> source, int index, CilOperation operation, CilOperand operand) =>
            moveNextBody with { Instructions = Replace(source, index, operation, operand) };

        Assert.True(Kept(_rewriter.Rewrite(kickoff, kickoffBody, (moveNext, body))));
    }

    // The builder hands the rewrite no MoveNext where MoveNext names a member its assembly lacks (the machine compiles as
    // any other method and reports it), or where the kickoff starts no machine through its builder.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheBuilderGivesNoMoveNextWhenItCannotHaveOne(bool missingMember)
    {
        var (kickoff, _, moveNext, _) = Machine("Machines", "Sum");
        var reader = MetadataCapabilityTestData.MethodBodies(_lease.Snapshot);
        object Kept(Type type) => reader.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == type).GetValue(reader)!;
        var decoders = new Decoders((ICilDecoderFactory)Kept(typeof(ICilDecoderFactory)), moveNext.Definition.Key, missingMember);
        var rewriter = new Recording();

        new StateMachineBodyBuilder(decoders, (IManagedAssemblyResolver)Kept(typeof(IManagedAssemblyResolver)), _methods, rewriter)
            .Build(kickoff);

        Assert.True(rewriter.Called);
        Assert.Null(rewriter.MoveNext);
    }

    // Decodes as the reader does, except that MoveNext names a missing member, or the kickoff's Start call is gone.
    private sealed class Decoders(ICilDecoderFactory inner, EntityKey moveNext, bool missingMember) : ICilDecoderFactory, ICilDecoder
    {
        public ICilDecoder Create() => this;

        public CilMethodBody Decode(ManagedAssembly source, MethodInstanceModel method)
        {
            if (missingMember && method.Definition.Key == moveNext)
            {
                throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.UnsupportedMetadata, "missing")
                {
                    MissingMember = new MissingMemberReference(MissingMemberKind.Method, "M", "MoveNext", 0, "missing"),
                });
            }
            var body = inner.Create().Decode(source, method);
            return missingMember || method.Definition.Key == moveNext
                ? body
                : body with
                {
                    Instructions = [.. body.Instructions.Select(instruction => IsCall(instruction, "Start")
                        ? instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }
                        : instruction)],
                };
        }
    }

    private sealed class Recording : IStateMachineRewriter
    {
        public bool Called { get; private set; }
        public (MethodInstanceModel Method, CilMethodBody Body)? MoveNext { get; private set; }

        public CilMethodBody Rewrite(MethodInstanceModel kickoff, CilMethodBody kickoffBody,
            (MethodInstanceModel Method, CilMethodBody Body)? moveNext)
        {
            (Called, MoveNext) = (true, moveNext);
            return kickoffBody;
        }
    }

    // An await whose result is not read through its awaiter's address keeps the machine; one whose awaitable it knows but
    // whose GetAwaiter, awaiter store or struct temporary is not Roslyn's goes through its awaiter instead of the
    // awaitable's Await, and the machine is still rewritten.
    [Theory]
    [InlineData("a result read from another local", true)]
    [InlineData("a result read by value", true)]
    [InlineData("no GetResult", true)]
    [InlineData("an awaiter stored elsewhere", false)]
    [InlineData("no GetAwaiter", false)]
    [InlineData("a struct temporary read by value", false)]
    [InlineData("a struct temporary of another local", false)]
    public void AnAwaitWrittenOtherwiseIsKeptOrTakenThroughItsAwaiter(string change, bool kept)
    {
        var (kickoff, kickoffBody, moveNext, moveNextBody) = Machine("Machines", "Known");
        var instructions = moveNextBody.Instructions;
        int Nth(string name, int nth) => instructions.Select((instruction, index) => (instruction, index))
            .Where(item => IsCall(item.instruction, name)).ElementAt(nth).index;
        var taskAwaiter = Nth("GetAwaiter", 0);
        var valueAwaiter = Nth("GetAwaiter", 1);
        var result = Nth("GetResult", 0);
        var awaiterLocal = ((CilOperand.Index)instructions[taskAwaiter + 1].Operand).Value;
        var valueAwaiterLocal = ((CilOperand.Index)instructions[valueAwaiter + 1].Operand).Value;
        var otherLocal = ((CilOperand.Index)instructions[2].Operand).Value;
        var changed = change switch
        {
            "a result read from another local" => Replace(instructions, result - 1, CilOperation.LoadLocalAddress, new CilOperand.Index(otherLocal)),
            "a result read by value" => Replace(instructions, result - 1, CilOperation.LoadLocal, new CilOperand.Index(awaiterLocal)),
            "no GetResult" => Replace(instructions, result, CilOperation.Call, Renamed(instructions[result], "GetResultOther")),
            "an awaiter stored elsewhere" => Replace(instructions, taskAwaiter + 1, CilOperation.StoreLocal,
                new CilOperand.Index(valueAwaiterLocal)),
            "no GetAwaiter" => Replace(instructions, taskAwaiter, instructions[taskAwaiter].Operation, Renamed(instructions[taskAwaiter], "GetAwaiterOther")),
            "a struct temporary read by value" => Replace(instructions, valueAwaiter - 1, CilOperation.LoadLocal,
                instructions[valueAwaiter - 1].Operand),
            "a struct temporary of another local" => Replace(instructions, valueAwaiter - 2, CilOperation.StoreLocal,
                new CilOperand.Index(awaiterLocal)),
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };

        Assert.Equal(kept, Kept(_rewriter.Rewrite(kickoff, kickoffBody, (moveNext, moveNextBody with { Instructions = changed }))));
    }

    // MoveNext is read before it is validated: a branch to its end, wherever it is, is the validator's to name, and the
    // rewrite never fails on it.
    [Fact]
    public void ABranchToTheEndOfMoveNextIsLeftForTheValidator()
    {
        var (kickoff, kickoffBody, moveNext, moveNextBody) = Machine("Machines", "Known");
        var instructions = moveNextBody.Instructions;
        var end = new CilOperand.BranchTarget(instructions[^1].NextOffset);
        var branches = Enumerable.Range(0, instructions.Length).Where(index => instructions[index].Operand is CilOperand.BranchTarget).ToArray();

        Assert.NotEmpty(branches);
        Assert.All(branches, branch => Assert.Null(Record.Exception(() => _rewriter.Rewrite(kickoff, kickoffBody,
            (moveNext, moveNextBody with { Instructions = Replace(instructions, branch, instructions[branch].Operation, end) })))));
    }

    // A read of the state's field that MoveNext's prologue did not cache reads -1.
    [Fact]
    public void AStateReadOutsideThePrologueReadsMinusOne()
    {
        var (kickoff, kickoffBody, moveNext, moveNextBody) = Machine("Machines", "Sum");
        var instructions = moveNextBody.Instructions;
        var hoisted = instructions.IndexOf(instructions.First(instruction => instruction.Operation == CilOperation.LoadField &&
            !Equals(instruction.Operand, instructions[1].Operand) && instructions.IndexOf(instruction) > 2 &&
            instructions[instructions.IndexOf(instruction) - 1].Operation == CilOperation.LoadArgument));

        var rewritten = _rewriter.Rewrite(kickoff, kickoffBody,
            (moveNext, moveNextBody with { Instructions = Replace(instructions, hoisted, CilOperation.LoadField, instructions[1].Operand) }));

        Assert.False(Kept(rewritten));
    }

    private (MethodInstanceModel Kickoff, CilMethodBody KickoffBody, MethodInstanceModel MoveNext, CilMethodBody MoveNextBody)
        Machine(string type, string method)
    {
        var owner = MetadataCapabilityTestData.TypeFinder(_lease.Snapshot).FindType(type, "a test");
        var kickoff = owner.Methods.Select(_methods.GetMethod).Single(candidate => candidate.Name == method);
        var moveNext = _methods.GetMethod(kickoff.StateMachineMoveNext!.Value);
        var machine = MetadataCapabilityTestData.Types(_lease.Snapshot).GetTypeDefinition(moveNext.DeclaringType);
        var kickoffInstance = new MethodInstanceModel(kickoff, CliTypeIdentity.FromDefinition(owner), [], kickoff.Signature);
        var moveNextInstance = new MethodInstanceModel(moveNext, CliTypeIdentity.FromDefinition(machine), [], moveNext.Signature);
        var bodies = MetadataCapabilityTestData.MethodBodies(_lease.Snapshot);
        return (kickoffInstance, Decoded(kickoffInstance), moveNextInstance, bodies.ReadMethodBody(moveNextInstance));
    }

    // The kickoff as Roslyn wrote it. The body reader gives the rewritten body, so the kickoff is decoded with the
    // decoder and assemblies the reader composes (its constructor's, read here as the reader keeps them).
    private CilMethodBody Decoded(MethodInstanceModel kickoff)
    {
        var reader = MetadataCapabilityTestData.MethodBodies(_lease.Snapshot);
        object Kept(Type type) => reader.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == type).GetValue(reader)!;
        var decoders = (ICilDecoderFactory)Kept(typeof(ICilDecoderFactory));
        var assemblies = (IManagedAssemblyResolver)Kept(typeof(IManagedAssemblyResolver));
        return decoders.Create().Decode(assemblies.Resolve(kickoff.Definition.Key.Assembly), kickoff);
    }

    private static bool Kept(CilMethodBody body) => body.Instructions.Any(instruction => IsCall(instruction, "Start"));

    private static bool IsCall(CilInstruction instruction, string name) => instruction is
    {
        Operation: CilOperation.Call or CilOperation.CallVirtual,
        Operand: CilOperand.MethodInstance { Value.Definition.Name: var called },
    } && called == name;

    private static CilOperand.MethodInstance Renamed(CilInstruction call, string name)
    {
        var method = ((CilOperand.MethodInstance)call.Operand).Value;
        return new CilOperand.MethodInstance(method with { Definition = method.Definition with { Name = name } });
    }

    private static ImmutableArray<CilInstruction> Replace(ImmutableArray<CilInstruction> instructions, int index, CilOperation operation,
        CilOperand operand) => instructions.SetItem(index, instructions[index] with { Operation = operation, Operand = operand });
}
