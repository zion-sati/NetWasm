// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptProgramOpener(
    IUnitKeptProgramLoader loader,
    IKeptMethodAnalyzerFactory analyzers,
    IKeptProgramReaderFactory readers,
    IKeptProgramDeserializerFactory programs,
    IKeptIdentityReader identities) : IKeptProgramOpener
{
    private readonly IUnitKeptProgramLoader _loader = loader ?? throw new ArgumentNullException(nameof(loader));
    private readonly IKeptMethodAnalyzerFactory _analyzers = analyzers ?? throw new ArgumentNullException(nameof(analyzers));
    private readonly IKeptProgramReaderFactory _readers = readers ?? throw new ArgumentNullException(nameof(readers));
    private readonly IKeptProgramDeserializerFactory _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    private readonly IKeptIdentityReader _identities = identities ?? throw new ArgumentNullException(nameof(identities));

    public ReachableProgram? Open(EarlyCutoffRequest request, KeptCompilation kept, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        var pieces = _loader.Load(request.Inputs.Directory, kept.Compile.Analyzed);
        if (pieces.All(static piece => piece.IsEmpty)) return null;
        var reader = _readers.Create(pieces, metadata);
        var callSites = new ConcurrentDictionary<ManagedCallSiteKey, ManagedCallSite>();
        var program = _programs.Create(_analyzers.Create(request, callSites), metadata.Methods).Deserialize(reader);
        return program with { KeptIdentities = _identities.Read(reader), KeptUnits = kept.Compile.Units, ManagedCallSites = callSites, ModuleImports = new(kept.Facts.InteropManifest.ModuleImports, kept.Facts.ModuleNamingMethods) };
    }
}
