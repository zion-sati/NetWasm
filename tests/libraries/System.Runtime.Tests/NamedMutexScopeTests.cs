// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Threading;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.CoreLib.Tests;

// A named mutex created without options is scoped to the current user, as if created with CurrentUserOnly, as desktop
// .NET 11 does on Unix: opening it without options or for the current user finds it, and opening it outside the user's
// scope does not. NetWasm's named mutexes are process-local, and the user scope is a separate namespace within the
// process.
public sealed class NamedMutexScopeTests
{
    [Test]
    public async Task AMutexCreatedWithoutOptionsIsScopedToTheCurrentUser()
    {
        string name = "netwasm-mutex-scope-" + Guid.NewGuid().ToString("N");
        using var mutex = new Mutex(false, name, out bool createdNew);

        await Assert.That(createdNew).IsTrue();
        await Assert.That(Opens(name, null)).IsTrue();
        await Assert.That(Opens(name, new NamedWaitHandleOptions { CurrentUserOnly = true })).IsTrue();
        await Assert.That(Opens(name, new NamedWaitHandleOptions { CurrentUserOnly = false })).IsFalse();
    }

    [Test]
    public async Task AMutexCreatedOutsideTheUserScopeIsFoundOnlyThere()
    {
        string name = "netwasm-mutex-scope-" + Guid.NewGuid().ToString("N");
        using var mutex = new Mutex(false, name, new NamedWaitHandleOptions { CurrentUserOnly = false }, out bool createdNew);

        await Assert.That(createdNew).IsTrue();
        await Assert.That(Opens(name, null)).IsFalse();
        await Assert.That(Opens(name, new NamedWaitHandleOptions { CurrentUserOnly = true })).IsFalse();
        await Assert.That(Opens(name, new NamedWaitHandleOptions { CurrentUserOnly = false })).IsTrue();
    }

    private static bool Opens(string name, NamedWaitHandleOptions? options)
    {
        bool found = options is { } value
            ? Mutex.TryOpenExisting(name, value, out Mutex? opened)
            : Mutex.TryOpenExisting(name, out opened);
        opened?.Dispose();
        return found;
    }
}
