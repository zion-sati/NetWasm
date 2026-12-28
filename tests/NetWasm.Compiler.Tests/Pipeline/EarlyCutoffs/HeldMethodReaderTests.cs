// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class HeldMethodReaderTests : IDisposable
{
    private readonly LoadedFields _program = new("public sealed class Box<T> { public static U Lists<U>(U value) => value; } public sealed class Given;");

    public void Dispose() => _program.Dispose();

    [Fact]
    public void AMethodIsReadAsTheEditedProgramHasIt()
    {
        var held = Held();

        Assert.True(Read(UnitMethodInstanceCodec.Encode(held)).Holds(out var read, out _));

        Assert.Equal(held.CanonicalName, read!.CanonicalName);
        Assert.Same(held.Definition, read.Definition);
    }

    [Fact]
    public void AMethodThatIsGoneIsAnObstacle()
    {
        var edited = _program.Metadata with { Assemblies = [.. _program.Metadata.Assemblies.Where(static assembly => assembly.Identity.Name != "App")] };

        Assert.False(new HeldMethodReader(new HeldDeclarationReader()).Read(UnitMethodInstanceCodec.Encode(Held()), new Gone(null), edited, _program.Services).Holds(out _, out var obstacle));
        Assert.Equal("a method that has a case for each type is gone", obstacle);
    }

    // Its type's arguments and its own.
    [Theory]
    [InlineData("Box")]
    [InlineData("Given")]
    public void ATypeThatIsGoneIsAnObstacle(string gone) => Assert.EndsWith(" is gone", Obstacle(UnitMethodInstanceCodec.Encode(Held()), gone));

    [Fact]
    public void NeedsItsInputs()
    {
        var (reader, held) = (new HeldMethodReader(new HeldDeclarationReader()), UnitMethodInstanceCodec.Encode(Held()));

        Assert.Throws<ArgumentNullException>("declarations", () => new HeldMethodReader(null!));
        Assert.Throws<ArgumentNullException>("held", () => reader.Read(null!, new Gone(null), _program.Metadata, _program.Services));
        Assert.Throws<ArgumentNullException>("removed", () => reader.Read(held, null!, _program.Metadata, _program.Services));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(held, new Gone(null), null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(held, new Gone(null), _program.Metadata, null!));
        Assert.Throws<InvalidOperationException>(() => reader.Read(held with { Encoding = [] }, new Gone(null), _program.Metadata, _program.Services));
    }

    private CutoffFinding<MethodInstanceModel> Read(UnitMethodInstance held, string? gone = null) => new HeldMethodReader(new HeldDeclarationReader()).Read(held, new Gone(gone), _program.Metadata, _program.Services);

    private string? Obstacle(UnitMethodInstance held, string? gone = null)
    {
        Assert.False(Read(held, gone).Holds(out _, out var obstacle));
        return obstacle;
    }

    // Box<Given>.Lists<Given>.
    private MethodInstanceModel Held()
    {
        var method = _program.Metadata.Methods.Single(static method => method.Key.Assembly.Name == "App" && method.Name == "Lists");
        var given = Type("Given");
        return new(method, CliTypeIdentity.GenericInstantiation(Type("Box`1"), [given]), [given], method.Signature);
    }

    private CliTypeIdentity Type(string name) => CliTypeIdentity.FromDefinition(_program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name));

    private sealed class Gone(string? name) : IRemovedTypeFinder
    {
        public CliTypeIdentity? Find(CliTypeIdentity type) => name is not null && type.ToString().Contains(name, StringComparison.Ordinal) ? type : null;
    }
}
