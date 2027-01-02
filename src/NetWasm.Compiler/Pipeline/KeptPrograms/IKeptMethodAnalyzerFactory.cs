// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal interface IKeptMethodAnalyzerFactory
{
    // It adds the calls of each body it reads to the call sites, which hold no other: a method whose code is kept needs none.
    IKeptMethodAnalyzer Create(EarlyCutoffRequest request, ConcurrentDictionary<ManagedCallSiteKey, ManagedCallSite> callSites);
}
