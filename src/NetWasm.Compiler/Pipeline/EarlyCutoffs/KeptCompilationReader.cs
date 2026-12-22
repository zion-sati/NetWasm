// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class KeptCompilationReader(IUnitKeptCompileLoader keptCompiles,
    ICompilationOptionsFingerprinter optionFingerprints) : IKeptCompilationReader
{
    private readonly IUnitKeptCompileLoader _keptCompiles =
        keptCompiles ?? throw new ArgumentNullException(nameof(keptCompiles));
    private readonly ICompilationOptionsFingerprinter _optionFingerprints =
        optionFingerprints ?? throw new ArgumentNullException(nameof(optionFingerprints));

    public CutoffFinding<KeptCompilation> Read(EarlyCutoffRequest request, IMethodRepository methods, IFieldRepository fields)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(fields);
        if (_keptCompiles.Load(request.Inputs.Directory) is not { } kept) return Blocked("no compile was kept");
        if (KeptCompilationFacts.Read(kept.Facts) is not { } facts) return Blocked("the last compile kept no facts");
        if (facts.Options != _optionFingerprints.Fingerprint(request.Options))
            return Blocked("the last compile ran with other options");
        return UnitPlanCodec.Decode(kept.Plans, methods, fields) is { } plans
            ? new KeptCompilation(kept, facts, plans)
            : Blocked("the last compile's plans cannot be replayed");
    }

    private static CutoffFinding<KeptCompilation> Blocked(string obstacle) => CutoffFinding<KeptCompilation>.Blocked(obstacle);
}
