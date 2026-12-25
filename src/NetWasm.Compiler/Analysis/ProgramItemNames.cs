// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

namespace NetWasm.Compiler.Analysis;

/// <summary>The names of the program items a call is, of the kinds ProgramItemKinds gives.</summary>
internal static class ProgramItemNames
{
    public static string Of(ReachabilityMethodReference called)
    {
        ArgumentNullException.ThrowIfNull(called);
        return $"{(int)called.Operation}:{called.Method.CanonicalName}";
    }

    public static string Of(ReachabilityEntityReference named)
    {
        ArgumentNullException.ThrowIfNull(named);
        return $"{(int)named.Operation}:{named.Entity}";
    }

    public static string Of(DispatchDeclaration dispatched)
    {
        ArgumentNullException.ThrowIfNull(dispatched);
        return $"{(int)dispatched.Operation}:{dispatched.Declaration.CanonicalName}:{dispatched.ReceiverBound?.CanonicalName}";
    }

    public static string Of(ReachabilityExceptionRequirement thrown)
    {
        ArgumentNullException.ThrowIfNull(thrown);
        return $"{(int)thrown.Kind}:{thrown.TypeName}";
    }

    public static string Of(ManagedCallSite site)
    {
        ArgumentNullException.ThrowIfNull(site);
        return $"{(int)site.Operation}:{site.TargetIdentity.CanonicalName}:{site.Target.CanonicalName}:{site.ConstrainedType?.CanonicalName}";
    }
}
