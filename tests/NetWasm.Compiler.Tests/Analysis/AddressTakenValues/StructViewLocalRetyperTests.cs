// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Core.CilOperation;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// Applying the retype the finder names to a body: its edits and local types, over in-memory bodies with a finder
// that returns a set retype. A body without both a local's address and an Unsafe.As call, a disabled retyper, or a
// finder that names nothing leaves the body as it is; only a body with a view reaches the finder.
public sealed class StructViewLocalRetyperTests
{
    private static readonly AssemblyIdentity Assembly = new("StructViewLocalRetyperUnitTests");
    private static readonly CliTypeIdentity Matrix = CliTypeIdentity.Named(Assembly, "Fixture", "Matrix", isValueType: true);
    private static readonly CliTypeIdentity Impl = CliTypeIdentity.Named(Assembly, "Fixture", "Impl", isValueType: true);
    private static readonly EntityKey AsKey = new(Assembly, 0x06000010);
    private static readonly EntityKey AsRefKey = new(Assembly, 0x06000011);
    private static readonly EntityKey OtherKey = new(Assembly, 0x06000012);

    // ldloca 0; call As<Matrix, Impl>; ldobj Impl; ret: the finder's edits and types are the result.
    [Fact]
    public void TheFindersRetypeIsApplied()
    {
        var body = Body(AsKey);
        var finder = new Finder(new(
            [(0, Impl)],
            [(0, body.Instructions[0] with { Operation = LoadLocal }), (1, body.Instructions[1] with { Operation = Nop, Operand = new CilOperand.None() })]));

        var result = Retyper(finder).Retype(body);

        Assert.Equal([LoadLocal, Nop, LoadObject, Return], result.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal([Impl], result.LocalSignatureTypes);
        Assert.Equal(body.Instructions[2], result.Instructions[2]);
        Assert.Same(body, finder.Bodies.Single());
    }

    [Fact]
    public void ARetypeOfNothingKeepsTheBody()
    {
        var body = Body(AsKey);
        var finder = new Finder(StructViewRetype.None);

        Assert.Same(body, Retyper(finder).Retype(body));
        Assert.Single(finder.Bodies);
    }

    // Without an address taken, an Unsafe.As call (AsRef, another intrinsic-less call), or when disabled, the finder
    // is never asked.
    [Theory]
    [InlineData("no address")]
    [InlineData("AsRef only")]
    [InlineData("another call")]
    [InlineData("disabled")]
    public void ABodyWithoutAViewIsNotRead(string shape)
    {
        var body = shape switch
        {
            "no address" => Body(AsKey, address: false),
            "AsRef only" => Body(AsRefKey),
            "another call" => Body(OtherKey),
            _ => Body(AsKey),
        };
        var finder = new Finder(StructViewRetype.None);

        Assert.Same(body, Retyper(finder, enabled: shape != "disabled").Retype(body));
        Assert.Empty(finder.Bodies);
    }

    [Fact]
    public void EveryCollaboratorIsRequired()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = Validator();
        var origins = new StackValueOriginAnalysis();
        var intrinsics = new Intrinsics();
        var finder = new Finder(StructViewRetype.None);
        Assert.Throws<ArgumentNullException>(() => new StructViewLocalRetyper(null!, stacks, origins, intrinsics, finder, true));
        Assert.Throws<ArgumentNullException>(() => new StructViewLocalRetyper(graphs, null!, origins, intrinsics, finder, true));
        Assert.Throws<ArgumentNullException>(() => new StructViewLocalRetyper(graphs, stacks, null!, intrinsics, finder, true));
        Assert.Throws<ArgumentNullException>(() => new StructViewLocalRetyper(graphs, stacks, origins, null!, finder, true));
        Assert.Throws<ArgumentNullException>(() => new StructViewLocalRetyper(graphs, stacks, origins, intrinsics, null!, true));
        Assert.Throws<ArgumentNullException>(() => Retyper(finder).Retype(null!));
    }

    private static StructViewLocalRetyper Retyper(Finder finder, bool enabled = true) =>
        new(new ControlFlowGraphBuilderFactory().Create(), Validator(), new StackValueOriginAnalysis(), new Intrinsics(), finder, enabled);

    private static ITypedStackValidator Validator()
    {
        var repository = new Repository();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(repository, repository, repository);
    }

    // static Impl Run(Impl source): ldloca 0 (or ldarga 0); call <key><Matrix, Impl>; ldobj Impl; ret, with a Matrix local.
    private static CilMethodBody Body(EntityKey call, bool address = true)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.ManagedByReference(Impl), CliTypeIdentity.ManagedByReference(Matrix));
        var definition = new MethodDefinitionModel(call, new(Assembly, 0x02000001), "Call", true, signature, 1) { GenericArity = 2 };
        var view = new MethodInstanceModel(definition, CliTypeIdentity.Named(Assembly, "Fixture", "Unsafe", true), [Matrix, Impl], signature);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(Impl, Matrix), 1);
        var code = new CilBuilder().Local(address ? LoadLocalAddress : LoadArgumentAddress, 0)
            .Op(Call, new CilOperand.MethodInstance(view)).Op(LoadObject, new CilOperand.TypeIdentity(Impl)).Return();
        return new(method, 8, [CliValueKind.ValueType], code.Build()) { LocalSignatureTypes = [Matrix] };
    }

    // Returns the retype it is given, and records the bodies it is asked about.
    private sealed class Finder(StructViewRetype retype) : IStructViewLocalFinder
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public StructViewRetype Find(CilMethodBody body, ValidatedControlFlowGraph validated, StackValueOrigins origins)
        {
            Bodies.Add(body);
            return retype;
        }
    }

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method == AsKey ? RuntimeIntrinsic.UnsafeAs : RuntimeIntrinsic.UnsafeAsRefManaged;
            return method == AsKey || method == AsRefKey;
        }
    }

    private sealed class Repository : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
