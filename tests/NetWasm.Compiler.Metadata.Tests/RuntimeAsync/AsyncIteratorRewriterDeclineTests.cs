// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

// The async iterator rewrite takes MoveNext only as Roslyn writes it; a machine written otherwise keeps its body
// (AsyncIteratorBodyBuilder awaits the ValueTask MoveNextAsync returns). Each case changes one instruction of Roslyn's
// MoveNext in place, its offsets kept, or gives DisposeAsync a body without what Roslyn's has, and the rewrite declines.
public sealed class AsyncIteratorRewriterDeclineTests : IDisposable
{
    private const string Source = """
        using System.Collections.Generic;
        using System.Threading.Tasks;

        public static class Iterators
        {
            public static async IAsyncEnumerable<int> Values(int input)
            {
                yield return input;
                if (input > 3) input++;
                await Task.Yield();
                yield return input + 1;
            }
        }
        """;

    private readonly TestAssets _assets = TestAssets.Create();
    private readonly IMetadataCompilationLease _lease;
    private readonly MethodInstanceModel _moveNext;
    private readonly MethodInstanceModel _moveNextAsync;
    private readonly MethodInstanceModel _disposeAsync;

    private readonly CilMethodBody _moveNextBody;
    private readonly IAsyncIteratorRewriter _rewriter;

    public AsyncIteratorRewriterDeclineTests()
    {
        var assembly = _assets.CompileSourceWithCompiler("IteratorDeclines", Source, TestAssets.RepositorySdkVersion, "latest",
            optimize: true);
        _lease = MetadataCompilationTestFactory.Load(assembly, [_assets.CoreLib]);
        var methods = MetadataCapabilityTestData.Methods(_lease.Snapshot);
        var types = MetadataCapabilityTestData.Types(_lease.Snapshot);
        using var image = new PEReader(File.OpenRead(assembly));
        var reader = image.GetMetadataReader();
        var name = new AssemblyIdentity(reader.GetString(reader.GetAssemblyDefinition().Name));
        MethodInstanceModel Named(string suffix)
        {
            var definition = methods.GetMethod(new EntityKey(name, MetadataTokens.GetToken(reader.MethodDefinitions.Single(handle =>
                reader.GetString(reader.GetTypeDefinition(reader.GetMethodDefinition(handle).GetDeclaringType()).Name)
                    .StartsWith("<Values>", StringComparison.Ordinal) &&
                reader.GetString(reader.GetMethodDefinition(handle).Name).EndsWith(suffix, StringComparison.Ordinal)))));
            return new(definition, CliTypeIdentity.FromDefinition(types.GetTypeDefinition(definition.DeclaringType)), [],
                definition.Signature);
        }
        _moveNext = Named("MoveNext");
        _moveNextAsync = Named(".MoveNextAsync");
        _disposeAsync = Named(".DisposeAsync");

        _moveNextBody = MetadataCapabilityTestData.MethodBodies(_lease.Snapshot).ReadMethodBody(_moveNext);
        var members = MetadataCapabilityTestData.RuntimeAsyncMembers(_lease.Snapshot);
        _rewriter = AsyncIteratorRewriterFactory.Create(() => members, MetadataCapabilityTestData.Fields(_lease.Snapshot), new CilBodyLayout(),
            new IntegerComparisonOperationDecider());
    }

    public void Dispose()
    {
        _lease.Dispose();
        _assets.Dispose();
    }

    [Fact]
    public void RoslynsMachineIsRewritten()
    {
        Assert.NotNull(Rewrite(_moveNextAsync, _moveNextBody));
        Assert.NotNull(Rewrite(_disposeAsync, _moveNextBody, DisposeBody(state: true, mode: true, unsupported: true)));
    }

    // A generic machine names its fields as instances of its instantiation.
    [Fact]
    public void AMachineOfFieldInstancesIsRewrittenAsOneOfDefinitions()
    {
        var fields = MetadataCapabilityTestData.Fields(_lease.Snapshot);
        var instances = _moveNextBody with
        {
            Instructions = [.. _moveNextBody.Instructions.Select(instruction => instruction is
            {
                Operation: CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.StoreField,
                Operand: CilOperand.Entity { Key: var key },
            } && fields.GetField(key) is var definition
                ? instruction with { Operand = new CilOperand.FieldInstance(new(definition, _moveNext.DeclaringType, definition.SignatureType)) }
                : instruction)],
        };

        Assert.Equal(Rewrite(_moveNextAsync, _moveNextBody)!.Instructions.Select(instruction => instruction.Operation),
            Rewrite(_moveNextAsync, instances)!.Instructions.Select(instruction => instruction.Operation));
    }

    public static TheoryData<string> Changes =>
    [
        "too short", "no machine first", "no state read", "a field operand of another kind", "no state local",
        "an await without its leave", "a completion on another field", "a result not returned", "a fault of no local",
        "no fault", "a branch back carrying a value", "a return inside", "the state shifted otherwise",
    ];

    [Theory]
    [MemberData(nameof(Changes))]
    public void MoveNextWrittenOtherwiseIsKept(string change)
    {
        var instructions = _moveNextBody.Instructions;
        int Find(Func<CilInstruction, bool> match) => instructions.IndexOf(instructions.First(match));
        int Call(string method) => Find(instruction =>
            instruction is { Operation: CilOperation.Call or CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value.Definition.Name: var name } } &&
            name == method);
        var changed = change switch
        {
            "too short" => instructions[..3],
            "no machine first" => Replace(instructions, 0, CilOperation.LoadNull, new CilOperand.None()),
            "no state read" => Replace(instructions, 1, CilOperation.LoadField, instructions[Find(instruction =>
                instruction.Operation == CilOperation.LoadField && !Equals(instruction.Operand, instructions[1].Operand))].Operand),
            "a field operand of another kind" => Replace(instructions, 1, CilOperation.LoadField, new CilOperand.Index(0)),
            "no state local" => Replace(instructions, 2, CilOperation.Pop, new CilOperand.None()),
            "an await without its leave" => Replace(instructions, Call("AwaitUnsafeOnCompleted") + 1, CilOperation.Nop, new CilOperand.None()),
            // The builder's address before Complete becomes the promise's.
            "a completion on another field" => Replace(instructions, Call("Complete") - 1, CilOperation.LoadFieldAddress,
                OtherAddress(instructions, Call("Complete") - 1)),
            "a result not returned" => Replace(instructions, Call("SetResult") + 1, CilOperation.Nop, new CilOperand.None()),
            "a fault of no local" => Replace(instructions, Call("SetException") - 1, CilOperation.LoadNull, new CilOperand.None()),
            // The promise's address before SetException becomes the builder's: no fault is found.
            "no fault" => Replace(instructions, Call("SetException") - 2, CilOperation.LoadFieldAddress,
                OtherAddress(instructions, Call("SetException") - 2)),
            // The dispatch's constant, after the cached state is loaded, becomes a branch to itself with the state on the stack.
            "a branch back carrying a value" => Replace(instructions, 4, CilOperation.Branch, new CilOperand.BranchTarget(instructions[4].Offset)),
            // The if's test becomes a return: a return that is none of MoveNext's exits.
            "a return inside" => Replace(instructions, Find(instruction => instruction.Operation == CilOperation.BranchIfLessThanOrEqualSigned),
                CilOperation.Return, new CilOperand.None()),
            // The dispatch's `ldc.i4 k; sub` on the cached state becomes an add, a consumer the state fold does not know.
            "the state shifted otherwise" => Replace(instructions, 5, CilOperation.Add, new CilOperand.None()),
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };

        Assert.Null(Rewrite(_moveNextAsync, _moveNextBody with { Instructions = changed }));
    }

    // The suspension of an await goes with its block, so a branch kept into it (the if's, retargeted to the leave after
    // AwaitUnsafeOnCompleted) would run what is gone: the rewrite declines.
    [Fact]
    public void ABranchIntoADroppedSuspensionIsKept()
    {
        var instructions = _moveNextBody.Instructions;
        var suspend = instructions.IndexOf(instructions.First(instruction => instruction is
        {
            Operation: CilOperation.Call or CilOperation.CallVirtual,
            Operand: CilOperand.MethodInstance { Value.Definition.Name: "AwaitUnsafeOnCompleted" },
        }));
        var branch = instructions.IndexOf(instructions.First(instruction => instruction.Operation == CilOperation.BranchIfLessThanOrEqualSigned));
        var changed = Replace(instructions, branch, instructions[branch].Operation, new CilOperand.BranchTarget(instructions[suspend + 1].Offset));

        Assert.Null(Rewrite(_moveNextAsync, _moveNextBody with { Instructions = changed }));
    }

    // MoveNext is read before it is validated: a branch to its end, wherever it is, is the validator's to name, and the
    // rewrite never fails on it.
    [Fact]
    public void ABranchToTheEndOfMoveNextIsLeftForTheValidator()
    {
        var instructions = _moveNextBody.Instructions;
        var end = new CilOperand.BranchTarget(instructions[^1].NextOffset);
        var branches = Enumerable.Range(0, instructions.Length).Where(index => instructions[index].Operand is CilOperand.BranchTarget).ToArray();

        Assert.NotEmpty(branches);
        Assert.All(branches, branch => Assert.Null(Record.Exception(() => Rewrite(_moveNextAsync,
            _moveNextBody with { Instructions = Replace(instructions, branch, instructions[branch].Operation, end) }))));
    }

    // Where the rewrite declines, or MoveNext names a member its assembly lacks, MoveNextAsync keeps the body Roslyn wrote,
    // awaiting the ValueTask it returns (the missing member is reported where the machine compiles).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADeclinedRewriteKeepsTheMemberAsRoslynWroteIt(bool missingMember)
    {
        var body = Builder(new Declining(missingMember)).Build(_moveNextAsync);

        Assert.Contains(body.Instructions, instruction => instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: var called } &&
            called == "Await");
    }

    // DisposeAsync is rewritten with the MoveNextAsync of its own machine.
    [Fact]
    public void ARewrittenMemberIsTheBody()
    {
        var rewriter = new Rewriting(_moveNextBody);

        Assert.Same(_moveNextBody, Builder(rewriter).Build(_disposeAsync));

        Assert.Equal((_disposeAsync.Definition.Key, _moveNextAsync.Definition.Key, _moveNext.Definition.Key), rewriter.Asked);
    }

    private AsyncIteratorBodyBuilder Builder(IAsyncIteratorRewriter rewriter)
    {
        var reader = MetadataCapabilityTestData.MethodBodies(_lease.Snapshot);
        object Kept(Type type) => reader.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == type).GetValue(reader)!;
        var members = MetadataCapabilityTestData.RuntimeAsyncMembers(_lease.Snapshot);
        return new((ICilDecoderFactory)Kept(typeof(ICilDecoderFactory)), (IManagedAssemblyResolver)Kept(typeof(IManagedAssemblyResolver)),
            MetadataCapabilityTestData.Methods(_lease.Snapshot), rewriter, new KickoffAwaitBuilder(() => members, new CilBodyLayout()));
    }

    private sealed class Rewriting(CilMethodBody rewritten) : IAsyncIteratorRewriter
    {
        public (EntityKey Member, EntityKey MoveNextAsync, EntityKey MoveNext) Asked { get; private set; }

        public CilMethodBody? Rewrite(MethodInstanceModel member, CilMethodBody memberBody, MethodInstanceModel moveNextAsync,
            MethodInstanceModel moveNext, CilMethodBody moveNextBody)
        {
            Asked = (member.Definition.Key, moveNextAsync.Definition.Key, moveNext.Definition.Key);
            return rewritten;
        }
    }

    private sealed class Declining(bool missingMember) : IAsyncIteratorRewriter
    {
        public CilMethodBody? Rewrite(MethodInstanceModel member, CilMethodBody memberBody, MethodInstanceModel moveNextAsync,
            MethodInstanceModel moveNext, CilMethodBody moveNextBody) => missingMember
            ? throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.UnsupportedMetadata, "missing")
            {
                MissingMember = new MissingMemberReference(MissingMemberKind.Method, "M", "MoveNext", 0, "missing"),
            })
            : null;
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void DisposeAsyncWrittenOtherwiseIsKept(bool state, bool mode, bool unsupported) =>
        Assert.Null(Rewrite(_disposeAsync, _moveNextBody, DisposeBody(state, mode, unsupported)));

    private CilMethodBody? Rewrite(MethodInstanceModel member, CilMethodBody moveNext, CilMethodBody? memberBody = null) =>
        _rewriter.Rewrite(member, memberBody ?? new CilMethodBody(member.Definition, 1, [], [new(0, 1, CilOperation.Return, new CilOperand.None())]),
            _moveNextAsync, _moveNext, moveNext);

    // A DisposeAsync body with Roslyn's state read, dispose mode store and NotSupportedException, each where asked.
    private CilMethodBody DisposeBody(bool state, bool mode, bool unsupported)
    {
        var instructions = _moveNextBody.Instructions;
        var stateField = instructions[1].Operand;
        var modeField = instructions.First(instruction => instruction.Operation == CilOperation.LoadField &&
            IsNamed(instruction, "<>w__disposeMode")).Operand;
        var notSupported = MetadataCapabilityTestData.TypeFinder(_lease.Snapshot).FindType("System.NotSupportedException", "a test");
        var methods = MetadataCapabilityTestData.Methods(_lease.Snapshot);
        var constructor = notSupported.Methods.Select(methods.GetMethod)
            .First(method => method.Name == ".ctor" && method.Signature.ParameterSignatureTypes.IsEmpty);
        var body = new List<(CilOperation, CilOperand)>();
        if (state) body.AddRange([(CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadField, stateField), (CilOperation.Pop, new CilOperand.None())]);
        if (mode) body.AddRange([(CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.StoreField, modeField)]);
        if (unsupported)
        {
            body.Add((CilOperation.NewObject, new CilOperand.MethodInstance(new MethodInstanceModel(constructor,
                CliTypeIdentity.FromDefinition(notSupported), [], constructor.Signature))));
            body.Add((CilOperation.Pop, new CilOperand.None()));
        }
        body.Add((CilOperation.Return, new CilOperand.None()));
        return new CilMethodBody(_disposeAsync.Definition, 2, [],
            [.. body.Select((item, index) => new CilInstruction(index, index + 1, item.Item1, item.Item2))]);
    }

    private bool IsNamed(CilInstruction instruction, string field) => instruction.Operand switch
    {
        CilOperand.FieldInstance { Value: var instance } => instance.Definition.Name == field,
        CilOperand.Entity { Key: var key } => MetadataCapabilityTestData.Fields(_lease.Snapshot).GetField(key).Name == field,
        _ => false,
    };

    // The address of another of the machine's fields than the one at the index takes.
    private static CilOperand OtherAddress(ImmutableArray<CilInstruction> instructions, int index) => instructions
        .First(instruction => instruction.Operation == CilOperation.LoadFieldAddress && !Equals(instruction.Operand, instructions[index].Operand))
        .Operand;

    private static ImmutableArray<CilInstruction> Replace(ImmutableArray<CilInstruction> instructions, int index, CilOperation operation,
        CilOperand operand) => instructions.SetItem(index, instructions[index] with { Operation = operation, Operand = operand });
}
