// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class BoxPresenceReaderTests
{
    private static readonly CliTypeIdentity Integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    [Fact]
    public void ABoxOfAValueIsAnObject() =>
        Assert.IsType<BoxPresence.Always>(Read(Load(), Box(Integer)));

    [Fact]
    public void TheTypeOfAReferenceOrAnOpenBoxDoesNotTell()
    {
        Assert.Null(Read(Load(), Box(Owner)));
        Assert.Null(Read(Load(), Box(CliTypeIdentity.GenericParameter(true, 0))));
        Assert.Null(Read(Load(), Box(Nullable(CliTypeIdentity.GenericParameter(true, 0)))));
        Assert.Null(Read(Load(), Instruction(1, CilOperation.UnboxAny, new CilOperand.TypeIdentity(Integer))));
    }

    [Fact]
    public void ANullablesFieldTellsWhetherItsBoxIsAnObject()
    {
        var presence = Assert.IsType<BoxPresence.WhenSet>(Read(Load(), Box(Nullable(Integer))));

        Assert.Equal(new FieldInstanceModel(HasValue, Nullable(Integer), HasValue.SignatureType), presence.HasValue);
        Assert.IsType<BoxPresence.WhenSet>(Read(Box(Nullable(Integer))));
    }

    [Fact]
    public void ANullableJustMadeFromAValueBoxesToAnObject() =>
        Assert.IsType<BoxPresence.Always>(Read(
            Load(), Instruction(1, CilOperation.NewObject, new CilOperand.MethodInstance(Method())), Box(Nullable(Integer))));

    [Fact]
    public void ADefaultNullableBoxesToNull() =>
        Assert.IsType<BoxPresence.Never>(Read(Default(cleared: 0, read: 0)));

    [Theory]
    // Another local is read, the local is not cleared just before, or something else is loaded.
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ANullableThatMayHaveBeenSetIsReadFromItsField(int shape)
    {
        var operations = Default(cleared: 0, read: shape == 0 ? 1 : 0);
        operations = shape switch
        {
            1 => operations.SetItem(1, operations[1] with { Operation = CilOperation.StoreObject }),
            2 => operations.SetItem(0, operations[0] with { Operation = CilOperation.LoadArgumentAddress }),
            3 => operations.SetItem(2, operations[2] with { Operation = CilOperation.LoadArgument }),
            4 => operations.RemoveAt(0),
            _ => operations,
        };

        Assert.IsType<BoxPresence.WhenSet>(Read([.. operations]));
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        var facts = new MethodFacts();
        Assert.Throws<ArgumentNullException>(() => new BoxPresenceReader(null!, facts, facts));
        Assert.Throws<ArgumentNullException>(() => new BoxPresenceReader(new NullableTypeResolver(), null!, facts));
        Assert.Throws<ArgumentNullException>(() => new BoxPresenceReader(new NullableTypeResolver(), facts, null!));
    }

    private static ImmutableArray<CilInstruction> Default(int cleared, int read) =>
    [
        Instruction(0, CilOperation.LoadLocalAddress, new CilOperand.Index(cleared)),
        Instruction(1, CilOperation.InitializeObject, new CilOperand.TypeIdentity(Nullable(Integer))),
        Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(read)),
        Box(Nullable(Integer)),
    ];

    private static CilInstruction Load() => Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0));

    private static CilInstruction Box(CliTypeIdentity type) => Instruction(9, CilOperation.Box, new CilOperand.TypeIdentity(type));

    // The presence of the last operation's box.
    private static BoxPresence? Read(params ImmutableArray<CilInstruction> operations) =>
        Presences().Read(operations, operations.Length - 1);
}
