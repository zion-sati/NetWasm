// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class DeclaredPropertyReaderTests
{
    private readonly LookupWorld _world = new();
    private readonly CliTypeIdentity _box;

    public DeclaredPropertyReaderTests() => _box = _world.Type("Box");

    [Fact]
    public void ReadsAPropertyOnceByItsFirstAccessor()
    {
        var setter = _world.Method(_box, "set_Value", [LookupWorld.Int]);
        var getter = _world.Method(_box, "get_Value", []);
        _world.Property("Value", LookupWorld.Int, [LookupWorld.Text], getter, setter);

        var member = Assert.Single(Read(LookupFlags.Default));

        Assert.Equal((getter.Key, true, false, LookupWorld.Int),
            (member.Method!.Definition.Key, member.IsProperty, member.OwnTypeOnly, member.MemberType));
        Assert.Equal([LookupWorld.Text], member.Index);
    }

    [Fact]
    public void AWriteOnlyPropertyIsReadByItsSetter()
    {
        var setter = _world.Method(_box, "set_Value", [LookupWorld.Int]);
        _world.Property("Value", LookupWorld.Int, [], null, setter);

        Assert.Equal(setter.Key, Assert.Single(Read(LookupFlags.Default)).Method!.Definition.Key);
    }

    // A method named as an accessor, and an accessor of a property renamed in the metadata.
    [Fact]
    public void OnlyTheAccessorsOfThePropertyCount()
    {
        _world.Method(_box, "get_Value", [LookupWorld.Int]);
        _world.Method(_box, "Value", []);
        _world.Property("Other", LookupWorld.Int, [], _world.Method(_box, "get_Value", []), null);

        Assert.Empty(Read(LookupFlags.Default));
    }

    [Fact]
    public void APropertyIsPublicWhenAnAccessorIs()
    {
        _world.Property("Value", LookupWorld.Int, [], _world.Method(_box, "get_Value", []),
            _world.Method(_box, "set_Value", [LookupWorld.Int], isPublic: false, isPrivate: true));

        Assert.False(Assert.Single(Read(LookupFlags.Instance | LookupFlags.Public)).OwnTypeOnly);
        Assert.Empty(Read(LookupFlags.Instance | LookupFlags.NonPublic));
        Assert.Empty(Read(LookupFlags.Static | LookupFlags.Public));
    }

    [Fact]
    public void AStaticOrPrivatePropertyIsItsOwnTypesOnly()
    {
        _world.Property("Value", LookupWorld.Int, [], _world.Method(_box, "get_Value", [], isStatic: true), null);
        Assert.True(Assert.Single(Read(LookupFlags.Static | LookupFlags.Public)).OwnTypeOnly);

        _world.Property("Value", LookupWorld.Int, [], _world.Method(_box, "get_Value", [], isPublic: false, isPrivate: true), null);
        Assert.True(Assert.Single(Read(LookupFlags.Instance | LookupFlags.NonPublic)).OwnTypeOnly);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, Lookups.Of(MemberLookupKind.Property, "Value", 0)));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(_box, null!));
    }

    private ImmutableArray<LookupMember> Read(int flags) => Reader().Read(_box, Lookups.Of(MemberLookupKind.Property, "Value", flags));

    private DeclaredPropertyReader Reader() => new(_world, _world, new DeclaredMethodResolver(_world, _world), _world);
}
