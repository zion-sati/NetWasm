// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Metadata.Tests.CallReplacements;

public sealed class CallReplacingCilDecoderTests : IDisposable
{
    private readonly ReplacementProgram _program = new();

    public void Dispose() => _program.Dispose();

    [Theory]
    [InlineData("Construct", "New")]
    [InlineData("Call", "Number")]
    [InlineData("InGeneric", "New")]
    public void AReplacedInstructionCallsTheTargetInItsPlace(string method, string target)
    {
        var replacement = _program.Replace(method, target);
        var before = _program.Body(method);

        var after = _program.Body(method, replacement);

        Assert.Equal(before.Instructions.Length, after.Instructions.Length);
        foreach (var (old, now) in before.Instructions.Zip(after.Instructions))
        {
            if (old.Offset != replacement.IlOffset)
            {
                Assert.Equal((old.Offset, old.NextOffset, old.Operation), (now.Offset, now.NextOffset, now.Operation));
                continue;
            }
            Assert.Equal((old.NextOffset, old.CallSite, CilOperation.Call), (now.NextOffset, now.CallSite, now.Operation));
            Assert.Equal(target, Assert.IsType<CilOperand.MethodInstance>(now.Operand).Value.Definition.Name);
        }
    }

    // A finally block runs from each way out of its try, and decoding may copy it for them.
    [Fact]
    public void EveryCopyOfAReplacedCallIsReplaced()
    {
        var body = _program.Body("Finally", _program.Replace("Finally", "Number"));

        var called = body.Instructions.Where(instruction => instruction.Operation is CilOperation.Call or CilOperation.NewObject)
            .Select(instruction => Assert.IsType<CilOperand.MethodInstance>(instruction.Operand).Value.Definition.Name).ToArray();

        Assert.NotEmpty(called);
        Assert.All(called, name => Assert.Equal("Number", name));
    }

    [Fact]
    public void OtherMethodsReadAsTheyWere()
    {
        var plain = _program.Body("Twice");
        var body = _program.Body("Twice", _program.Replace("Construct", "New"));

        Assert.Equal(plain.Instructions.Select(instruction => (instruction.Offset, instruction.Operation)),
            body.Instructions.Select(instruction => (instruction.Offset, instruction.Operation)));
        Assert.Equal(2, body.Instructions.Count(instruction => instruction.Operation == CilOperation.NewObject));
    }

    [Fact]
    public void ALeaseWithReplacementsOwnsItsProgram()
    {
        var applier = new CallReplacementApplier(new Resolvers(_program));

        var lease = applier.Apply(_program, [_program.Replace("Construct", "New")]);

        Assert.Single(lease.Snapshot.CallReplacements);
        lease.Dispose();
        Assert.True(_program.Disposed);
        Assert.Throws<ObjectDisposedException>(() => lease.Snapshot);
    }

    [Fact]
    public void AProgramWithoutReplacementsStaysItself()
    {
        var applier = new CallReplacementApplier(new Resolvers(_program));

        Assert.Same(_program, applier.Apply(_program, []));
        Assert.Same(_program, applier.Apply(_program, default));
        Assert.Empty(_program.Snapshot.CallReplacements);
    }

    [Fact]
    public void AListThatDoesNotFitDisposesTheProgram()
    {
        var applier = new CallReplacementApplier(new Resolvers(_program));
        var replacement = _program.Replace("Construct", "Number");

        Assert.Throws<CompilerException>(() => applier.Apply(_program, [replacement]));

        Assert.True(_program.Disposed);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var replacements = ImmutableDictionary<CallReplacementSite, EntityKey>.Empty;
        Assert.Throws<ArgumentNullException>(() => new CallReplacementApplier(null!));
        Assert.Throws<ArgumentNullException>(() => new CallReplacementApplier(new Resolvers(_program)).Apply(null!, []));
        Assert.Throws<ArgumentNullException>(() => new CallReplacingCompilationLease(null!, replacements));
        Assert.Throws<ArgumentNullException>(() => new CallReplacingCompilationLease(_program, null!));
        Assert.Throws<ArgumentNullException>(() => new CallReplacingCilDecoderFactory(null!, replacements, null!, null!));
        var decoder = new Decoder();
        Assert.Throws<ArgumentNullException>(() => new CallReplacingCilDecoder(null!, replacements, decoder, decoder));
        Assert.Throws<ArgumentNullException>(() => new CallReplacingCilDecoder(decoder, null!, decoder, decoder));
        Assert.Throws<ArgumentNullException>(() => new CallReplacingCilDecoder(decoder, replacements, null!, decoder));
        Assert.Throws<ArgumentNullException>(() => new CallReplacingCilDecoder(decoder, replacements, decoder, null!));
    }

    private sealed class Resolvers(ReplacementProgram program) : ICallReplacementResolverFactory, ICallReplacementResolver
    {
        public ICallReplacementResolver Create(MetadataCompilationSnapshot snapshot) => this;

        public ImmutableDictionary<CallReplacementSite, EntityKey> Resolve(ImmutableArray<CallReplacement> replacements) =>
            program.Resolve([.. replacements]);
    }

    private sealed class Decoder : ICilDecoder, IManagedAssemblyResolver, IMetadataMethodReferenceResolver
    {
        public CilMethodBody Decode(ManagedAssembly assembly, MethodInstanceModel methodInstance) => throw new InvalidOperationException();

        public ManagedAssembly Resolve(AssemblyIdentity identity) => throw new InvalidOperationException();

        public MethodInstanceModel Resolve(MetadataAssemblySnapshot source, int metadataToken, string methodDisplayName, int ilOffset,
            CliGenericContext? genericContext = null) => throw new InvalidOperationException();
    }
}
