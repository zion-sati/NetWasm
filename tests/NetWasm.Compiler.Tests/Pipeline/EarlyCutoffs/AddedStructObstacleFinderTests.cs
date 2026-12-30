// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedStructObstacleFinderTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        public struct Added { public int Number; }
        public struct Pair<T> { public T First; }
        public struct Had { public int Number; }
        public class Item { public int Number; }
        """);

    public void Dispose() => _program.Dispose();

    [Fact]
    public void AMethodThatCanMakeAnObjectOfAnAddedStructIsAnObstacle()
    {
        const string Obstacle = "[App]Unit::0x06000002 can make an object of Added, a struct that an edit added";
        Assert.Equal(Obstacle, Find(facts => facts with { AllocatedTypes = [Type("Had"), Type("Added")] }));
        Assert.Equal(Obstacle, Find(facts => facts with { TypeObjects = [Type("Added")] }));
        // An array's Get makes one of an element, and a generic type's code of an argument.
        Assert.Equal(Obstacle, Find(facts => facts with { AllocatedTypes = [CliTypeIdentity.SzArray(Type("Added"))] }));
        Assert.Equal(Obstacle, Find(facts => facts with { TypeObjects = [Pair(CliTypeIdentity.SzArray(Type("Added")))] }, "Added", "Item"));
        Assert.Equal(Obstacle.Replace("Added,", "Pair`1,", StringComparison.Ordinal), Find(facts => facts with { AllocatedTypes = [Pair(Type("Had"))] }));
        // Another instantiation of it may be one of the program's.
        Assert.Null(Find(facts => facts with { AllocatedTypes = [Pair(Type("Item"))] }));
    }

    [Fact]
    public void AMethodThatComparesTheFieldsOfAnAddedStructIsAnObstacle()
    {
        const string Obstacle = "[App]Unit::0x06000002 compares the fields of Added, a struct that an edit added";
        Assert.Equal(Obstacle, Find(facts => facts with { CallSites = [Call("ValueType", "GetHashCode", Type("Added"))] }));
        Assert.Equal(Obstacle, Find(facts => facts with { CallSites = [Call("ValueType", "Equals", null), Call("ValueType", "Equals", Type("Added"))] }));
        Assert.Null(Find(facts => facts with { CallSites = [Call("ValueType", "Equals", Type("Had")), Call("Object", "Equals", Type("Added"))] }));
    }

    [Fact]
    public void AStructAsAValueIsNone()
    {
        Assert.Null(Find(facts => facts with { ConstructedTypes = [Type("Added")], RuntimeTypes = [Type("Added")], Types = [Key("Added")] }));
        Assert.Null(Find(facts => facts with { AllocatedTypes = [Type("Had"), Type("Item"), CliTypeIdentity.SzArray(Type("Item"))], TypeObjects = [Type("Item")] }));
        // A program without types that edits added.
        Assert.Null(new AddedStructObstacleFinder().Find(Edited(EditedMethodFixtures.Analysis(Method(0x06000001))), Program(), _program.Services));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new AddedStructObstacleFinder();
        Assert.Throws<ArgumentNullException>("analyzed", () => finder.Find(null!, Program(), _program.Services));
        Assert.Throws<ArgumentNullException>("program", () => finder.Find(Edited(), null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Edited(), Program(), null!));
    }

    // The second of two edited methods has the facts; the edits added the classes too.
    private string? Find(Func<ReachabilityInstructionAnalysis, ReachabilityInstructionAnalysis> change, params string[] added)
    {
        var (first, second) = (EditedMethodFixtures.Analysis(Method(0x06000001)), EditedMethodFixtures.Analysis(Method(0x06000002)));
        return new AddedStructObstacleFinder().Find(Edited(first, second with { Instructions = change(second.Instructions) }),
            Program() with { AppendedTypes = [.. (added.Length == 0 ? ["Added", "Item"] : added).Select(Type), Pair(Type("Had"))] }, _program.Services);
    }

    private ManagedCallSite Call(string type, string name, CliTypeIdentity? constrained)
    {
        var declaring = _program.Metadata.Types.Single(candidate => candidate.Namespace == "System" && candidate.Name == type);
        var method = _program.Metadata.Methods.Single(candidate => candidate.DeclaringType == declaring.Key && candidate.Name == name && !candidate.IsStatic);
        var target = new MethodInstanceModel(method, CliTypeIdentity.FromDefinition(declaring), [], method.Signature);
        return new(new(new("Caller"), 4), ManagedCallOperation.Virtual, new(target.CanonicalName), target, constrained);
    }

    private CliTypeIdentity Pair(CliTypeIdentity argument) => CliTypeIdentity.GenericInstantiation(Type("Pair`1"), [argument]);

    private CliTypeIdentity Type(string name) => CliTypeIdentity.FromDefinition(_program.Services.Types.GetTypeDefinition(Key(name)));

    private EntityKey Key(string name) => _program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name).Key;
}
