// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class DescriptorNameWriterTests
{
    private readonly DescriptorShapes.Fields _fields = new();
    private readonly ManagedStaticDataBuildState _state = new();

    [Fact]
    public void ANameNothingAsksForIsNotWritten()
    {
        Write(DescriptorShapes.Program());

        Assert.Empty(_fields.Written);
    }

    [Fact]
    public void ANameIsItsStringsAddress()
    {
        _state.Strings.Add("Run", new StringLayout(128, 3, 12));

        Write(Named());

        Assert.Equal([("MetadataName", DescriptorValue.Address(128))], _fields.Written);
    }

    [Fact]
    public void ANameWithoutStorageFails() =>
        Assert.Equal("member name 'Run' was not assigned static storage", DescriptorShapes.Fails(() => Write(Named())));

    private static ReachableProgram Named() => DescriptorShapes.Program() with
    {
        NamedMemberDescriptors = ImmutableHashSet.Create(StringComparer.Ordinal, "identity"),
    };

    private void Write(ReachableProgram program) =>
        new DescriptorNameWriter(_fields, program, _state).Write([], DescriptorShapes.DescriptorType, "identity", "Run");
}
