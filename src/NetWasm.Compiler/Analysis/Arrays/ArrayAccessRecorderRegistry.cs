// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IArrayAccessRecorderResolver
{
    // The recorder of the access an operation makes, or null for an operation that makes none.
    IArrayAccessRecorder? Resolve(CilOperation operation);
}

// Each access kind's recorder by the operations it takes; a second recorder for an operation, or one that takes none,
// fails when the planner is composed.
internal sealed class ArrayAccessRecorderRegistry : IArrayAccessRecorderResolver
{
    private readonly FrozenDictionary<CilOperation, IArrayAccessRecorder> _recorders;

    public ArrayAccessRecorderRegistry(IEnumerable<IArrayAccessRecorder> recorders)
    {
        ArgumentNullException.ThrowIfNull(recorders);
        var registrations = new Dictionary<CilOperation, IArrayAccessRecorder>();
        foreach (var recorder in recorders)
        {
            ArgumentNullException.ThrowIfNull(recorder);
            if (recorder.Operations.IsDefaultOrEmpty)
            {
                throw new InvalidOperationException($"{recorder.GetType().Name} records no CIL operation.");
            }
            foreach (var operation in recorder.Operations)
            {
                if (!registrations.TryAdd(operation, recorder))
                {
                    throw new InvalidOperationException($"CIL operation '{operation}' has more than one array access recorder.");
                }
            }
        }
        _recorders = registrations.ToFrozenDictionary();
    }

    public IArrayAccessRecorder? Resolve(CilOperation operation) => _recorders.GetValueOrDefault(operation);
}
