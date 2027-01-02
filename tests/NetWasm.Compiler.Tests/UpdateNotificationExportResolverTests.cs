// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.EntryPoints;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests;

public sealed class UpdateNotificationExportResolverTests
{
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");
    private static readonly EntityKey Notification = new(CoreLib, 0x02000010), Other = new(CoreLib, 0x02000011);
    private static readonly MethodDefinitionModel NotifyAll = Method(0x06000100, Notification, "NotifyAll");
    private static readonly MetadataCompilationSnapshot Snapshot = new([], new("App"),
        [new(Other, "System", "Other", false, [], []), new(Notification, "System.Reflection.Metadata", "MetadataUpdateNotification", false, [], [NotifyAll.Key])],
        [Method(0x06000101, Other, "NotifyAll"), Method(0x06000102, Notification, "Notify"), NotifyAll], []);
    private static readonly CompilerOptions HotReload = EmissionFixtures.Options with { HotReloadAssemblies = ["App"] };
    private static readonly IMethodFinder Methods = EmissionFixtures.Fake<IMethodFinder>(static (_, _) => null);

    [Fact]
    public void AHotReloadBuildWithHandlersExportsTheirCall()
    {
        var export = Assert.Single(Resolver(NotifyAll).Resolve(Snapshot, Methods, HotReload));

        Assert.Equal(new("netwasm.hotreload.updated", NotifyAll.Key), export.Export);
        Assert.Null(export.DuplicateMethod);
    }

    [Fact]
    public void NoOtherBuildDoes()
    {
        Assert.Empty(Resolver().Resolve(Snapshot, Methods, HotReload));
        Assert.Empty(Resolver(NotifyAll).Resolve(Snapshot, Methods, EmissionFixtures.Options));
    }

    [Fact]
    public void NeedsItsCollaboratorAndInputs()
    {
        Assert.Throws<ArgumentNullException>("handlers", () => new UpdateNotificationExportResolver(null!));
        Assert.Throws<ArgumentNullException>("metadata", () => Resolver().Resolve(null!, Methods, HotReload));
        Assert.Throws<ArgumentNullException>("methods", () => Resolver().Resolve(Snapshot, null!, HotReload));
        Assert.Throws<ArgumentNullException>("options", () => Resolver().Resolve(Snapshot, Methods, null!));
    }

    private static UpdateNotificationExportResolver Resolver(params ImmutableArray<MethodDefinitionModel> handlers) =>
        new(EmissionFixtures.Fake<IMetadataUpdateHandlerFinder>((_, _) => handlers));

    private static MethodDefinitionModel Method(int token, EntityKey type, string name) =>
        new(new(CoreLib, token), type, name, true, MethodSignatureModel.Create(CliValueKind.Void), 0);
}
