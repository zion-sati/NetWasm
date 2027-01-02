// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedDefinitionReaderTests
{
    [Fact]
    public void EachAssemblysOfTheKindAreRead() => Assert.Equal(
        [new EntityKey(new("App"), 0x04000002), new EntityKey(new("Library"), 0x04000002)],
        new AddedDefinitionReader().Read(new([Added("App", 0x04000002, 0x06000003), Added("Library", 0x04000002), Added("Other")], 0), HandleKind.FieldDefinition));

    [Fact]
    public void NeedsTheChanges() =>
        Assert.Throws<ArgumentNullException>("changes", () => new AddedDefinitionReader().Read(null!, HandleKind.FieldDefinition));

    private static AssemblyInputDelta Added(string name, params int[] tokens) => new(name, AssemblyInputChange.Extended, []) { Added = [.. tokens] };
}
