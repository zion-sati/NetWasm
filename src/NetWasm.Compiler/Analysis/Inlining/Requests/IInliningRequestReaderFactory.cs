// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Inlining.Requests;

internal interface IInliningRequestReaderFactory
{
    // The reader of one method's calls, in a round that comes from inlined callees (nested) or takes only small ones.
    IInliningRequestReader Create(InliningCaller caller, bool nested, bool smallOnly, IReadOnlySet<int> planned);
}
