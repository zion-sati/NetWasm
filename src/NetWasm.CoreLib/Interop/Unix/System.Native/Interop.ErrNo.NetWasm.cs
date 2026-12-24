// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Ported from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce
// src/libraries/Common/src/Interop/Unix/System.Native/Interop.ErrNo.cs. NetWasm adaptation: there is no System.Native,
// so errno is read through the C library's own accessor. Its numbers are the C library's, as upstream's are.

using System.Runtime.InteropServices;

namespace System
{
    internal static partial class Interop
    {
        internal static partial class Sys
        {
            internal static unsafe int GetErrNo() => *ErrNoLocation();

            internal static unsafe void SetErrNo(int errorCode) => *ErrNoLocation() = errorCode;

            // The C library's text for one of its errno values (upstream's StrError, which asks strerror_r). StrError is
            // for the errors of CoreLib's own file and socket calls, which have Linux's numbers.
            internal static unsafe string GetErrNoMessage(int errorCode) =>
                Marshal.PtrToStringUTF8((IntPtr)StrErrorNative(errorCode))!;

            [LibraryImport(Interop.Libraries.libc, EntryPoint = "strerror")]
            private static unsafe partial byte* StrErrorNative(int errorCode);

            [LibraryImport(Interop.Libraries.libc, EntryPoint = "__errno_location")]
            private static unsafe partial int* ErrNoLocation();
        }
    }
}
