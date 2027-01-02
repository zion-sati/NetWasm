// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.LibraryMessages.LookupBodies;
using static NetWasm.Compiler.Tests.SwitchDecidedBodies;

namespace NetWasm.Compiler.Tests.LibraryMessages;

// Where the project does not use resource keys, .NET's lookup returns the key's text in the table its accessor names.
public sealed class ResourceTableLookupReaderTests
{
    [Fact]
    public void TheLookupReadsItsAccessorsTable()
    {
        Assert.Equal(Table, Reader().Read(LookupBody()));
        Assert.Null(Reader(usingKeys: true).Read(LookupBody()));
        Assert.Null(Reader().Read(Body(Nop())));
    }

    [Theory]
    [InlineData("another local cleared")]
    [InlineData("another local returned")]
    [InlineData("more after the lookup")]
    [InlineData("another argument")]
    [InlineData("another method")]
    [InlineData("another type's GetString")]
    [InlineData("a culture")]
    [InlineData("an unresolved read")]
    [InlineData("an unresolved accessor")]
    [InlineData("another instruction")]
    public void ALookupThatDiffersReadsNone(string difference) => Assert.Null(Reader().Read(LookupBody(instructions =>
    {
        var (index, instruction) = difference switch
        {
            "another local cleared" => (5, Local(CilOperation.StoreLocal, 1)),
            "another local returned" => (13, Local(CilOperation.LoadLocal, 1)),
            "more after the lookup" => (14, Instruction(CilOperation.Duplicate)),
            "another argument" => (7, Argument(1)),
            "another method" => (8, ManagerCall(CilOperation.CallVirtual, "GetObject", 1)),
            "another type's GetString" => (8, Calling(CilOperation.CallVirtual, "GetString", Table, StringType)),
            "a culture" => (8, ManagerCall(CilOperation.CallVirtual, "GetString", 2)),
            "an unresolved read" => (8, Instruction(CilOperation.CallVirtual)),
            "an unresolved accessor" => (6, Instruction(CilOperation.Call)),
            _ => (4, Load(0)),
        };
        instructions[index] = instruction;
    })));

    // A finally runs whatever GetString returns, so a body with one does more than look a text up.
    [Fact]
    public void ALookupWithAFinallyReadsNone() => Assert.Null(Reader().Read(LookupBody() with
    {
        ExceptionRegions = [new(CilExceptionRegionKind.Finally, 6, 5, 11, 2, null, null)],
    }));

    [Fact]
    public void RejectsMissingInputs()
    {
        var entries = SwitchDecidedEntryFinderTests.Finder(false);
        Assert.Throws<ArgumentNullException>(() => new ResourceTableLookupReader(null!, new Calls(), new Accessors()));
        Assert.Throws<ArgumentNullException>(() => new ResourceTableLookupReader(entries, null!, new Accessors()));
        Assert.Throws<ArgumentNullException>(() => new ResourceTableLookupReader(entries, new Calls(), null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!));
    }

    private static ResourceTableLookupReader Reader(bool usingKeys = false) =>
        new(SwitchDecidedEntryFinderTests.Finder(usingKeys), new Calls(), new Accessors());

    private sealed class Accessors : IResourceManagerTableReader
    {
        public CliTypeIdentity? Read(MethodInstanceModel accessor) => accessor.Definition.Name == "get_ResourceManager" ? Table : null;
    }
}
