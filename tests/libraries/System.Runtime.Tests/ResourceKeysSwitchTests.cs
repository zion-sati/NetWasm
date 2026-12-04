// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.CoreLib.Tests;

// NetWasm deploys no manifest resources, so the NetWasm SDK defaults System.Resources.UseSystemResourceKeys to true,
// as Blazor WebAssembly's SDK does, and AppContext reads the project's value: libraries' resource lookups then answer
// with their keys instead of throwing PlatformNotSupportedException from ResourceManager. Desktop .NET leaves it unset.
public sealed class ResourceKeysSwitchTests
{
    private const string Switch = "System.Resources.UseSystemResourceKeys";

    [Test]
    public async Task UseSystemResourceKeysDefaultsOnNetWasmOnly()
    {
        var found = AppContext.TryGetSwitch(Switch, out var enabled);
#if NETWASM
        await Assert.That(found).IsTrue();
        await Assert.That(enabled).IsTrue();
#else
        await Assert.That(found).IsFalse();
#endif
    }

    // CoreLib's and the libraries' messages are their resource keys on NetWasm, as on desktop .NET with the switch on; the
    // compiler folds the switch, so the project's value, not a later SetSwitch, picks them.
    [Test]
    public async Task MessagesAreResourceKeysOnNetWasmOnly()
    {
        var coreLib = new NullReferenceException().Message;
        var library = new System.Transactions.TransactionAbortedException().Message;
#if NETWASM
        await Assert.That(coreLib).IsEqualTo("Arg_NullReferenceException");
        await Assert.That(library).IsEqualTo("TransactionAborted");
#else
        await Assert.That(coreLib).IsEqualTo("Object reference not set to an instance of an object.");
        await Assert.That(library).IsEqualTo("The transaction has aborted.");
#endif
    }

#if NETWASM
    [Test]
    public async Task AnAppCanStillTurnResourceKeysOff()
    {
        AppContext.SetSwitch(Switch, false);
        try
        {
            await Assert.That(AppContext.TryGetSwitch(Switch, out var enabled)).IsTrue();
            await Assert.That(enabled).IsFalse();
        }
        finally
        {
            AppContext.SetSwitch(Switch, true);
        }
    }
#endif
}
