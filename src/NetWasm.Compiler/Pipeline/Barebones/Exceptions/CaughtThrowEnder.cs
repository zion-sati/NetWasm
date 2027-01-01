// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

// Ends the throw a catch handles, at each way out of the handler: a leave goes through a release of the object, and an exception that
// leaves runs one in a fault around the handler. A rethrow is one more throw of the object.
internal sealed class CaughtThrowEnder : ICaughtThrowEnder
{
    public void End(CatchDraft draft, int region, ThrownExceptionMethods methods)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(methods);
        var clause = draft.Regions[region];
        var end = clause.HandlerOffset + clause.HandlerLength;
        var caught = new CilBodyLocal(clause.CatchTypeIdentity ?? CaughtTypes.Object);
        var (handler, handlerEnd, faultEnd) = (new CilBodyLabel(), new CilBodyLabel(), new CilBodyLabel());
        ImmutableArray<CilBodyElement> release = [CilBodyElements.Load(caught), CilBodyElements.Call(methods.Release)];
        var exits = new OrderedDictionary<CilBodyLabel, CilBodyLabel>();
        draft.Rewrite(clause.HandlerOffset, end, element => element switch
        {
            CilBodyElement.Instruction { Operation: CilOperation.Rethrow } =>
            [
                CilBodyElements.Load(caught), CilBodyElements.Call(methods.Count) with { Source = element.Source },
                CilBodyElements.Op(CilOperation.Throw) with { Source = element.Source },
            ],
            CilBodyElement.Branch { Operation: CilOperation.Leave } leave when !draft.StaysInHandler(region, leave.Target) =>
                [leave with { Target = Exit(leave.Target) }],
            _ => null,
        });
        draft.AddAfter(clause.HandlerOffset, [CilBodyElements.Store(caught), CilBodyElements.Mark(handler), CilBodyElements.Load(caught)]);
        draft.AddBefore(end, [CilBodyElements.Mark(handlerEnd), .. release, CilBodyElements.Op(CilOperation.EndFinally), CilBodyElements.Mark(faultEnd),
            .. exits.SelectMany(way => (IEnumerable<CilBodyElement>)
                [CilBodyElements.Mark(way.Value), .. release, CilBodyElements.Branch(CilOperation.Leave, way.Key)])]);
        // A block at the handler's end ends before the release.
        draft.EndInside(region, handlerEnd);
        draft.AddRegion(region, new(CilExceptionRegionKind.Fault, handler, handlerEnd, handlerEnd, faultEnd));

        CilBodyLabel Exit(CilBodyLabel target)
        {
            if (!exits.TryGetValue(target, out var exit)) exits.Add(target, exit = new());
            return exit;
        }
    }
}
