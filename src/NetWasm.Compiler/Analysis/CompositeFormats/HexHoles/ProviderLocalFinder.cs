// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

// For each local the body stores to: whether every value stored is null or the invariant culture and its address
// is never taken, so that loading it gives one of them. C# keeps a provider in such a local when it passes it both
// to the handler's constructor and to the method the handler is for, as string.Create(provider, $"...") does.
internal sealed class ProviderLocalFinder(IPlainProviderClassifier plainProviders) : IProviderLocalFinder
{
    private readonly IPlainProviderClassifier _plainProviders = plainProviders ??
        throw new ArgumentNullException(nameof(plainProviders));

    public IReadOnlyDictionary<int, bool> Find(HandlerBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var providers = new Dictionary<int, bool>();
        for (var index = 0; index < body.Body.Instructions.Length; index++)
        {
            var instruction = body.Body.Instructions[index];
            switch (instruction)
            {
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } }:
                    providers[stored] = providers.GetValueOrDefault(stored, true) &&
                        body.Stacks.TryGetValue(instruction.Offset, out var stack) &&
                        body.Origins.Producer(instruction.Offset, stack.Length - 1) is { } value &&
                        _plainProviders.IsPlain(body.Body.Instructions[value]);
                    break;
                case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var addressed } }:
                    providers[addressed] = false;
                    break;
            }
        }
        return providers;
    }
}
