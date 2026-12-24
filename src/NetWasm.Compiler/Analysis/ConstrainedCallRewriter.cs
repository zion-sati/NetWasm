// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ConstrainedCallRewriter(
    IConstrainedCallSiteReader sites,
    IConstrainedCallPlanner planner,
    IConstrainedCallBoxer boxer) : IMethodRewriteRule
{
    private readonly IConstrainedCallSiteReader _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IConstrainedCallPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IConstrainedCallBoxer _boxer = boxer ?? throw new ArgumentNullException(nameof(boxer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        var instructions = body.Instructions.ToArray();
        var changed = false;
        var boxed = new List<BoxedConstrainedCall>();
        for (var index = 1; index < instructions.Length; index++)
        {
            if (_sites.Read(body, index) is not { } site)
            {
                continue;
            }
            var edit = _planner.Plan(site);
            if (edit.DropsPrefix)
            {
                instructions[index - 1] = site.Prefix with
                {
                    Operation = CilOperation.Nop,
                    Operand = new CilOperand.None(),
                };
            }
            instructions[index] = edit.Call;
            if (edit.Boxed is { } box)
            {
                boxed.Add(box);
            }
            changed = true;
        }
        if (!changed)
        {
            return body;
        }
        var rewritten = body with { Instructions = [.. instructions] };
        return boxed.Count == 0 ? rewritten : _boxer.Box(rewritten, boxed);
    }
}
