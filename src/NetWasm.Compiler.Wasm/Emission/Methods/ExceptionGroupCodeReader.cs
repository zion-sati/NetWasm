// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class ExceptionGroupCodeReader : IExceptionGroupCodeReader
{
    public IReadOnlyList<ExceptionGroupWork> Read(StructuredExceptionGroup group)
    {
        var work = new List<ExceptionGroupWork>();
        foreach (var part in group.ProtectedParts)
        {
            switch (part)
            {
                case StructuredNestedExceptionGroup nested:
                    work.Add(ExceptionGroupWork.OfGroup(nested.Group));
                    break;
                case StructuredExceptionCode code:
                    work.Add(ExceptionGroupWork.OfSequence(code.Body));
                    break;
            }
        }

        foreach (var clause in group.Clauses)
        {
            work.Add(ExceptionGroupWork.OfSequence(clause.HandlerBody));
            if (clause.FilterBody is { } filterBody)
            {
                work.Add(ExceptionGroupWork.OfSequence(filterBody));
            }
        }

        foreach (var continuation in group.NormalContinuations)
        {
            work.Add(ExceptionGroupWork.OfSequence(continuation.Body));
        }

        if (group.ContinuationDispatcher is { } dispatcher)
        {
            work.Add(ExceptionGroupWork.OfSequence(new StructuredSequence([dispatcher])));
        }

        return work;
    }
}
