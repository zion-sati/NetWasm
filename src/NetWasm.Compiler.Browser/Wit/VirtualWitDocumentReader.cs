// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Worlds;
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Browser.Wit;

internal sealed class VirtualWitDocumentReader : IWitDocumentReader
{
    private readonly ImmutableDictionary<string, string>? _fixedDocuments;
    private readonly ImmutableDictionary<string, string>? _fixedCoreBindings;
    private readonly IBrowserCompilationRequestResolver? _requests;
    private readonly IWitDocumentJsonReader _json;
    private readonly IWitCoreBindingApplier _bindings;
    private readonly IWitWorldSelector _worldSelector;

    internal VirtualWitDocumentReader(
        ImmutableDictionary<string, string> documents,
        IWitDocumentJsonReader json,
        IWitCoreBindingApplier bindings,
        IWitWorldSelector worldSelector)
        : this(documents, ImmutableDictionary<string, string>.Empty, json, bindings, worldSelector)
    {
    }

    internal VirtualWitDocumentReader(
        ImmutableDictionary<string, string> documents,
        ImmutableDictionary<string, string> coreBindings,
        IWitDocumentJsonReader json,
        IWitCoreBindingApplier bindings,
        IWitWorldSelector worldSelector)
    {
        _fixedDocuments = documents ?? throw new ArgumentNullException(nameof(documents));
        _fixedCoreBindings = coreBindings ??
            throw new ArgumentNullException(nameof(coreBindings));
        _json = json ?? throw new ArgumentNullException(nameof(json));
        _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
        _worldSelector = worldSelector ?? throw new ArgumentNullException(nameof(worldSelector));
    }

    public VirtualWitDocumentReader(
        IBrowserCompilationRequestResolver requests,
        IWitDocumentJsonReader json,
        IWitCoreBindingApplier bindings,
        IWitWorldSelector worldSelector)
    {
        _requests = requests ?? throw new ArgumentNullException(nameof(requests));
        _json = json ?? throw new ArgumentNullException(nameof(json));
        _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
        _worldSelector = worldSelector ?? throw new ArgumentNullException(nameof(worldSelector));
    }

    public WitDocument Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var documents = _requests?.Resolve().NormalizedWitDocuments ?? _fixedDocuments!;
        return documents.TryGetValue(path, out var normalized)
            ? _json.Read(normalized)
            : throw new FileNotFoundException("A normalized virtual WIT document was not supplied.", path);
    }

    public WitDocument Read(string path, string? world)
    {
        var document = Read(path);
        var selectedWorld = _worldSelector.SelectWorld(document, world);
        var request = _requests?.Resolve();
        var inventories = request?.WitCoreBindingInventories ?? _fixedCoreBindings!;
        if (inventories.TryGetValue(path, out var inventory))
        {
            return _bindings.Apply(
                document,
                selectedWorld,
                inventory);
        }
        if (selectedWorld.Imports.Any(item => item.InterfaceId is not null) ||
            selectedWorld.Exports.Any(item => item.InterfaceId is not null))
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.ComponentContract,
                "browser compilation requires a core binding inventory for WIT interface placements"));
        }
        return document;
    }
}
