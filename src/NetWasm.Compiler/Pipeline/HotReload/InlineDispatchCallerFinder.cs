// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

// The compiler writes an enum's and a plain struct's own methods in place, so a call they may answer dispatches in its
// caller and not in a shared function (SharedVirtualDispatchPolicy). The first such type changes the callers' code, and so
// does every later type that answers the call. These are the declarations System.Enum and System.ValueType implement, and
// System.ValueType's own, which a struct's base.Equals names and a delegate of an object's Equals may hold. A
// call on object that calls CoreLib's shared body (SharedObjectDispatch) keeps its code; the body is such a caller.
internal sealed class InlineDispatchCallerFinder : IEditDependentMethodFinder
{
    private static readonly FrozenSet<string> Declaring = new[]
    {
        "System.IComparable", "System.IConvertible", "System.IFormattable", "System.ISpanFormattable", "System.ValueType",
    }.Select(static type => $"[{CoreLibrary.Name}]{type}").Append("primitive:object").ToFrozenSet(StringComparer.Ordinal);

    public IReadOnlySet<string> Find(ReachableProgram program, IRuntimeIntrinsicRegistry intrinsics)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(intrinsics);
        return program.DispatchCallSites.Values
            .Where(static site => !site.SharesObjectDispatch && !site.Declaration.Definition.IsFinal && Declaring.Contains(site.Declaration.DeclaringType.CanonicalName))
            .Select(static site => site.Caller).ToHashSet(StringComparer.Ordinal);
    }
}
