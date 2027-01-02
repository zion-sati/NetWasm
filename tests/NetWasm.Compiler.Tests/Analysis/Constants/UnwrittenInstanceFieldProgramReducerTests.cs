// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NetWasm.Compiler.Tests.Analysis.StaticArrays.StaticArrayTestSupport;

// A read of an unwritten field through the method's own `this` drops the load, since `this` is never null; a method
// that stores to its argument 0 or takes its address, which only hand-written IL does in a class, may hold another
// object there, so the load stays for its null check. UnwrittenInstanceFieldCorpusTests covers what C# programs reach.
public sealed class UnwrittenInstanceFieldProgramReducerTests
{
    private static readonly AssemblyIdentity Fixture = new("UnwrittenInstanceFields");
    private static readonly EntityKey GaugeKey = new(Fixture, 0x02000001);
    private static readonly CliTypeIdentity Gauge = CliTypeIdentity.Named(Fixture, "Fixture", "Gauge", false);
    private static readonly FieldDefinitionModel Level = new(new(Fixture, 0x04000001), GaugeKey, "_level", CliValueKind.I4, false);
    private static readonly CilInstruction Zero = I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0));

    [Fact]
    public void AReadThroughThisDropsTheLoad()
    {
        var body = Reduced(I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), I(1, CilOperation.LoadField, Field()),
            I(2, CilOperation.Return));

        Assert.Equal([CilOperation.LoadArgument, CilOperation.Pop, CilOperation.LoadInt32, CilOperation.Return],
            body.Instructions.Select(instruction => instruction.Operation));
    }

    [Theory]
    [InlineData(CilOperation.StoreArgument)]
    [InlineData(CilOperation.LoadArgumentAddress)]
    public void AMethodThatMayReplaceItsThisKeepsTheLoad(CilOperation replacement)
    {
        // ldnull; starg.0, or ldarga.0; pop: then this._level.
        CilInstruction[] prefix = replacement == CilOperation.StoreArgument
            ? [I(0, CilOperation.LoadNull), I(1, replacement, new CilOperand.Index(0))]
            : [I(0, replacement, new CilOperand.Index(0)), I(1, CilOperation.Pop)];
        var body = Reduced([.. prefix, I(2, CilOperation.LoadArgument, new CilOperand.Index(0)), I(3, CilOperation.LoadField, Field()),
            I(4, CilOperation.Return)]);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadField, CilOperation.Pop, CilOperation.LoadInt32, CilOperation.Return],
            body.Instructions.Skip(2).Select(instruction => instruction.Operation));
    }

    [Theory]
    [InlineData(CilOperation.StoreArgument)]
    [InlineData(CilOperation.LoadArgumentAddress)]
    public void AnotherArgumentsStoreOrAddressLeavesThisAlone(CilOperation access)
    {
        // ldc.i4.1; starg.1, or ldarga.1; pop: then this._level.
        CilInstruction[] prefix = access == CilOperation.StoreArgument
            ? [I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(1, access, new CilOperand.Index(1))]
            : [I(0, access, new CilOperand.Index(1)), I(1, CilOperation.Pop)];
        var body = Reduced([.. prefix, I(2, CilOperation.LoadArgument, new CilOperand.Index(0)), I(3, CilOperation.LoadField, Field()),
            I(4, CilOperation.Return)]);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.Pop, CilOperation.LoadInt32, CilOperation.Return],
            body.Instructions.Skip(2).Select(instruction => instruction.Operation));
    }

    [Fact]
    public void ItRejectsMissingCollaboratorsAndArguments()
    {
        var writes = new InstantiationFieldWriteCollector(new Facts(), new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder()));
        var facts = new Facts();
        var defaults = new Defaults();
        var rewrites = new Rewrites();
        Assert.Throws<ArgumentNullException>(() => new UnwrittenInstanceFieldProgramReducer(null!, facts, facts, facts, defaults, rewrites, new ControlTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new UnwrittenInstanceFieldProgramReducer(writes, null!, facts, facts, defaults, rewrites, new ControlTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new UnwrittenInstanceFieldProgramReducer(writes, facts, null!, facts, defaults, rewrites, new ControlTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new UnwrittenInstanceFieldProgramReducer(writes, facts, facts, null!, defaults, rewrites, new ControlTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new UnwrittenInstanceFieldProgramReducer(writes, facts, facts, facts, null!, rewrites, new ControlTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new UnwrittenInstanceFieldProgramReducer(writes, facts, facts, facts, defaults, null!, new ControlTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new UnwrittenInstanceFieldProgramReducer(writes, facts, facts, facts, defaults, rewrites, null!));
        var reducer = Reducer();
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(Program(Method(I(0, CilOperation.Return))), null!));
    }

    private static CilMethodBody Reduced(params CilInstruction[] instructions) =>
        Assert.Single(Reducer().Reduce(Program(Method(instructions)), ReachabilityRoots.Empty)).Value;

    private static UnwrittenInstanceFieldProgramReducer Reducer()
    {
        var facts = new Facts();
        return new(new InstantiationFieldWriteCollector(facts, new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder())), facts, facts, facts, new Defaults(), new Rewrites(), new ControlTargetFinder());
    }

    private static CilOperand.Entity Field() => new(Level.Key);

    // int Gauge.Read(int other): an instance method of a class.
    private static ManagedMethodBody Method(params CilInstruction[] instructions)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        var method = new MethodInstanceModel(new(new(Fixture, 0x06000001), GaugeKey, "Read", false, signature, 1), Gauge, [], signature);
        var numbered = instructions.Select((instruction, index) => instruction with { Offset = index, NextOffset = index + 1 });
        return Managed(new CilMethodBody(method.Definition, 8, [], [.. numbered]) { MethodInstance = method });
    }

    private sealed class Facts : IFieldRepository, ITypeIdentityResolver, ITypeDefinitionResolver
    {
        public FieldDefinitionModel GetField(EntityKey key) => key == Level.Key ? Level : throw new KeyNotFoundException(key.ToString());

        public CliTypeIdentity GetTypeIdentity(EntityKey type) => type == GaugeKey ? Gauge : throw new KeyNotFoundException(type.ToString());

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            identity == Gauge ? new(GaugeKey, "Fixture", "Gauge", false, [Level.Key], []) : throw new KeyNotFoundException(identity.CanonicalName);
    }

    private sealed class Defaults : IInstanceFieldDefaults
    {
        public CilInstruction? Default(FieldDefinitionModel field) => Zero;
    }

    private sealed class Rewrites : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }
}
