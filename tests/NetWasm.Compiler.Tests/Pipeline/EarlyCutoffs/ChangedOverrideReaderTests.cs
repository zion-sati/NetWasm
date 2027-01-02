// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ChangedOverrideReaderTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        public class Shape { public virtual int Area() => 1; public int Plain() => 2; }
        public class Item : Shape { public override int Area() => 5; }
        public class Below : Item { }
        public class Box<T> : Item { }
        public sealed class Last : Item { }
        public class Other : Shape { }
        """);

    public void Dispose() => _program.Dispose();

    // The classes below have it too. One of another branch, an array of it and a class above it have not.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnOverrideMayChangeWhatItsClassAndThoseBelowAnswer(bool isBack)
    {
        int method = Method("Item", "Area").MetadataToken;
        AssemblyInputDelta delta = isBack ? Delta() with { Returned = [method] } : Delta() with { Added = [method] };

        var changed = Read(delta);

        Assert.Equal(["Area"], changed.Names);
        Assert.Equal([Type("Item"), Type("Below"), Boxed(), Type("Last")], changed.Receivers);
    }

    [Fact]
    public void SoMayOneThatIsTaken()
    {
        var taken = new RemovedDefinition(0x06000099, "Side", Key("Shape").MetadataToken, "Shape") { IsVirtual = true };

        var changed = Read(Delta() with { Removed = [taken] });
        Assert.Equal(["Side"], changed.Names);
        Assert.Equal(6, changed.Receivers.Length);

        Assert.Same(ChangedOverrides.None, Read(Delta() with { Removed = [taken with { IsVirtual = false }] }));
        Assert.Same(ChangedOverrides.None, Read(Delta() with { Removed = [taken, new(Key("Shape").MetadataToken, "Shape", 0, "")] }));
    }

    // The objects of a class that is back were there before.
    [Fact]
    public void ANewClassHasItsOwnWayAndOneThatIsBackHasNot()
    {
        var (method, type) = (Method("Item", "Area").MetadataToken, Key("Item").MetadataToken);

        Assert.Same(ChangedOverrides.None, Read(Delta() with { Added = [type, method] }));
        Assert.Equal(["Area"], Read(Delta() with { Added = [method], Returned = [type] }).Names);
        Assert.Same(ChangedOverrides.None, Read(Delta() with { Added = [Method("Shape", "Plain").MetadataToken, 0x04000001] }));
    }

    [Theory]
    [InlineData("Text<App:Last>", true)]
    [InlineData("Text<App:Item>", false)]
    public void ASealedClassThatGenericCodeNamesIsAnObstacle(string instantiation, bool isObstacle)
    {
        string name = instantiation.Replace("App:Last", Type("Last").CanonicalName, StringComparison.Ordinal).Replace("App:Item", Type("Item").CanonicalName, StringComparison.Ordinal);

        var found = Find(Delta() with { Added = [Method("Item", "Area").MetadataToken] }, name).Holds(out _, out string? obstacle);

        Assert.Equal(isObstacle, !found);
        if (isObstacle) Assert.Equal($"generic code may call an override of the sealed {Type("Last").CanonicalName} directly", obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = Reader();
        var (program, request, kept) = (RoundFixtures.Program, RoundFixtures.Request(), RoundFixtures.Kept());

        var methods = _program.Service<IChangedVirtualMethodReader>();
        Assert.Throws<ArgumentNullException>("methods", () => new ChangedOverrideReader(null!, _program.Service<IMetadataEntityBaseTypeResolverFactory>()));
        Assert.Throws<ArgumentNullException>("bases", () => new ChangedOverrideReader(methods, null!));
        Assert.Throws<ArgumentNullException>("request", () => methods.Read(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => methods.Read(request, null!));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(null!, request, kept, _program.Services));
        Assert.Throws<ArgumentNullException>("request", () => reader.Read(program, null!, kept, _program.Services));
        Assert.Throws<ArgumentNullException>("kept", () => reader.Read(program, request, null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(program, request, kept, null!));
    }

    private ChangedOverrideReader Reader() => new(_program.Service<IChangedVirtualMethodReader>(), _program.Service<IMetadataEntityBaseTypeResolverFactory>());

    private static AssemblyInputDelta Delta() => new("App", AssemblyInputChange.Extended, []);

    private ChangedOverrides Read(AssemblyInputDelta delta)
    {
        Assert.True(Find(delta).Holds(out var changed, out string? obstacle), obstacle);
        Assert.Equal(changed.Names, _program.Service<IChangedVirtualMethodReader>().Read(Request(delta), _program.Services).Select(static method => method.Name).ToHashSet());
        return changed;
    }

    private CutoffFinding<ChangedOverrides> Find(AssemblyInputDelta delta, params string[] constructed)
    {
        CliTypeIdentity[] allocated = [Type("Shape"), Type("Item"), Type("Below"), Boxed(), Type("Last"), Type("Other"), CliTypeIdentity.SzArray(Type("Item"))];
        return Reader().Read(new EditedProgram(allocated, new Dictionary<EntityKey, string>()), Request(delta),
            RoundFixtures.Kept(EditedMethodFixtures.Program() with { ConstructedMethods = constructed.ToHashSet() }), _program.Services);
    }

    private EarlyCutoffRequest Request(AssemblyInputDelta delta)
    {
        var request = RoundFixtures.Request() with { Metadata = _program.Metadata };
        return request with { Inputs = request.Inputs with { Changes = new([delta], 0) } };
    }

    private CliTypeIdentity Boxed() => CliTypeIdentity.GenericInstantiation(Type("Box`1"), [Type("Other")]);

    private CliTypeIdentity Type(string name) => CliTypeIdentity.FromDefinition(_program.Services.Types.GetTypeDefinition(Key(name)));

    private EntityKey Key(string name) => _program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name).Key;

    private EntityKey Method(string type, string name) => _program.Metadata.Methods.Single(method => method.DeclaringType == Key(type) && method.Name == name).Key;
}
