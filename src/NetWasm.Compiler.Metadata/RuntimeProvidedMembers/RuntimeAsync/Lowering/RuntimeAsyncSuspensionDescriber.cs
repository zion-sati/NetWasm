// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncSuspensionDescriber : IRuntimeAsyncSuspensionDescriber
{
    private readonly IPrecedingCodeReader _code;

    public RuntimeAsyncSuspensionDescriber(IPrecedingCodeReader code)
    {
        _code = code ?? throw new ArgumentNullException(nameof(code));
    }

    public ImmutableArray<SuspensionPoint> Describe(CilMethodBody body, RuntimeAsyncSitePlan plan, RuntimeAsyncFrameSlots frames)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(frames);
        var offsets = body.Instructions.Select(static (instruction, index) => (instruction.Offset, index)).ToDictionary();
        var locals = plan.Reading.Draft.Locals.Select(static (local, index) => (local, index)).ToDictionary();
        return
        [
            .. plan.Split.Suspending.Select(site => new SuspensionPoint(site.Number, _code.Read(body, offsets[site.Offset]),
                $"{frames.Type.CanonicalName}: {string.Join(", ", site.Saved.Zip(frames.Sites[site.Number - 1], (saved, slot) => $"{slot} {Name(saved, locals)}"))}")),
        ];
    }

    // An argument and a local of the method by their number; what the await itself keeps has none.
    private static string Name(RuntimeAsyncSavedValue saved, Dictionary<CilBodyLocal, int> locals) =>
        saved.Argument is { } argument ? $"argument {argument}"
        : locals.TryGetValue(saved.Local!, out var local) ? $"local {local}"
        : saved.Type.CanonicalName;
}
