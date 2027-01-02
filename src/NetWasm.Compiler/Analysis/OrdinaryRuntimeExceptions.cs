// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// The exceptions ordinary C# makes the runtime throw: by an array access, a division, a cast, a virtual call. A program that
/// takes edits has all of them, since almost any edit is the first to need one. Those of JavaScript interop come with its imports.
/// </summary>
internal static class OrdinaryRuntimeExceptions
{
    public static ImmutableArray<ReachabilityExceptionRequirement> All { get; } =
    [
        new(ManagedExceptionKind.NullReference, "System.NullReferenceException"),
        new(ManagedExceptionKind.IndexOutOfRange, "System.IndexOutOfRangeException"),
        new(ManagedExceptionKind.DivideByZero, "System.DivideByZeroException"),
        new(ManagedExceptionKind.Overflow, "System.OverflowException"),
        new(ManagedExceptionKind.InvalidCast, "System.InvalidCastException"),
        new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException"),
        new(ManagedExceptionKind.Argument, "System.ArgumentException"),
        new(ManagedExceptionKind.ArgumentNull, "System.ArgumentNullException"),
        new(ManagedExceptionKind.ArgumentOutOfRange, "System.ArgumentOutOfRangeException"),
        new(ManagedExceptionKind.ArrayTypeMismatch, "System.ArrayTypeMismatchException"),
        new(ManagedExceptionKind.InvalidOperation, "System.InvalidOperationException"),
        new(ManagedExceptionKind.NotSupported, "System.NotSupportedException"),
        new(ManagedExceptionKind.DispatchMiss, null),
    ];
}
