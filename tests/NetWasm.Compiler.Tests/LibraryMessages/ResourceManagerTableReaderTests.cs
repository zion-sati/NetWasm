// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.LibraryMessages.LookupBodies;
using static NetWasm.Compiler.Tests.SwitchDecidedBodies;

namespace NetWasm.Compiler.Tests.LibraryMessages;

// Only the accessor .NET's build generates names a library's string table.
public sealed class ResourceManagerTableReaderTests
{
    [Fact]
    public void TheGeneratedAccessorNamesItsTable() => Assert.Equal(Table, Read(AccessorBody()));

    [Theory]
    [InlineData("another field stored")]
    [InlineData("a branch elsewhere")]
    [InlineData("a table of another name")]
    [InlineData("a table of another namespace")]
    [InlineData("another call for the type")]
    [InlineData("another constructor")]
    [InlineData("a constructor of two arguments")]
    [InlineData("an unresolved call")]
    [InlineData("another instruction")]
    public void AnAccessorThatDiffersNamesNone(string difference) => Assert.Null(Read(AccessorBody(instructions =>
    {
        var (index, instruction) = difference switch
        {
            "another field stored" => (8, Field(CilOperation.StoreStaticField, 2)),
            "a branch elsewhere" => (2, Branch(CilOperation.BranchIfTrue, 8)),
            "a table of another name" => (4, Token(CliTypeIdentity.Named(Library, "FxResources.Library", "Strings", false))),
            "a table of another namespace" => (4, Token(CliTypeIdentity.Named(Library, "Library", "SR", false))),
            "another call for the type" => (5, Call(Method("GetType", parameters: [StringType]))),
            "another constructor" => (6, ManagerCall(CilOperation.NewObject, "Create", 1)),
            "a constructor of two arguments" => (6, ManagerCall(CilOperation.NewObject, ".ctor", 2)),
            "an unresolved call" => (6, Instruction(CilOperation.NewObject)),
            _ => (7, Nop()),
        };
        instructions[index] = instruction;
    })));

    [Fact]
    public void AnInstanceOrUnreadableAccessorNamesNone()
    {
        Assert.Null(new ResourceManagerTableReader(new Calls(), new Bodies(AccessorBody())).Read(Method("get_ResourceManager", isStatic: false)));
        Assert.Null(Read(null));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ResourceManagerTableReader(null!, new Bodies(null)));
        Assert.Throws<ArgumentNullException>(() => new ResourceManagerTableReader(new Calls(), null!));
        Assert.Throws<ArgumentNullException>(() => new ResourceManagerTableReader(new Calls(), new Bodies(null)).Read(null!));
    }

    private static CliTypeIdentity? Read(CilMethodBody? body) =>
        new ResourceManagerTableReader(new Calls(), new Bodies(body)).Read(Method("get_ResourceManager"));
}
