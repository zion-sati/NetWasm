// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.LocalValues;

internal interface ILocalLoadReader
{
    // The loads of the given locals in code control reaches. Only these locals count as others of a class.
    LocalLoads Read(LocalMethod method, IReadOnlySet<int> locals);
}
