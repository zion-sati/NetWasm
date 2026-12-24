// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// A struct constructed and stored whole through a local's address taken before its constructor's arguments is stored to
// the local instead.
public sealed class ConstructedLocalStoreFolderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixture", "Pair", isValueType: true);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "Fixture", "Other", isValueType: true);
    private static readonly CliTypeIdentity Node = CliTypeIdentity.Named(Assembly, "Fixture", "Node", isValueType: false);

    [Fact]
    public void RejectsAMissingBodyOrStacks()
    {
        var body = Body(Code());
        Assert.Throws<ArgumentNullException>(() => new ConstructedLocalStoreFolder().Fold(null!, Stacks()));
        Assert.Throws<ArgumentNullException>(() => new ConstructedLocalStoreFolder().Fold(body, null!));
    }

    [Fact]
    public void AConstructedStoreThroughALocalsAddressIsAStoreToTheLocal()
    {
        var body = Body(Code());

        var folded = new ConstructedLocalStoreFolder().Fold(body, Stacks());

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadInt32, CilOperation.NewObject, CilOperation.StoreLocal, CilOperation.Return],
            folded.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Index(0), folded.Instructions[3].Operand);
        Assert.Equal(body.Instructions.Select(static instruction => instruction.Offset), folded.Instructions.Select(static instruction => instruction.Offset));
    }

    [Theory]
    [InlineData("a store of a reference")]
    [InlineData("a value that is not constructed there")]
    [InlineData("a constructor of another type")]
    [InlineData("a store with no known stack")]
    [InlineData("a stack that holds one value")]
    [InlineData("an address that is not a local's")]
    [InlineData("a local outside the signature")]
    [InlineData("a local of another type")]
    public void AnyOtherStoreStays(string shape)
    {
        var code = Code();
        var stacks = Stacks();
        switch (shape)
        {
            case "a store of a reference": code[3] = I(3, CilOperation.StoreObject, new CilOperand.TypeIdentity(Node)); break;
            case "a value that is not constructed there": code[2] = I(2, CilOperation.Call, code[2].Operand); break;
            case "a constructor of another type": code[2] = Construct(Other); break;
            case "a store with no known stack": stacks.Remove(3); break;
            case "a stack that holds one value": stacks[3] = [CliValueKind.ValueType]; break;
            case "an address that is not a local's": code[0] = I(0, CilOperation.LoadArgument, new CilOperand.Index(0)); break;
            case "a local outside the signature": code[0] = I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(2)); break;
            default: code[0] = I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(1)); break;
        }
        var body = Body(code);

        Assert.Same(body, new ConstructedLocalStoreFolder().Fold(body, stacks));
    }

    // ldloca; ldc.i4 7; newobj Pair(int); stobj Pair; ret
    private static CilInstruction[] Code() =>
    [
        I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
        Construct(Pair), I(3, CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair)), I(4, CilOperation.Return),
    ];

    private static Dictionary<int, ImmutableArray<CliValueKind>> Stacks() => new()
    {
        [0] = [],
        [1] = [CliValueKind.ManagedAddress],
        [2] = [CliValueKind.ManagedAddress, CliValueKind.I4],
        [3] = [CliValueKind.ManagedAddress, CliValueKind.ValueType],
        [4] = [],
    };

    private static CilInstruction Construct(CliTypeIdentity type)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), ".ctor", false, signature, 1);
        return I(2, CilOperation.NewObject, new CilOperand.MethodInstance(new(definition, type, [], signature)));
    }

    private static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    private static CilMethodBody Body(CilInstruction[] code)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "M", true,
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedAddress), 1);
        return new(method, 3, [CliValueKind.ValueType, CliValueKind.ValueType], [.. code]) { LocalSignatureTypes = [Pair, Other] };
    }
}
