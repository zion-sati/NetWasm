// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Ported from dotnet/runtime commit deae2e32bf0e018e09d64597b7c59b62b73bb3ce (AppContext.cs's events).

using System.Runtime.ExceptionServices;
using System.Runtime.Loader;

namespace System;

public static partial class AppContext
{
#pragma warning disable CS0067 // events raised by the runtime
    internal static event UnhandledExceptionEventHandler? UnhandledException;

    internal static event EventHandler<FirstChanceExceptionEventArgs>? FirstChanceException;
#pragma warning restore CS0067

    // NetWasm: AppDomain.ProcessExit's handlers, which upstream keeps in the domain. The compiler reads a static field no
    // reached code writes as null, so a program that never subscribes keeps nothing of the event on its way out.
    internal static event EventHandler? ProcessExit;

    // Whether any AssemblyLoadContext was given an Unloading handler. It is kept here because that class has a static
    // constructor, which reading a field of its own would run in every program that ends.
    internal static bool HasUnloadingHandlers { get; set; }

    internal static bool HasProcessExitHandlers => ProcessExit is not null || HasUnloadingHandlers;

    // The handlers run once: a handler that ends the process itself ends it at once, where .NET waits for itself forever.
    internal static void OnProcessExit()
    {
        AssemblyLoadContext.OnProcessExit();
        var handlers = ProcessExit;
        ProcessExit = null;
        handlers?.Invoke(AppDomain.CurrentDomain, EventArgs.Empty);
    }
}
