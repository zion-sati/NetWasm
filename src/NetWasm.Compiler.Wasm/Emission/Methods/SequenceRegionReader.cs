// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class SequenceRegionReader : ISequenceRegionReader
{
    public IReadOnlyList<ExceptionGroupWork> Read(StructuredSequence sequence)
    {
        var work = new List<ExceptionGroupWork>();
        foreach (var region in sequence.Regions)
        {
            switch (region)
            {
                case StructuredExceptionRegion exception:
                    work.Add(ExceptionGroupWork.OfGroup(exception.Group));
                    break;
                case StructuredIf conditional:
                    work.Add(ExceptionGroupWork.OfSequence(conditional.WhenTrue));
                    work.Add(ExceptionGroupWork.OfSequence(conditional.WhenFalse));
                    break;
                case StructuredLoop loop:
                    work.Add(ExceptionGroupWork.OfSequence(loop.Body));
                    work.Add(ExceptionGroupWork.OfSequence(loop.ContinueBody));
                    work.Add(ExceptionGroupWork.OfSequence(loop.ExitBody));
                    break;
                case StructuredPostTestLoop loop:
                    work.Add(ExceptionGroupWork.OfSequence(loop.Body));
                    work.Add(ExceptionGroupWork.OfSequence(loop.ContinueBody));
                    work.Add(ExceptionGroupWork.OfSequence(loop.ExitBody));
                    break;
                case StructuredLabeledBlock labeled:
                    work.Add(ExceptionGroupWork.OfSequence(labeled.Body));
                    break;
                case StructuredLabeledLoop labeled:
                    work.Add(ExceptionGroupWork.OfSequence(labeled.Body));
                    break;
                case StructuredDispatcher dispatcher:
                    foreach (var exit in dispatcher.Exits)
                    {
                        work.Add(ExceptionGroupWork.OfSequence(exit.Body));
                    }
                    break;
            }
        }

        return work;
    }
}
