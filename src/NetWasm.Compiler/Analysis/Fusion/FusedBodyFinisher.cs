// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Tries each set of rules in turn, the ones for the fastest code first, and takes the first body that fits: rules that copy
// code must not cost a method its fusion where it fits without the copies.
internal sealed class FusedBodyFinisher(IEnumerable<IMethodSpecializer> rules, IFusionSizeDecider sizes) : IFusedBodyFinisher
{
    private readonly ImmutableArray<IMethodSpecializer> _rules = [.. rules ?? throw new ArgumentNullException(nameof(rules))];
    private readonly IFusionSizeDecider _sizes = sizes ?? throw new ArgumentNullException(nameof(sizes));

    public CilMethodBody? Finish(CilMethodBody body, int broughtIn, CilMethodBody unfused)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(unfused);
        return _rules.Select(rules => rules.Rewrite(body)).FirstOrDefault(finished => _sizes.Fits(broughtIn, unfused, finished));
    }
}
