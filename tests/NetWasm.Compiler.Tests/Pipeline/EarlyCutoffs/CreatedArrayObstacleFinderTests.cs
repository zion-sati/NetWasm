// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using System;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class CreatedArrayObstacleFinderTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        public struct Own { public int Number; }
        public class Has<T> { }
        """);

    public void Dispose() => _program.Dispose();

    [Fact]
    public void AnArrayOfWhatAnEditedMethodNamesIsOneThatTheProgramLacks()
    {
        const string Obstacle = "Array.CreateInstance can make [App]Own[], which the program does not have";
        Assert.Equal(Obstacle, Find(new(CreateArrays: true), [], Own));
        Assert.Equal(Obstacle, Find(new(CreateArrays: true), [], Has(Own)));
        Assert.Equal(Obstacle.Replace("[],", "[,,],", StringComparison.Ordinal), Find(new(CreateRectangularArrays: true), [CliTypeIdentity.SzArray(Own)], Own));
    }

    [Fact]
    public void OneThatTheProgramHasOrMakesByNoTypeIsNone()
    {
        Assert.Null(Find(new(CreateArrays: true), [CliTypeIdentity.SzArray(Own)], Own, Has(Own)));
        Assert.Null(Find(new(), [], Own));
        // The arrays of all classes are of the shared kind.
        Assert.Null(Find(new(CreateArrays: true), [], Has(Has(Has(CliTypeIdentity.FromDefinition(Definition("Has`1")))))));
        Assert.Null(Find(new(CreateArrays: true), []));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (demands, arrays) = (new Demands(new()), new CreatedArrayContributorFactory());
        var reader = new CreatedArrayReader(demands, arrays);
        var finder = new CreatedArrayObstacleFinder(reader);
        Assert.Throws<ArgumentNullException>("demands", () => new CreatedArrayReader(null!, arrays));
        Assert.Throws<ArgumentNullException>("arrays", () => new CreatedArrayReader(demands, null!));
        Assert.Throws<ArgumentNullException>("arrays", () => new CreatedArrayObstacleFinder(null!));
        Assert.Throws<ArgumentNullException>("named", () => reader.Read(null!, RoundFixtures.Request(), _program.Services));
        Assert.Throws<ArgumentNullException>("request", () => reader.Read([], null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read([], RoundFixtures.Request(), null!));
        Assert.Throws<ArgumentNullException>("definitions", () => arrays.Create(null!));
        Assert.Throws<ArgumentNullException>("analyzed", () => finder.Find(null!, Program(), RoundFixtures.Request(), _program.Services));
        Assert.Throws<ArgumentNullException>("program", () => finder.Find(Edited(), null!, RoundFixtures.Request(), _program.Services));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(Edited(), Program(), null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Edited(), Program(), RoundFixtures.Request(), null!));
    }

    // The second of two edited methods names the types.
    private string? Find(RuntimeIntrinsicDemands demands, CliTypeIdentity[] had, params CliTypeIdentity[] named)
    {
        var (first, second) = (EditedMethodFixtures.Analysis(Method(0x06000001)), EditedMethodFixtures.Analysis(Method(0x06000002)));
        return new CreatedArrayObstacleFinder(new CreatedArrayReader(new Demands(demands), new CreatedArrayContributorFactory())).Find(
            Edited(first, second with { Instructions = second.Instructions with { RuntimeTypes = [.. named] } }),
            Program() with { RuntimeTypes = [.. had] }, RoundFixtures.Request(), _program.Services);
    }

    private CliTypeIdentity Own => CliTypeIdentity.FromDefinition(Definition("Own"));

    private CliTypeIdentity Has(CliTypeIdentity argument) => CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(Definition("Has`1")), [argument]);

    private TypeDefinitionModel Definition(string name) => _program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name);

    private sealed class Demands(RuntimeIntrinsicDemands demands) : IArrayDemandReader
    {
        public RuntimeIntrinsicDemands Read(EarlyCutoffRequest request, ProgramMetadataServices metadata) => demands;
    }
}
