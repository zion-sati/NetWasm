// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitTypeResolverTests
{
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly CliTypeIdentity Point = CliTypeIdentity.Named(Program, "", "Point", isValueType: true);
    private static readonly CliTypeIdentity Size = CliTypeIdentity.Named(Program, "", "Size", isValueType: true);
    private static readonly EntityKey SizeField = new(Program, 0x04000001);
    private readonly UnitTypeResolver _types = new(new Fields());

    private static UnitQueryArguments Arguments(params ImmutableArray<EntityKey> definitions) => new(
        Lookups.Of(new Dictionary<string, CliTypeIdentity> { [Point.CanonicalName] = Point }),
        Lookups.Of(new Dictionary<string, FieldInstanceModel>()),
        Lookups.Of(new Dictionary<string, MethodInstanceModel>()))
    {
        Definitions = definitions,
    };

    [Fact]
    public void FindsATypeTheArgumentsName() =>
        Assert.Same(Point, _types.Resolve(Point.CanonicalName, Arguments()));

    [Fact]
    public void FindsTheTypeOfAFieldTheMethodNames()
    {
        Assert.Same(Size, _types.Resolve(Size.CanonicalName, Arguments(new EntityKey(Program, 0x06000001), SizeField)));
        Assert.Null(_types.Resolve("Program::Other", Arguments(SizeField)));
        Assert.Null(_types.Resolve(Size.CanonicalName, Arguments()));
    }

    [Fact]
    public void BuildsAnArrayFromItsElement()
    {
        Assert.Equal(CliTypeIdentity.SzArray(Point), _types.Resolve(Point.CanonicalName + "[]", Arguments()));
        Assert.Equal(CliTypeIdentity.Array(Point, 1), _types.Resolve(Point.CanonicalName + "[*]", Arguments()));
        Assert.Equal(CliTypeIdentity.Array(Point, 3), _types.Resolve(Point.CanonicalName + "[,,]", Arguments()));
        Assert.Equal(CliTypeIdentity.SzArray(CliTypeIdentity.SzArray(Point)), _types.Resolve(Point.CanonicalName + "[][]", Arguments()));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("Program::Point[")]
    [InlineData("Program::Point[x]")]
    [InlineData("Program::Missing[]")]
    public void HasNoTypeForAnotherName(string name) => Assert.Null(_types.Resolve(name, Arguments()));

    // The factory's resolver reads the fields it is given.
    [Fact]
    public void ItsFactoryGivesItTheCompilesFields()
    {
        var types = new UnitTypeResolverFactory().Create(new Fields());

        Assert.Same(Size, types.Resolve(Size.CanonicalName, Arguments(SizeField)));
        Assert.Throws<ArgumentNullException>(() => new UnitTypeResolverFactory().Create(null!));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new UnitTypeResolver(null!));
        Assert.Throws<ArgumentNullException>(() => _types.Resolve(null!, Arguments()));
        Assert.Throws<ArgumentNullException>(() => _types.Resolve("name", null!));
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            key == SizeField ? new(key, new(Program, 0x02000002), "Value", Size, false) : throw new KeyNotFoundException();
    }
}
