// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Tasks.ComponentModel;

internal sealed class ComponentBuildSessionFactory(
    Func<ExternalToolCommand, BinaryenToolRunnerConfiguration, ILoggerProvider, bool,
        IComponentBuildSession> create) : IComponentBuildSessionFactory
{
    private readonly Func<ExternalToolCommand, BinaryenToolRunnerConfiguration, ILoggerProvider, bool,
        IComponentBuildSession> _create =
        create ?? throw new ArgumentNullException(nameof(create));

    public IComponentBuildSession Create(
        ExternalToolCommand wasmToolsCommand,
        BinaryenToolRunnerConfiguration binaryenConfiguration,
        ILoggerProvider progress,
        bool barebones)
    {
        ArgumentNullException.ThrowIfNull(wasmToolsCommand);
        ArgumentNullException.ThrowIfNull(binaryenConfiguration);
        ArgumentNullException.ThrowIfNull(progress);
        return _create(wasmToolsCommand, binaryenConfiguration, progress, barebones);
    }
}

internal sealed class ComponentBuildSession(
    ServiceProvider services,
    IComponentBuilder components) : IComponentBuildSession
{
    private readonly IComponentBuilder _components = components ??
        throw new ArgumentNullException(nameof(components));

    public ComponentManifest Build(ComponentBuildRequest request) =>
        _components.Build(request);

    public void Dispose() => services.Dispose();
}
