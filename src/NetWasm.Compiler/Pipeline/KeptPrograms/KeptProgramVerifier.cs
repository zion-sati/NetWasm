// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Compares what each part writes of the programs, and what each method adds to them.</summary>
internal sealed class KeptProgramVerifier(IKeptProgramPartWriterFactory parts) : IKeptProgramVerifier
{
    private readonly IKeptProgramPartWriterFactory _parts = parts ?? throw new ArgumentNullException(nameof(parts));

    public void Verify(ReachableProgram started, ReachableProgram whole, IRuntimeIntrinsicRegistry intrinsics)
    {
        ArgumentNullException.ThrowIfNull(started);
        ArgumentNullException.ThrowIfNull(whole);
        ArgumentNullException.ThrowIfNull(intrinsics);
        foreach (var part in _parts.Create(intrinsics))
        {
            if (!Written(part, started).AsSpan().SequenceEqual(Written(part, whole)))
                throw new InvalidOperationException($"The program from the last compile's differs from the analyzed one in what {part.GetType().Name} writes.");
        }
        if (!started.MethodContributions.Select(Named).Order(StringComparer.Ordinal).SequenceEqual(whole.MethodContributions.Select(Named).Order(StringComparer.Ordinal)))
            throw new InvalidOperationException("The program from the last compile's differs from the analyzed one in what its methods add.");
    }

    private static string Named(KeyValuePair<string, MethodContribution> method) => string.Join('|',
        method.Value.FlowSites.Select(static site => site.ToString()).Prepend($"{method.Key} {method.Value.Definition} {method.Value.Fingerprint}"));

    private static byte[] Written(IKeptProgramPartWriter part, ReachableProgram program)
    {
        var writer = new UnitModelWriter();
        part.Write(program, new(writer, KeptModelComparers.ByName));
        return writer.ToArray();
    }
}
