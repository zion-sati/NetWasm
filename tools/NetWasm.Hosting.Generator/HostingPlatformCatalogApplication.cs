// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Hosting.Generator.WasiTypes;

namespace NetWasm.Hosting.Generator;

internal interface IHostingPlatformCatalogApplication
{
    int Run(string[] arguments, TextWriter standardOutput, TextWriter standardError);
}

internal sealed class HostingPlatformCatalogApplication(
    ITextFileReader files,
    IWitDocumentJsonReader documents,
    IWitInterfaceCatalogBuilder catalogs,
    IHostingPlatformCatalogProjector projector,
    IHostingPlatformCatalogJavaScriptWriter writer,
    IWasiTypesWriter types,
    ITextFileWriter outputs,
    IWitWorldSelector worldSelector) :
    IHostingPlatformCatalogApplication
{
    private const string PlatformWorld = "netwasm:hosting-platform@1.0.0/wasi";
    private readonly ITextFileReader _files = files ??
        throw new ArgumentNullException(nameof(files));
    private readonly IWitDocumentJsonReader _documents = documents ??
        throw new ArgumentNullException(nameof(documents));
    private readonly IWitInterfaceCatalogBuilder _catalogs = catalogs ??
        throw new ArgumentNullException(nameof(catalogs));
    private readonly IHostingPlatformCatalogProjector _projector = projector ??
        throw new ArgumentNullException(nameof(projector));
    private readonly IHostingPlatformCatalogJavaScriptWriter _writer = writer ??
        throw new ArgumentNullException(nameof(writer));
    private readonly IWasiTypesWriter _types = types ??
        throw new ArgumentNullException(nameof(types));
    private readonly ITextFileWriter _outputs = outputs ??
        throw new ArgumentNullException(nameof(outputs));
    private readonly IWitWorldSelector _worldSelector = worldSelector ??
        throw new ArgumentNullException(nameof(worldSelector));

    public int Run(string[] arguments, TextWriter standardOutput, TextWriter standardError)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(standardOutput);
        ArgumentNullException.ThrowIfNull(standardError);
        if (arguments.Length != 3 || arguments.Any(string.IsNullOrWhiteSpace))
        {
            standardError.WriteLine(
                "usage: NetWasm.Hosting.Generator <normalized-wit-json> <output-esm> <output-types>");
            return 2;
        }

        try
        {
            var document = _documents.Read(_files.Read(arguments[0]));
            var world = _worldSelector.SelectWorld(document, PlatformWorld);
            var catalog = _catalogs.Build(document, world);
            var projected = _projector.Project(catalog);
            _outputs.Write(arguments[1], _writer.Write(projected));
            _outputs.Write(arguments[2], _types.Write(document));
            standardOutput.WriteLine(
                $"Generated {projected.Providers.Length} platform providers from " +
                $"{catalog.Interfaces.Length} imported interfaces for {catalog.World}.");
            return 0;
        }
        catch (Exception exception) when (exception is ArgumentException
                                          or IOException
                                          or UnauthorizedAccessException
                                          or Compiler.Core.CompilerException)
        {
            standardError.WriteLine(exception.Message);
            return 1;
        }
    }
}
