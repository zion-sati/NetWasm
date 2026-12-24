// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline;

// A compile's inputs with what each analyzed method contributed to the program.
internal sealed class MethodContributionAttacher : IMethodContributionAttacher
{
    public CompilationInputs Attach(CompilationInputs current, ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(program);
        var contributions = new Dictionary<string, MethodContributionRecord>(
            program.MethodContributions.Count, StringComparer.Ordinal);
        foreach (var (name, contribution) in program.MethodContributions)
        {
            contributions[name] = new(contribution.Definition.Assembly.Name,
                contribution.Definition.MetadataToken, contribution.Fingerprint)
            {
                FlowSites = contribution.FlowSites,
            };
        }
        return current with
        {
            Contributions = contributions.ToFrozenDictionary(StringComparer.Ordinal),
            Items = program.Items.ToFrozenSet(),
        };
    }
}
