// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Ported from dotnet/runtime commit deae2e32bf0e018e09d64597b7c59b62b73bb3ce (AppDomain.cs's events).
// NetWasm: subscribing works as upstream's accessors do. What raises them:
// - DomainUnload: never, as upstream's (the one domain is never unloaded).
// - UnhandledException: an exception escaping Main aborts the instance; raising the event first is a project
//   opt-in, not yet available, so it is not raised.
// - ProcessExit: when the process exits, as upstream's; not after an exception that escapes Main, or a fail-fast.
// - FirstChanceException: not raised (it needs a hook on every throw).

using System.Runtime.ExceptionServices;

namespace System;

public sealed partial class AppDomain
{
    public event UnhandledExceptionEventHandler? UnhandledException
    {
        add { AppContext.UnhandledException += value; }
        remove { AppContext.UnhandledException -= value; }
    }

#pragma warning disable CS0067 // DomainUnload is never raised (see above)
    public event EventHandler? DomainUnload;
#pragma warning restore CS0067

    public event EventHandler<FirstChanceExceptionEventArgs>? FirstChanceException
    {
        add { AppContext.FirstChanceException += value; }
        remove { AppContext.FirstChanceException -= value; }
    }

    public event EventHandler? ProcessExit
    {
        add { AppContext.ProcessExit += value; }
        remove { AppContext.ProcessExit -= value; }
    }
}
