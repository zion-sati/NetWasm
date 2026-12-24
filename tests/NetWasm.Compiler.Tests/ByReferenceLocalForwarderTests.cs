// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

// The by-reference locals that hold a vector variable's address, or another variable's the caller accepts, and become
// that address at each load, and the ones that keep their storage. VectorLocalLaneStoreCompilationTests run `ref` locals and inlined `ref` and `in`
// parameters against desktop .NET.
public sealed class ByReferenceLocalForwarderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Single = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    private static readonly CliTypeIdentity Vector4 = CliTypeIdentity.Named(TestCoreLib.Assembly, "System.Numerics", "Vector4", isValueType: true);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixture", "Pair", isValueType: true);

    [Fact]
    public void ALocalHoldingAVectorLocalsAddressBecomesThatAddress()
    {
        var body = Body(Vector4, code => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadFloat32, 2.0).Op(CilOperation.StoreField, Lane("Y"))
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, Lane("X")).Op(CilOperation.Pop).Return());

        var rewritten = Forwarder().Rewrite(body, NoOthers).Body;

        Assert.Equal(
            [CilOperation.Nop, CilOperation.Nop, CilOperation.LoadLocalAddress, CilOperation.LoadFloat32, CilOperation.StoreField,
                CilOperation.LoadLocalAddress, CilOperation.LoadField, CilOperation.Pop, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[2].Operand);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[5].Operand);
        Assert.Equal(body.Instructions.Select(static instruction => instruction.Offset),
            rewritten.Instructions.Select(static instruction => instruction.Offset));
    }

    // An inlined call's `in` or `ref` parameter spills the caller's argument address the same way.
    [Fact]
    public void ALocalHoldingAVectorArgumentsAddressBecomesThatAddress()
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Vector4]), 1);
        var instructions = new CilBuilder().Local(CilOperation.LoadArgumentAddress, 0).Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadField, Lane("Z")).Op(CilOperation.Pop).Return().Build();
        var body = new CilMethodBody(method, 8, [CliValueKind.ManagedAddress], instructions)
        {
            LocalSignatureTypes = [CliTypeIdentity.ManagedByReference(Vector4)],
        };

        var rewritten = Forwarder().Rewrite(body, NoOthers).Body;

        Assert.Equal(CilOperation.LoadArgumentAddress, rewritten.Instructions[2].Operation);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[2].Operand);
    }

    // ldloca 0; ldflda X; stloc 1, as `ref var x = ref v.X` leaves it: each load of the holder becomes the lane's address
    // again, ldloca 0; ldflda X, and the three instructions go.
    [Fact]
    public void ALocalHoldingAVectorLanesAddressBecomesThatAddress()
    {
        var body = Body(Vector4, code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Lane("X"))
            .Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadFloat32, 2.0)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Single)).Local(CilOperation.LoadLocal, 1)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Single)).Op(CilOperation.Pop).Return(), Single);

        var rewritten = Forwarder().Rewrite(body, NoOthers).Body;

        Assert.Equal(
            [CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.LoadLocalAddress, CilOperation.LoadFieldAddress,
                CilOperation.LoadFloat32, CilOperation.StoreObject, CilOperation.LoadLocalAddress,
                CilOperation.LoadFieldAddress, CilOperation.LoadObject, CilOperation.Pop, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.All([3, 7], index => Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[index].Operand));
        Assert.All([4, 8], index => Assert.Equal(Lane("X"), rewritten.Instructions[index].Operand));
        Assert.Equal(Enumerable.Range(0, 12), rewritten.Instructions.Select(static instruction => instruction.Offset));
    }

    // ref var x = ref v.X; ref var y = ref v.Y; y = 2; x = 3: the second holder is loaded first, and each load becomes
    // its own lane's address.
    [Fact]
    public void TwoLaneHoldersLoadedOutOfOrderEachBecomeTheirLanesAddress()
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        var instructions = new CilBuilder().Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Lane("X"))
            .Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Lane("Y"))
            .Local(CilOperation.StoreLocal, 2).Local(CilOperation.LoadLocal, 2).Op(CilOperation.LoadFloat32, 2.0)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Single)).Local(CilOperation.LoadLocal, 1)
            .Op(CilOperation.LoadFloat32, 3.0).Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Single)).Return().Build();
        var body = new CilMethodBody(method, 8, [Vector4.StackKind, CliValueKind.ManagedAddress, CliValueKind.ManagedAddress],
            instructions)
        {
            LocalSignatureTypes =
                [Vector4, CliTypeIdentity.ManagedByReference(Single), CliTypeIdentity.ManagedByReference(Single)],
        };

        var rewritten = Forwarder().Rewrite(body, NoOthers).Body;

        Assert.Equal(
            [CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop,
                CilOperation.LoadLocalAddress, CilOperation.LoadFieldAddress, CilOperation.LoadFloat32, CilOperation.StoreObject,
                CilOperation.LoadLocalAddress, CilOperation.LoadFieldAddress, CilOperation.LoadFloat32, CilOperation.StoreObject,
                CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(Lane("Y"), rewritten.Instructions[7].Operand);
        Assert.Equal(Lane("X"), rewritten.Instructions[11].Operand);
    }

    // ldarga 0; ldflda W; stloc 0, as an inlined call's `ref` parameter of v.W leaves it.
    [Fact]
    public void ALocalHoldingAVectorArgumentsLaneAddressBecomesThatAddress()
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Vector4]), 1);
        var instructions = new CilBuilder().Local(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.LoadFieldAddress, Lane("W"))
            .Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Single)).Op(CilOperation.Pop).Return().Build();
        var body = new CilMethodBody(method, 8, [CliValueKind.ManagedAddress], instructions)
        {
            LocalSignatureTypes = [CliTypeIdentity.ManagedByReference(Single)],
        };

        var rewritten = Forwarder().Rewrite(body, NoOthers).Body;

        Assert.Equal(CilOperation.LoadArgumentAddress, rewritten.Instructions[3].Operation);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[3].Operand);
        Assert.Equal(Lane("W"), rewritten.Instructions[4].Operand);
    }

    // ldloca 0; ldloca 2; stloc 3; stloc 1: an inlined call's spill of two `in` vectors stores the second first, and
    // the address under it is the first vector's, not a lane holder's vector.
    [Fact]
    public void TwoVectorAddressesAnInlinedCallSpillsEachGoToTheirHolder()
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        var instructions = new CilBuilder().Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadLocalAddress, 2)
            .Local(CilOperation.StoreLocal, 3).Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 1)
            .Op(CilOperation.LoadField, Lane("X")).Local(CilOperation.LoadLocal, 3).Op(CilOperation.LoadField, Lane("Y"))
            .Op(CilOperation.Add).Op(CilOperation.Pop).Return().Build();
        var body = new CilMethodBody(method, 8,
            [Vector4.StackKind, CliValueKind.ManagedAddress, Vector4.StackKind, CliValueKind.ManagedAddress], instructions)
        {
            LocalSignatureTypes =
                [Vector4, CliTypeIdentity.ManagedByReference(Vector4), Vector4, CliTypeIdentity.ManagedByReference(Vector4)],
        };

        var rewritten = Forwarder().Rewrite(body, NoOthers).Body;

        Assert.Equal(
            [CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.LoadLocalAddress,
                CilOperation.LoadField, CilOperation.LoadLocalAddress, CilOperation.LoadField, CilOperation.Add, CilOperation.Pop,
                CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[4].Operand);
        Assert.Equal(new CilOperand.Index(2), rewritten.Instructions[6].Operand);
    }

    // A field of a struct that is no vector, a lane of a vector a by-reference argument addresses (in a body that takes
    // a local's address elsewhere, so the forwarder looks at it), a lane whose vector address is pushed before a join,
    // and a holder stored with two lanes' addresses: the holder keeps its storage.
    [Theory]
    [InlineData("struct field")]
    [InlineData("argument value")]
    [InlineData("joined vector")]
    [InlineData("stored twice")]
    public void ALaneHolderTheLaneAddressCannotReplaceKeepsItsStorage(string shape)
    {
        var variable = shape == "struct field" ? Pair : Vector4;
        var body = Body(variable, code =>
        {
            _ = shape switch
            {
                "argument value" => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)
                    .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadFieldAddress, Lane("X")),
                "joined vector" => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadArgument, 1)
                    .Branch(CilOperation.BranchIfTrue, "join").Label("join").Op(CilOperation.LoadFieldAddress, Lane("X")),
                "stored twice" => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Lane("X"))
                    .Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocalAddress, 0)
                    .Op(CilOperation.LoadFieldAddress, Lane("Y")),
                _ => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Pair, "X")),
            };
            return code.Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 1)
                .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Single)).Op(CilOperation.Pop).Return();
        }, Single, [CliTypeIdentity.ManagedByReference(Vector4), Int32]);

        Assert.Same(body, Forwarder().Rewrite(body, static _ => true).Body);
    }

    // Another variable's by-reference local keeps its storage, as does one stored twice, loaded before its store,
    // pinned, or itself addressed.
    [Theory]
    [InlineData("scalar")]
    [InlineData("twice")]
    [InlineData("early")]
    [InlineData("pinned")]
    [InlineData("addressed")]
    public void ALocalTheAddressCannotReplaceKeepsItsStorage(string shape)
    {
        var body = Body(shape == "scalar" ? Int32 : Vector4, code =>
        {
            if (shape == "early")
            {
                code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop);
            }
            code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 1);
            _ = shape switch
            {
                "twice" => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 1),
                "addressed" => code.Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop),
                _ => code,
            };
            return code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return();
        });
        if (shape == "pinned")
        {
            body = body with { PinnedLocals = [1] };
        }

        Assert.Same(body, Forwarder().Rewrite(body, NoOthers).Body);
    }

    // A local a rewrite added without its signature type is not known to be a vector.
    [Fact]
    public void ALocalWithoutASignatureTypeIsNoVector()
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        var instructions = new CilBuilder().Local(CilOperation.LoadLocalAddress, 1).Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop).Return().Build();
        var body = new CilMethodBody(method, 8, [CliValueKind.ManagedAddress, CliValueKind.V128], instructions)
        {
            LocalSignatureTypes = [CliTypeIdentity.ManagedByReference(Vector4)],
        };

        Assert.Same(body, Forwarder().Rewrite(body, NoOthers).Body);
    }

    // ldarga 0 in an instance method addresses its this, which is no parameter.
    [Fact]
    public void AnInstanceMethodsThisIsNoVectorArgument()
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", false,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Vector4]), 1);
        var instructions = new CilBuilder().Local(CilOperation.LoadArgumentAddress, 0).Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop).Return().Build();
        var body = new CilMethodBody(method, 8, [CliValueKind.ManagedAddress], instructions)
        {
            LocalSignatureTypes = [CliTypeIdentity.ManagedByReference(Vector4)],
        };

        Assert.Same(body, Forwarder().Rewrite(body, NoOthers).Body);
    }

    [Fact]
    public void RejectsANullBodyAndLeavesBodiesWhenDisabled()
    {
        var body = Body(Vector4, code => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return());

        Assert.Throws<ArgumentNullException>(() => Forwarder().Rewrite(null!, NoOthers));
        Assert.Throws<ArgumentNullException>(() => Forwarder().Rewrite(body, null!));
        var disabled = Forwarder(enabled: false).Rewrite(body, static _ => true);
        Assert.Same(body, disabled.Body);
        Assert.Empty(disabled.Others);
    }

    // Another variable's holder goes when the caller accepts the variable, which it then names; a vector's goes
    // whatever the caller accepts and is not named.
    [Fact]
    public void AnotherVariablesHolderGoesWhenTheCallerAcceptsIt()
    {
        var body = Body(Int32, code => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.Pop).Return());
        var asked = new List<AddressedVariable>();

        var forwarded = Forwarder().Rewrite(body, variable =>
        {
            asked.Add(variable);
            return true;
        });

        Assert.Equal(
            [CilOperation.Nop, CilOperation.Nop, CilOperation.LoadLocalAddress, CilOperation.LoadObject, CilOperation.Pop,
                CilOperation.Return],
            forwarded.Body.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Index(0), forwarded.Body.Instructions[2].Operand);
        Assert.Equal([new AddressedVariable(false, 0)], asked);
        Assert.Equal([new AddressedVariable(false, 0)], forwarded.Others);

        var vector = Body(Vector4, code => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return());
        var vectorForwarded = Forwarder().Rewrite(vector, NoOthers);
        Assert.Equal(CilOperation.LoadLocalAddress, vectorForwarded.Body.Instructions[2].Operation);
        Assert.Empty(vectorForwarded.Others);
    }

    // An argument's holder names the argument.
    [Fact]
    public void AnotherArgumentsHolderNamesTheArgument()
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Int32]), 1);
        var instructions = new CilBuilder().Local(CilOperation.LoadArgumentAddress, 0).Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.Pop).Return().Build();
        var body = new CilMethodBody(method, 8, [CliValueKind.ManagedAddress], instructions)
        {
            LocalSignatureTypes = [CliTypeIdentity.ManagedByReference(Int32)],
        };

        var forwarded = Forwarder().Rewrite(body, static _ => true);

        Assert.Equal(CilOperation.LoadArgumentAddress, forwarded.Body.Instructions[2].Operation);
        Assert.Equal([new AddressedVariable(true, 0)], forwarded.Others);
    }

    // ldloca 0; ldc.i4 5; stloc 2; stloc 1: the inlined call's spill stores its arguments last first, so the address
    // is under the value stored before it.
    [Fact]
    public void AnAddressUnderValuesPushedAfterItIsTheHeldAddress()
    {
        var body = Scalar(code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadInt32, 5)
            .Local(CilOperation.StoreLocal, 2).Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 1)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.Pop).Return());

        var forwarded = Forwarder().Rewrite(body, static _ => true);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadInt32, CilOperation.StoreLocal, CilOperation.Nop, CilOperation.LoadLocalAddress,
                CilOperation.LoadObject, CilOperation.Pop, CilOperation.Return],
            forwarded.Body.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Index(0), forwarded.Body.Instructions[4].Operand);
        Assert.Equal([new AddressedVariable(false, 0)], forwarded.Others);
    }

    // ldloca 0; ldarg 0; brtrue two; ldc.i4 1; br join; two: ldc.i4 2; join: stloc 2; stloc 1: the address comes from
    // before the conditional's arms on every path, and the store alone takes it.
    [Fact]
    public void AnAddressPushedBeforeAJoinIsTheHeldAddress()
    {
        var body = Scalar(code => Conditional(code.Local(CilOperation.LoadLocalAddress, 0))
            .Local(CilOperation.StoreLocal, 2).Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 1)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.Pop).Return());

        var forwarded = Forwarder().Rewrite(body, static _ => true);

        Assert.Equal(CilOperation.Nop, forwarded.Body.Instructions[0].Operation);
        Assert.Equal(CilOperation.StoreLocal, forwarded.Body.Instructions[6].Operation);
        Assert.Equal(CilOperation.Nop, forwarded.Body.Instructions[7].Operation);
        Assert.Equal(CilOperation.LoadLocalAddress, forwarded.Body.Instructions[8].Operation);
        Assert.Equal([new AddressedVariable(false, 0)], forwarded.Others);
    }

    // The store takes a different address on each path into the join, or an address that is no variable's (a
    // by-reference argument's value), or the body takes no address at all: the local keeps its storage.
    [Theory]
    [InlineData("two addresses")]
    [InlineData("argument value")]
    [InlineData("no address")]
    public void AStoreOfNoOneVariablesAddressKeepsItsStorage(string shape)
    {
        var body = Scalar(code =>
        {
            _ = shape switch
            {
                "two addresses" => code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "two")
                    .Local(CilOperation.LoadLocalAddress, 0).Branch(CilOperation.Branch, "join")
                    .Label("two").Local(CilOperation.LoadLocalAddress, 2).Label("join"),
                "argument value" => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)
                    .Local(CilOperation.LoadArgument, 1),
                _ => code.Local(CilOperation.LoadArgument, 1),
            };
            return code.Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 1)
                .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.Pop).Return();
        });

        Assert.Same(body, Forwarder().Rewrite(body, static _ => true).Body);
    }

    // br after; ldloca 0; stloc 1; after: the store is never reached, so no stack tells what it takes.
    [Fact]
    public void AnUnreachedStoreKeepsItsStorage()
    {
        var body = Scalar(code => code.Branch(CilOperation.Branch, "after").Local(CilOperation.LoadLocalAddress, 0)
            .Local(CilOperation.StoreLocal, 1).Label("after").Local(CilOperation.LoadLocal, 1)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.Pop).Return());

        Assert.Same(body, Forwarder().Rewrite(body, static _ => true).Body);
    }

    private static bool NoOthers(AddressedVariable variable) => false;

    private static ByReferenceLocalForwarder Forwarder(bool enabled = true)
    {
        var program = new Program();
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        return new(graphs, stacks,
            new JoinedLocalAddressesFactory(new MethodBodyValueOriginAnalysis(graphs, stacks, new StackValueOriginAnalysis())),
            enabled);
    }

    // ldarg 0; brtrue two; ldc.i4 1; br join; two: ldc.i4 2; join:
    private static CilBuilder Conditional(CilBuilder code) =>
        code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "two").Op(CilOperation.LoadInt32, 1)
            .Branch(CilOperation.Branch, "join").Label("two").Op(CilOperation.LoadInt32, 2).Label("join");

    // A static method of (int, ref int) with an int local, a by-reference local of int and another int local.
    private static CilMethodBody Scalar(Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void),
                [Int32, CliTypeIdentity.ManagedByReference(Int32)]), 1);
        return new(method, 8, [CliValueKind.I4, CliValueKind.ManagedAddress, CliValueKind.I4], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [Int32, CliTypeIdentity.ManagedByReference(Int32), Int32],
        };
    }

    private static CilOperand.FieldInstance Lane(string name) => Field(Vector4, name);

    private static CilOperand.FieldInstance Field(CliTypeIdentity declaring, string name) =>
        new(new FieldInstanceModel(
            new FieldDefinitionModel(new(Assembly, 0x04000010 + (name[0] - 'W')), new(Assembly, 0x02000010), name, CliValueKind.F4, false)
            {
                SignatureType = Single,
            },
            declaring,
            Single));

    // A static method with a local of the variable's type and a by-reference local of it, or of the held type.
    private static CilMethodBody Body(
        CliTypeIdentity variable, Func<CilBuilder, CilBuilder> write, CliTypeIdentity? held = null,
        CliTypeIdentity[]? parameters = null)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [.. parameters ?? []]), 1);
        return new(method, 8, [variable.StackKind, CliValueKind.ManagedAddress], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [variable, CliTypeIdentity.ManagedByReference(held ?? variable)],
        };
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
