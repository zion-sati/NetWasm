// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Asks the inliner's own resolver about each call as one of the method all of them end up in, whose type decides which
// type initializers have run. A callee with a summary does not reach itself, and each step takes from the limit, so the
// walk ends and is never longer than the limit. An opened callee has none: what it calls is planned once it is inlined.
internal sealed class PlannedCallMeasurer(IManagedInliningResolver resolver, IParameterUseSummarizer summarizer) : IPlannedCallMeasurer
{
    private readonly IManagedInliningResolver _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    private readonly IParameterUseSummarizer _summarizer = summarizer ?? throw new ArgumentNullException(nameof(summarizer));

    public int? Measure(MethodInstanceModel method, ObjectCall call, InlineChain? chain, CliTypeIdentity exactType, int limit)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(exactType);
        if ((call.Opens ? [] : _summarizer.Summarize(call.Method, call.Argument, exactType)?.Calls) is not { } calls ||
            _resolver.Resolve(new(method, new(0, 1, call.Operation, new CilOperand.MethodInstance(call.Method)) { InlinedFrom = chain }) { Planned = true })
                is not { } plan)
        {
            return null;
        }
        var instructions = plan.Instructions;
        var inner = InlineChain.Of(call.Method, chain);
        foreach (var passed in calls)
        {
            if (instructions > limit || Measure(method, passed, inner, exactType, limit - instructions) is not { } more) return null;
            instructions += more;
        }
        return instructions <= limit ? instructions : null;
    }
}
