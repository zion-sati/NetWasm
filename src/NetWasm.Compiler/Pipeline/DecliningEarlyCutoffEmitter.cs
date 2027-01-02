// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Metadata.RemainingTypes;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline;

/// <summary>
/// The early cutoff as the pipeline asks it: a last compile that does not answer what the
/// edited methods ask, or whose kept data is damaged, declines the cutoff rather than failing
/// the compile, which then runs in full.
/// </summary>
internal sealed class DecliningEarlyCutoffEmitter(IEarlyCutoffEmitter inner) : IEarlyCutoffEmitter
{
    private readonly IEarlyCutoffEmitter _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public EarlyCutoffEmission Emit(EarlyCutoffRequest request)
    {
        try
        {
            return _inner.Emit(request);
        }
        catch (UnitReplayMissException miss)
        {
            return EarlyCutoffEmission.Declined($"the last compile does not answer: {miss.Message}", "it needs something that the last build did not keep");
        }
        catch (RemovedDefinitionException removed)
        {
            return EarlyCutoffEmission.Declined(removed.Message, removed.Message);
        }
        catch (RemainingMethodCodeException removed)
        {
            return EarlyCutoffEmission.Declined(removed.Message, removed.Message);
        }
        catch (InvalidDataException damaged)
        {
            return EarlyCutoffEmission.Declined($"the kept compile is damaged: {damaged}", "the files of the last build are damaged");
        }
    }
}
