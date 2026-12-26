// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// Attribute queries, method lookups, and CoreLib's questions about the whole program, whose IL holds an answer that a later
// reduction may change.
internal sealed class LaterAnsweredQueryClassifier(IProgramFactQueries programFacts) : ILaterAnsweredQueryClassifier
{
    private readonly IProgramFactQueries _programFacts = programFacts ?? throw new ArgumentNullException(nameof(programFacts));

    public bool Classify(MethodInstanceModel callee)
    {
        ArgumentNullException.ThrowIfNull(callee);
        return AttributeQueryApis.IsQuery(callee) || MethodLookupApis.IsLookup(callee) || _programFacts.IsQuery(callee.Definition);
    }
}
