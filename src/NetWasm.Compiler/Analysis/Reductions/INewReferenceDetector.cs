// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reductions;

internal interface INewReferenceDetector
{
    // Whether the changed body refers to something its original did not, or refers to it more often.
    bool Detect(CilMethodBody original, CilMethodBody changed, IReadOnlySet<CliTypeIdentity> allocatedTypes);
}
