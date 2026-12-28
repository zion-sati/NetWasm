// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal sealed class UnsharedObjectVerifier(
    INonFallthroughEntryFinder entries, IObjectReplacementMethodReader methods, IStackValueTakerFinder takers, IObjectConsumerClassifier consumers,
    IObjectPassageReader passages) : IUnsharedObjectVerifier
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IObjectReplacementMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IStackValueTakerFinder _takers = takers ?? throw new ArgumentNullException(nameof(takers));
    private readonly IObjectConsumerClassifier _consumers = consumers ?? throw new ArgumentNullException(nameof(consumers));
    private readonly IObjectPassageReader _passages = passages ?? throw new ArgumentNullException(nameof(passages));

    public bool IsUnshared(CilMethodBody body, int local, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(type);
        var method = _methods.Read(body, _entries.Find(body));
        return method.Accesses.Of(new HashSet<int> { local }).All(index => body.Instructions[index].Operation == CilOperation.StoreLocal ||
            body.Instructions[index].Operation == CilOperation.LoadLocal && KeepsToItself(method, index, type));
    }

    private bool KeepsToItself(ObjectReplacementMethod method, int load, CliTypeIdentity type) =>
        _takers.Find(method.Body.Instructions, method.Entries, load) is { Index: var consumer } &&
        _consumers.Classify(method, load, consumer, type) is { Kind: var kind } &&
        (kind is ObjectArgumentUseKind.Field or ObjectArgumentUseKind.Looked ||
            kind == ObjectArgumentUseKind.Passed && _passages.Read(method, load, type) is { Opens: false });
}
