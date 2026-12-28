// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class TypeCaseReader(IEnumerable<ITypeCaseFinder> finders) : ITypeCaseReader
{
    private readonly ITypeCaseFinder[] _finders = [.. finders ?? throw new ArgumentNullException(nameof(finders))];

    public ImmutableArray<UnitTypeCases> Read(IEnumerable<ManagedMethodBody> methods, IReadOnlyDictionary<string, DispatchCallSiteModel> sites, IRuntimeIntrinsicRegistry intrinsics)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(intrinsics);
        ManagedMethodBody[] read = [.. methods];
        return
        [
            // Each finder reads the whole program, so they do it side by side.
            .. OrderedParallel.MapEach(_finders.Length, finder => _finders[finder].Find(read, sites, intrinsics).ToArray()).SelectMany(static found => found)
                .GroupBy(static found => (found.Reason, Declaration: found.Declaration?.CanonicalName))
                .OrderBy(static cases => cases.Key.Reason).ThenBy(static cases => cases.Key.Declaration, StringComparer.Ordinal)
                .Select(static cases => new UnitTypeCases(cases.Key.Reason, cases.First().Declaration is { } declaration ? UnitDeclarationCodec.Of(declaration) : null,
                    [.. cases.Select(static found => found.Method).OfType<MethodInstanceModel>().DistinctBy(static method => method.CanonicalName)
                        .OrderBy(static method => method.CanonicalName, StringComparer.Ordinal)
                        .Select(static method => method.IsConstructed ? UnitMethodInstanceCodec.Encode(method) : new UnitMethodInstance(method.Definition.Key, []))])),
        ];
    }
}
