// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IReferenceCallSourceReader
{
    // Where the results of the body's calls that return a reference come from in this program. known: what this gave for
    // the same body in another program, given back where it is the same.
    ReferenceCallSources Read(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites,
        ReferenceCallSources? known = null);
}
