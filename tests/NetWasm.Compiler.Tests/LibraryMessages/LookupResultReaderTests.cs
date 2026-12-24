// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.LibraryMessages.LookupBodies;
using static NetWasm.Compiler.Tests.SwitchDecidedBodies;

namespace NetWasm.Compiler.Tests.LibraryMessages;

// A lookup of a key returns the key, or the key's text in its library's table, or something not known.
public sealed class LookupResultReaderTests
{
    [Fact]
    public void ALookupReturnsItsKeyOrTheKeysText()
    {
        Assert.Equal("Arg_Key", Reader(returnsKey: true).Read(Lookup(), "Arg_Key"));
        Assert.Equal("A text.", Reader(table: Table).Read(Lookup(), "Arg_Key"));
        Assert.Null(Reader(table: Table).Read(Lookup(), "Arg_Missing"));
        Assert.Null(Reader().Read(Lookup(), "Arg_Key"));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new LookupResultReader(null!, new Strings()));
        Assert.Throws<ArgumentNullException>(() => new LookupResultReader(new Kinds(default), null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, "Arg_Key"));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(Lookup(), null!));
    }

    private static LookupResultReader Reader(bool returnsKey = false, CliTypeIdentity? table = null) => new(new Kinds(new(returnsKey, table)), new Strings());

    private sealed class Kinds(LookupKind kind) : ILookupKindReader
    {
        public LookupKind Read(MethodInstanceModel lookup) => kind;
    }

    private sealed class Strings : ILibraryStringTable
    {
        public string? Find(CliTypeIdentity table, string key) => table == Table && key == "Arg_Key" ? "A text." : null;
    }
}
