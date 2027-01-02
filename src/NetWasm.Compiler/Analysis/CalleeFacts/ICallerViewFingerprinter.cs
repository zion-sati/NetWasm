// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

internal interface ICallerViewFingerprinter
{
    // Of all that callers' code may take of the method's body: an edit that leaves it alone leaves their code alone.
    UInt128 Fingerprint(MethodInstanceModel method);
}
