// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

internal sealed class DirectCallEffectApplier : IDirectCallEffectApplier
{
    public bool Apply(AddressOriginScan scan, AddressTakenPromotionRequest request, CilInstruction instruction,
        List<ImmutableHashSet<int>> origins)
    {
        var key = new ManagedCallSiteKey(request.Caller, instruction.Offset);
        if (!request.CallSites.TryGetValue(key, out var callSite) ||
            callSite.Operation != ManagedCallOperation.Direct)
        {
            return false;
        }

        var target = callSite.Target;
        var consumedCount = target.ArgumentCount;
        if (consumedCount > origins.Count ||
            !request.ByRefEffects.TryGetValue(
                callSite.TargetIdentity.CanonicalName,
                out var effects))
        {
            return false;
        }

        var first = origins.Count - consumedCount;
        var synchronization = new PendingCallSynchronization();
        for (var stackIndex = first; stackIndex < origins.Count; stackIndex++)
        {
            if (origins[stackIndex].IsEmpty)
            {
                continue;
            }

            // The effects number the arguments from the first one on the stack, the receiver of an instance method included.
            var argumentIndex = stackIndex - first;
            if (effects.EscapedArguments.Contains(argumentIndex) ||
                effects.ReturnedArgumentAliases.Contains(argumentIndex))
            {
                scan.Rejected.UnionWith(origins[stackIndex]);
                continue;
            }

            synchronization.Locals.UnionWith(origins[stackIndex]);
            if (effects.WrittenArguments.Contains(argumentIndex))
            {
                synchronization.Reloads.UnionWith(origins[stackIndex]);
            }
        }

        if (synchronization.Locals.Count != 0)
        {
            if (!scan.Synchronizations.TryGetValue(instruction.Offset, out var existing))
            {
                scan.Synchronizations.Add(instruction.Offset, synchronization);
            }
            else
            {
                existing.Locals.UnionWith(synchronization.Locals);
                existing.Reloads.UnionWith(synchronization.Reloads);
            }
        }

        origins.RemoveRange(first, consumedCount);
        if (target.Signature.ReturnType != CliValueKind.Void)
        {
            origins.Add([]);
        }
        return true;
    }
}
