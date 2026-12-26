// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

// A value type's instance method uses its receiver in place when every load of argument 0 is the address an ldfld,
// stfld or ldobj takes, or that of the ldflda of a field an initobj clears. Storing the receiver, duplicating it, taking argument 0's address or storing to argument 0
// passes it on; a field access with no entry stack (unreachable) is not counted as in place.
public sealed class InPlaceReceiverDeciderTests
{
    private static readonly InPlaceReceiverDecider Decider = new();
    private static readonly CilOperand Field = new CilOperand.Entity(new(new("fixture"), 0x04000001));
    private static readonly CilOperand Other = new CilOperand.Entity(new(new("fixture"), 0x04000002));
    private static readonly CilOperand Value = new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("i4", CliValueKind.I4));

    public static TheoryData<string, bool> Bodies() => new()
    {
        { "fields read, written and copied in place", true },
        { "no receiver load", true },
        { "field cleared", true },
        { "another address's field cleared", false },
        { "a value of another address cleared", false },
        { "field's address kept while cleared", false },
        { "receiver stored to a local", false },
        { "receiver duplicated", false },
        { "address of argument 0", false },
        { "store to argument 0", false },
    };

    [Theory]
    [MemberData(nameof(Bodies))]
    public void TellsWhetherTheReceiverStaysInPlace(string shape, bool inPlace)
    {
        var (body, stacks) = Body(shape switch
        {
            "fields read, written and copied in place" => code => code
                .Local(CilOperation.LoadArgument, 0)
                .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadField, Field)
                .Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Op(CilOperation.StoreField, Other)
                .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadObject, Value).Return(),
            "no receiver load" => code => code.Op(CilOperation.LoadInt32, 1).Return(),
            "receiver stored to a local" => code => code
                .Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 0)
                .Op(CilOperation.LoadInt32, 1).Return(),
            "receiver duplicated" => code => code
                .Local(CilOperation.LoadArgument, 0).Op(CilOperation.Duplicate).Op(CilOperation.LoadField, Field)
                .Op(CilOperation.StoreField, Other).Op(CilOperation.LoadInt32, 1).Return(),
            "address of argument 0" => code => code
                .Local(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 1).Return(),
            "store to argument 0" => code => code
                .Local(CilOperation.LoadArgument, 1).Local(CilOperation.StoreArgument, 0)
                .Op(CilOperation.LoadInt32, 1).Return(),
            // this._current = default
            "field cleared" => code => code
                .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadFieldAddress, Field)
                .Op(CilOperation.InitializeObject, Value).Op(CilOperation.LoadInt32, 1).Return(),
            // The receiver is loaded, but the field cleared is argument 1's.
            "another address's field cleared" => code => code
                .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 1).Op(CilOperation.LoadFieldAddress, Field)
                .Op(CilOperation.InitializeObject, Value).Return(),
            "a value of another address cleared" => code => code
                .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 1)
                .Op(CilOperation.InitializeObject, Value).Return(),
            "field's address kept while cleared" => code => code
                .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadFieldAddress, Field).Op(CilOperation.Duplicate)
                .Op(CilOperation.InitializeObject, Value).Return(),
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
        });

        Assert.Equal(inPlace, Decider.UsesReceiverInPlace(body, stacks));
    }

    // Unreachable code has no entry stack, so its field access is not counted as in place.
    [Fact]
    public void CountsNoAccessWithoutAnEntryStack()
    {
        var (body, stacks) = Body(code => code
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadField, Field).Return());

        Assert.True(Decider.UsesReceiverInPlace(body, stacks));
        Assert.False(Decider.UsesReceiverInPlace(body, stacks.Remove(1)));
    }

    [Fact]
    public void RejectsNulls()
    {
        var (body, stacks) = Body(static code => code.Op(CilOperation.LoadInt32, 1).Return());

        Assert.Throws<ArgumentNullException>(() => Decider.UsesReceiverInPlace(null!, stacks));
        Assert.Throws<ArgumentNullException>(() => Decider.UsesReceiverInPlace(body, null!));
    }

    // The body of an instance method `int Run(int)` of a value type, with each instruction's entry stack.
    private static (CilMethodBody Body, ImmutableDictionary<int, ImmutableArray<CliValueKind>> Stacks) Body(
        Func<CilBuilder, CilBuilder> write)
    {
        var instructions = write(new CilBuilder()).Build();
        var method = new MethodDefinitionModel(new(new("fixture"), 0x06000001), new(new("fixture"), 0x02000100), "Run", false,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4), 1);
        var body = new CilMethodBody(method, 8, [CliValueKind.ManagedAddress], instructions);
        var stacks = ImmutableDictionary.CreateBuilder<int, ImmutableArray<CliValueKind>>();
        var stack = ImmutableArray<CliValueKind>.Empty;
        foreach (var instruction in instructions)
        {
            stacks[instruction.Offset] = stack;
            stack = instruction.Operation switch
            {
                CilOperation.LoadArgument or CilOperation.LoadArgumentAddress =>
                    stack.Add(instruction.Operand is CilOperand.Index { Value: 0 } ? CliValueKind.ManagedAddress : CliValueKind.I4),
                CilOperation.LoadInt32 => stack.Add(CliValueKind.I4),
                CilOperation.Duplicate => stack.Add(stack[^1]),
                CilOperation.LoadFieldAddress => stack.SetItem(stack.Length - 1, CliValueKind.ManagedAddress),
                CilOperation.LoadField or CilOperation.LoadObject => stack.SetItem(stack.Length - 1, CliValueKind.I4),
                CilOperation.Add or CilOperation.InitializeObject => stack.RemoveAt(stack.Length - 1),
                CilOperation.StoreField => stack.RemoveRange(stack.Length - 2, 2),
                CilOperation.Pop or CilOperation.StoreLocal or CilOperation.StoreArgument or CilOperation.Return =>
                    stack.RemoveAt(stack.Length - 1),
                _ => throw new ArgumentOutOfRangeException(nameof(write), instruction.Operation, null),
            };
        }
        return (body, stacks.ToImmutable());
    }
}
