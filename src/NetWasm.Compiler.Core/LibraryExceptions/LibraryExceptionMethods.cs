// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.LibraryExceptions;

// The methods of a barebones program's own library that count the throws of an exception and delete it after the last one.
public static class LibraryExceptionMethods
{
    public const string TypeName = "NetWasm.ThrownExceptions";
    public const string CountMethodName = "Count";
    public const string ReleaseMethodName = "Release";
}
