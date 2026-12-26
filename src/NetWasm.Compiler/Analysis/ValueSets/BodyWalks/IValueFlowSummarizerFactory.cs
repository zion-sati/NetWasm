// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface IValueFlowSummarizerFactory
{
    // A summarizer for the bodies of a program with these dispatched sites, which follows references where asked.
    IValueFlowSummarizer Create(IFollowedTypeReader types, IMembership<string> dispatchSites, bool followsReferences);
}
