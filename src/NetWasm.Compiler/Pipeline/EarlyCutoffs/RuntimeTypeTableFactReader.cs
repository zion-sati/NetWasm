// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class RuntimeTypeTableFactReader(IProgramItemHasher hasher) : IRuntimeTypeTableFactReader
{
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public RuntimeTypeTableFacts Read(IReadOnlySet<InputFingerprint> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new(Asked(nameof(ReachabilityInstructionAnalysis.RequiresTypeFacts)), Asked(nameof(ReachabilityInstructionAnalysis.RequiresTypeAttributes)),
            new(GenericArguments: Asked(nameof(ReachabilityInstructionAnalysis.RequiresGenericArguments)),
                DeclaringTypes: Asked(nameof(ReachabilityInstructionAnalysis.RequiresDeclaringTypes)),
                GenericDefinitions: Asked(nameof(ReachabilityInstructionAnalysis.RequiresGenericDefinitions)),
                ElementTypes: Asked(nameof(ReachabilityInstructionAnalysis.RequiresElementTypes)),
                Interfaces: Asked(nameof(ReachabilityInstructionAnalysis.RequiresInterfaces)),
                NullableUnderlyingTypes: Asked(nameof(ReachabilityInstructionAnalysis.RequiresNullableUnderlyingTypes))));

        bool Asked(string fact) => items.Contains(_hasher.Hash(ProgramItemKinds.Facts, fact));
    }
}
