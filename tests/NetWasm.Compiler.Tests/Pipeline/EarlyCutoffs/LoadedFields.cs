// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// The fields and methods of a compiled assembly "App", by their names.
internal sealed class LoadedFields : IDisposable
{
    private readonly TestAssets _assets = TestAssets.Create();
    private readonly ServiceProvider _services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
    private readonly IMetadataCompilationLease _lease;

    public LoadedFields(string source)
    {
        _lease = _services.GetRequiredService<IMetadataCompilationLoader>().Load(_assets.CompileUnsafeSource("App", source), [_assets.CoreLib]);
        Services = _services.GetRequiredService<IProgramMetadataServicesFactory>().Create(_lease.Snapshot, false);
    }

    public MetadataCompilationSnapshot Metadata => _lease.Snapshot;

    public ProgramMetadataServices Services { get; }

    public IEnumerable<FieldDefinitionModel> Fields => Metadata.Assemblies.Single(static assembly => assembly.Identity.Name == "App").Fields.Values;

    public FieldDefinitionModel Field(string name) => Fields.Single(field => field.Name == name);

    public MethodDefinitionModel StaticConstructor(string type) => Metadata.Methods.Single(method =>
        method.Name == ".cctor" && method.Key.Assembly.Name == "App" && Services.Types.GetTypeDefinition(method.DeclaringType).Name == type);

    public CilMethodBody Body(MethodDefinitionModel method) =>
        _services.GetRequiredService<IMethodBodyReaderFactory>().Create(Metadata).ReadMethodBody(method);

    public IInitialValueCodeReaderFactory CodeReaders => _services.GetRequiredService<IInitialValueCodeReaderFactory>();

    // The program after an edit that took these types away.
    public MetadataCompilationSnapshot Without(params string[] types)
    {
        var app = Metadata.Assemblies.Single(static assembly => assembly.Identity.Name == "App");
        return Metadata with { Remaining = new(Metadata, [(app, [.. types.Select(name => app.Types.Values.Single(type => type.Name == name).Key.MetadataToken)])]) };
    }

    // One of the compiler's own services.
    public T Service<T>() where T : notnull => _services.GetRequiredService<T>();

    public void Dispose()
    {
        _lease.Dispose();
        _services.Dispose();
        _assets.Dispose();
    }
}
