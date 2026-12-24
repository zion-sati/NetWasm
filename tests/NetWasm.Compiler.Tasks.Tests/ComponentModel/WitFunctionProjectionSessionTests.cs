// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Tasks.ComponentModel;

namespace NetWasm.Compiler.Tasks.Tests.ComponentModel;

public sealed class WitFunctionProjectionSessionTests
{
    private static readonly WitWorldSelector Worlds = new(new WitWorldSpecifierFormatter());
    private readonly Documents _documents = new();
    private readonly Projector _projector = new();

    // Without a document of its own, the application's world is one of the packaged document's.
    [Theory]
    [InlineData(null)]
    [InlineData("application")]
    public void AnApplicationWithoutADocumentIsProjectedFromThePackagedOne(string? application)
    {
        using var session = Session();

        Assert.Same(_projector.Projection, session.Project("packaged.wit", "main", null, application, "ignored"));

        Assert.Equal(["packaged.wit"], _documents.Paths);
        Assert.Equal(["packaged.wit main" + (application is null ? "" : " application")], _projector.Asked);
    }

    [Fact]
    public void AnApplicationsOwnDocumentGivesItsWorldAndItsWorkers()
    {
        using var session = Session();

        Assert.Same(_projector.Projection, session.Project("packaged.wit", "main", "own.wit", "application", "worker"));

        Assert.Equal(["packaged.wit", "own.wit"], _documents.Paths);
        Assert.Equal(["packaged.wit main, own.wit application worker"], _projector.Asked);
    }

    [Fact]
    public void ItsServicesEndWithIt()
    {
        var services = new ServiceCollection().BuildServiceProvider();

        new WitFunctionProjectionSession(services, _documents, _projector, Worlds).Dispose();

        Assert.Throws<ObjectDisposedException>(() => services.GetService<IWitDocumentReader>());
    }

    [Fact]
    public void NeedsEveryCollaboratorAndAPath()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        using var session = Session();

        Assert.Throws<ArgumentNullException>(() => new WitFunctionProjectionSession(null!, _documents, _projector, Worlds));
        Assert.Throws<ArgumentNullException>(() => new WitFunctionProjectionSession(services, null!, _projector, Worlds));
        Assert.Throws<ArgumentNullException>(() => new WitFunctionProjectionSession(services, _documents, null!, Worlds));
        Assert.Throws<ArgumentNullException>(() => new WitFunctionProjectionSession(services, _documents, _projector, null!));
        Assert.Throws<ArgumentNullException>(() => new WitFunctionProjectionSessionFactory(null!));
        Assert.Throws<ArgumentException>(() => session.Project(" ", null, null, null, null));
    }

    private WitFunctionProjectionSession Session() =>
        new(new ServiceCollection().BuildServiceProvider(), _documents, _projector, Worlds);

    // Every document has the same three worlds; its text is its path.
    private sealed class Documents : IWitDocumentReader
    {
        public List<string> Paths { get; } = [];

        public WitDocument Read(string witPath)
        {
            Paths.Add(witPath);
            return new([], [], [World(0, "main"), World(1, "application"), World(2, "worker")], [], witPath);
        }

        private static WitWorld World(int id, string name) => new(id, name, "test:worlds", [], []);
    }

    private sealed class Projector : IWitWorldFunctionProjector
    {
        public WitWorldFunctionProjection Projection { get; } = new([], [], [], null!);
        public List<string> Asked { get; } = [];

        public WitWorldFunctionProjection Project(WitDocument document, WitWorld world, WitWorld? applicationWorld = null)
        {
            Asked.Add($"{document.NormalizedJson} {world.Name}" + (applicationWorld is null ? "" : " " + applicationWorld.Name));
            return Projection;
        }

        public WitWorldFunctionProjection Project(WitDocument document, WitWorld world, WitDocument applicationDocument,
            WitWorld applicationWorld, WitWorld sourceWorkerWorld)
        {
            Asked.Add($"{document.NormalizedJson} {world.Name}, " +
                $"{applicationDocument.NormalizedJson} {applicationWorld.Name} {sourceWorkerWorld.Name}");
            return Projection;
        }
    }
}
