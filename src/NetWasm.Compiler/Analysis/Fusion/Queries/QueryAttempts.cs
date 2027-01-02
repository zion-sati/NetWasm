// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// The instructions to spare are the room of all the queries but one. Attempts that were cut short say nothing of a query either.
internal sealed class QueryAttempts(IFusionAttempts attempts, IUsedInstructionReader used, int spare) : IQueryAttempts
{
    private readonly IFusionAttempts _attempts = attempts ?? throw new ArgumentNullException(nameof(attempts));
    private readonly IUsedInstructionReader _used = used ?? throw new ArgumentNullException(nameof(used));

    public bool HadRoom => _used.Most <= spare && _used.HadWalk;

    public long Walked => _used.Walked;

    public IEnumerable<CilMethodBody> Attempt(MethodInstanceModel method, CilMethodBody body) => _attempts.Attempt(method, body);
}
