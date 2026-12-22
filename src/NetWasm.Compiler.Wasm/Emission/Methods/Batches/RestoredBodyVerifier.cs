// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

internal sealed class RestoredBodyVerifier : IRestoredBodyVerifier
{
    public void Verify(string identity, ManagedBodyEmission restored, ManagedBodyEmission emitted)
    {
        ArgumentNullException.ThrowIfNull(restored);
        ArgumentNullException.ThrowIfNull(emitted);
        if (Difference(restored, emitted) is not { } difference) return;
        var at = restored.Function.Body.AsSpan().CommonPrefixLength(emitted.Function.Body);
        throw new InvalidOperationException(
            $"The compiled unit of {identity} restored a {difference} that differs from emission" +
            (difference == "body"
                ? $" at byte {at}: restored {Excerpt(restored.Function.Body, at)}, emitted {Excerpt(emitted.Function.Body, at)}."
                : "."));
    }

    private static string? Difference(ManagedBodyEmission restored, ManagedBodyEmission emitted) =>
        restored.Function.Name != emitted.Function.Name ? "name" :
        !restored.Function.Type.SameAs(emitted.Function.Type) ||
            restored.Function.Type.Result != emitted.Function.Type.Result ? "type" :
        !restored.Function.Body.AsSpan().SequenceEqual(emitted.Function.Body) ? "body" :
        restored.Function.IsAggressiveInlining != emitted.Function.IsAggressiveInlining ||
            restored.Function.IsNoInlining != emitted.Function.IsNoInlining ? "inlining" :
        !restored.Function.CallSites.AsSpan().SequenceEqual(emitted.Function.CallSites.AsSpan()) ? "call sites" :
        restored.EnvironmentKey != emitted.EnvironmentKey ? "environment key" :
        restored.Record.Emission.WasmInstructionCount != emitted.Record.Emission.WasmInstructionCount
            ? "instruction count" :
        !restored.Record.Emission.OriginalBlockEmissionCounts.OrderBy(pair => pair.Key)
            .SequenceEqual(emitted.Record.Emission.OriginalBlockEmissionCounts.OrderBy(pair => pair.Key))
            ? "block counts" :
        null;

    // The bytes around a difference.
    private static string Excerpt(byte[] body, int at)
    {
        var start = Math.Max(0, at - 8);
        return Convert.ToHexString(body.AsSpan(start, Math.Min(24, body.Length - start)));
    }
}
