// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

using static LocalValueFixtures;

public sealed class StoredLocalValueReaderTests
{
    private const int Int = 0, OtherInt = 1, UInt = 2, Byte = 3, OtherByte = 4, Object = 5, OtherObject = 6, Taken = 7;

    // What the last instruction, a store, stores.
    private static StoredLocalValue? Read(IntegerCode code)
    {
        ImmutableArray<CliTypeIdentity> types =
            [Type("i4"), Type("i4"), Type("u4"), Type("u1"), Type("u1"), Type("object", CliValueKind.ManagedReference), Type("object", CliValueKind.ManagedReference), Type("i4")];
        var body = code.Body([.. types.Select(static type => type.StackKind)]) with { LocalSignatureTypes = types };
        return Stores.Read(new(body, new HashSet<int> { Taken }, new HashSet<int> { Int, OtherInt, UInt }), body.Instructions, body.Instructions.Length - 1);
    }

    [Fact]
    public void ReadsAConstant() => Assert.Equal(new(null, 5, 1), Read(new IntegerCode().Op(CilOperation.Nop).Ld(5).Store(Int)));

    [Theory]
    [InlineData(OtherInt, Int)]
    [InlineData(OtherByte, Byte)]
    [InlineData(OtherObject, Object)]
    public void ReadsACopyOfALocalOfItsType(int source, int stored) =>
        Assert.Equal(new(source, 0, 0), Read(new IntegerCode().Load(source).Store(stored)));

    [Theory]
    [InlineData(CilOperation.Add, 5, 5)]
    [InlineData(CilOperation.Subtract, 5, -5)]
    [InlineData(CilOperation.Subtract, int.MinValue, int.MinValue)]
    public void ReadsALocalPlusAConstant(CilOperation operation, int constant, int added)
    {
        Assert.Equal(new(OtherInt, added, 0), Read(new IntegerCode().Load(OtherInt).Ld(constant).Op(operation).Store(Int)));
        Assert.Equal(new(UInt, added, 0), Read(new IntegerCode().Load(UInt).Ld(constant).Op(operation).Store(Int)));
    }

    public static TheoryData<string, IntegerCodeCase> Unread() => new()
    {
        { "copy of another type", new(static code => code.Load(UInt).Store(Int)) },
        { "constant cut off", new(static code => code.Ld(300).Store(Byte)) },
        { "sum cut off", new(static code => code.Load(OtherByte).Ld(1).Op(CilOperation.Add).Store(Byte)) },
        { "sum of a smaller local", new(static code => code.Load(Byte).Ld(1).Op(CilOperation.Add).Store(Int)) },
        { "store of a taken local", new(static code => code.Load(Int).Store(Taken)) },
        { "copy of a taken local", new(static code => code.Load(Taken).Store(Int)) },
        { "sum of a taken local", new(static code => code.Load(Taken).Ld(1).Op(CilOperation.Add).Store(Int)) },
        { "argument", new(static code => code.Arg(0).Store(Int)) },
        { "sum of an argument", new(static code => code.Arg(0).Ld(1).Op(CilOperation.Add).Store(Int)) },
        { "sum of two locals", new(static code => code.Load(Int).Load(OtherInt).Op(CilOperation.Add).Store(Int)) },
        { "another operation", new(static code => code.Load(Int).Ld(1).Op(CilOperation.BitwiseAnd).Store(Int)) },
        { "sum begun elsewhere", new(static code => code.Ld(1).Op(CilOperation.Add).Store(Int)) },
        { "value from elsewhere", new(static code => code.Store(Int)) },
        { "no store of a local", new(static code => code.Ld(1).Op(CilOperation.Return)) },
    };

    [Theory]
    [MemberData(nameof(Unread))]
    public void ReadsNothingElse(string name, IntegerCodeCase code)
    {
        Assert.NotEmpty(name);
        Assert.Null(Read(code.Write(new IntegerCode())));
    }

    [Fact]
    public void RejectsAMissingMethod() => Assert.Throws<ArgumentNullException>("method", () => Stores.Read(null!, [], 0));

    // Public for the theory's signature.
    public sealed class IntegerCodeCase
    {
        internal IntegerCodeCase(Func<IntegerCode, IntegerCode> write) => Write = write;

        internal Func<IntegerCode, IntegerCode> Write { get; }
    }
}
