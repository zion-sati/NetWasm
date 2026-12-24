// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

// CoreLib's System.RuntimeExceptionHelpers returns the exception each failed
// check throws, as NativeAOT's GetRuntimeException does: a new one, or, when
// even that allocation fails, the OutOfMemoryException frozen in the image. A
// check passes managed.throw its kind's tag where the exception would go, and
// managed.throw calls the kind's getter: no object lives at an address that
// small.
public static class RuntimeExceptionGetters
{
    public const string TypeName = "System.RuntimeExceptionHelpers";

    // The class whose GetInstance returns the frozen OutOfMemoryException.
    public const string PreallocatedOutOfMemoryTypeName = "System.PreallocatedOutOfMemoryException";

    // HResults.COR_E_OUTOFMEMORY, which new OutOfMemoryException(message: null)
    // gives the frozen exception.
    public const int OutOfMemoryHResult = unchecked((int)0x8007000E);

    // Tags run from 1, below this.
    public const int TagLimit = 16;

    public static string MethodName(ManagedExceptionKind kind) => kind switch
    {
        ManagedExceptionKind.JSException => "GetJSException",
        ManagedExceptionKind.DispatchMiss => "ReportDispatchMiss",
        _ => $"Get{kind}Exception",
    };

    // What needs the kind's types, for the diagnostic of a System library that lacks one.
    public static string Feature(ManagedExceptionKind kind) => $"an implicit {kind} check";

    // A kind that stops the program instead of throwing: its getter only reports, writing no exception, and
    // managed.throw traps after it. No handler catches a trap, in any host; Environment.FailFast would instead throw
    // PlatformNotSupportedException where the host has no process exit.
    public static bool Stops(ManagedExceptionKind kind) => kind == ManagedExceptionKind.DispatchMiss;

    public static int Tag(ManagedExceptionKind kind) => (int)kind + 1;

    public static ManagedExceptionKind KindOf(int tag) => (ManagedExceptionKind)(tag - 1);
}
