// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncSiteFinder : IRuntimeAsyncSiteFinder
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;
    private readonly ICilStackTypeResolver _stacks;
    private readonly IHandlerInstructionMarker _handlers;
    private readonly IRuntimeAsyncRejectionBuilder _rejections;
    private readonly IRuntimeAsyncAwaitClassifier _awaits;

    public RuntimeAsyncSiteFinder(
        Func<IRuntimeAsyncMemberResolver> members,
        ICilStackTypeResolver stacks,
        IHandlerInstructionMarker handlers,
        IRuntimeAsyncRejectionBuilder rejections,
        IRuntimeAsyncAwaitClassifier awaits)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
        _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
        _rejections = rejections ?? throw new ArgumentNullException(nameof(rejections));
        _awaits = awaits ?? throw new ArgumentNullException(nameof(awaits));
    }

    public ImmutableArray<RuntimeAsyncSite> Find(RuntimeAsyncMethod method, CilMethodBody body)
    {
        var lowered = method.Lowered;
        var stacks = _stacks.Resolve(lowered, body) ??
            throw _rejections.Build(lowered, "has an instruction the runtime async lowering does not follow");
        var sites = ImmutableArray.CreateBuilder<RuntimeAsyncSite>();
        var inHandler = _handlers.Mark(body);
        foreach (var awaited in _awaits.Classify(body, _members().AsyncHelpers))
        {
            var instruction = body.Instructions[awaited.Index];
            if (!stacks.TryGetValue(instruction.Offset, out var stack))
                throw _rejections.Build(lowered, "has an await the runtime async lowering cannot reach");
            var spilled = stack[..^1];
            if (spilled.Any(type => type is null || type.Shape == CliTypeShape.ManagedByReference))
                throw _rejections.Build(lowered,
                    "keeps a reference, or a value it cannot type, on the evaluation stack across an await" +
                    $" (IL_{instruction.Offset:x4}, under the awaited value: " +
                    string.Join(", ", spilled.Select(type => type is null ? "a value of unknown type" : type.ToString())) + ")");
            if (inHandler[awaited.Index])
                throw _rejections.Build(lowered, "awaits inside an exception handler");
            sites.Add(new(sites.Count + 1, instruction.Offset, awaited.Helper, awaited.Awaited, awaited.IsAwaiter,
                [.. spilled.Select(type => type!)])
            {
                DirectCallOffset = awaited.DirectCallOffset,
                VirtualCallOffset = awaited.VirtualCallOffset,
                DroppedOffsets = awaited.Dropped,
                ContinuesAnywhere = awaited.ContinuesAnywhere,
                FusedTask = awaited.FusedTask,
            });
        }
        return sites.ToImmutable();
    }
}
