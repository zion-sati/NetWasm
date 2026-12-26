// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

internal interface IPrintedReceiverTypeReader
{
    // The types of the objects a call prints, where each prints its type's name and they are few; empty for any other call.
    ImmutableArray<CliTypeIdentity> Read(DispatchCallSiteModel site);
}
