// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Diagnostics/DebuggerDisableUserUnhandledExceptionsAttribute.cs

namespace System.Diagnostics
{
    /// <summary>
    /// If a .NET Debugger is attached which supports the Debugger.BreakForUserUnhandledException(Exception) API,
    /// this attribute will prevent the debugger from breaking on user-unhandled exceptions when the
    /// exception is caught by a method with this attribute, unless BreakForUserUnhandledException is called.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class DebuggerDisableUserUnhandledExceptionsAttribute : Attribute
    {
    }
}
