// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DynamicCasts;

// An instruction the inliner copied out of a helper, or that a rewritten interface call or delegate keeps, which
// DynamicCastBodyRewriter puts on the same chain. The chain stays with the instruction, while the helper calls around it
// go when the program shows which class the receiver has, so a body without a helper call may have been rewritten; and
// one with a helper call may have had other code inlined into it since.
internal sealed class AskedInstructionClassifier(IDynamicCastHelperResolver helpers) : IAskedInstructionClassifier
{
    private readonly Lazy<string> _helperPrefix = new(HelperPrefix(helpers ?? throw new ArgumentNullException(nameof(helpers))));

    public bool IsAsked(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        for (var link = instruction.InlinedFrom; link is not null; link = link.Outer)
        {
            if (link.Method.StartsWith(_helperPrefix.Value, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    // What the canonical name of each of the helper type's methods starts with.
    private static Func<string> HelperPrefix(IDynamicCastHelperResolver helpers) =>
        () => helpers.Resolve("Is", []).DeclaringType.CanonicalName + "::";
}
