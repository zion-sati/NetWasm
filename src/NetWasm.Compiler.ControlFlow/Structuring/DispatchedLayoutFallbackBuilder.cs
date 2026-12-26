// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Lays a method out in place: its loops as loops, and the code after each protected block after it. Some protected
// blocks have continuations that layout has no form for: two that meet before the next protected block in the same loop,
// or one that goes back to a loop's start while another goes on past the loop. Each validator compares the layout with
// the method's control flow graph and rejects one that differs, and such a method is laid out through dispatchers
// instead, which is slower code but takes any graph; the method carries the reason. A method both layouts fail is
// reported with what each got wrong.
internal sealed class DispatchedLayoutFallbackBuilder(
    IValidatedStructuredMethodBuilder inPlace,
    IValidatedStructuredMethodBuilder dispatched) : IValidatedStructuredMethodBuilder
{
    private readonly IValidatedStructuredMethodBuilder _inPlace = inPlace ?? throw new ArgumentNullException(nameof(inPlace));
    private readonly IValidatedStructuredMethodBuilder _dispatched =
        dispatched ?? throw new ArgumentNullException(nameof(dispatched));

    public StructuredMethod Build(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        try
        {
            return _inPlace.Build(validated);
        }
        catch (StructuredMethodValidationException rejected)
        {
            try
            {
                return _dispatched.Build(validated) with { RejectedLayout = rejected.InnerException!.Message };
            }
            catch (StructuredMethodValidationException rejectedToo)
            {
                throw new AggregateException("Neither layout of the method keeps its control flow graph.", rejected, rejectedToo);
            }
        }
    }
}
