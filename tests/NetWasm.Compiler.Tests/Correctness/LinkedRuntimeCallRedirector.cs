// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Runtime.Pack.Materialization;

namespace NetWasm.Compiler.Tests.Correctness;

internal interface ILinkedRuntimeCallRedirector
{
    void Redirect(string runtimeModulePath, string runtimeLayoutPath);
}

// Lets a linked runtime's native code call a managed delegate's pointer, as the product's native link does. Most programs'
// layouts name no trampoline that asks for a delegate, and their runtime stays as it is.
internal sealed class LinkedRuntimeCallRedirector(
    IRuntimeLayoutReader layouts,
    IRuntimeIndirectCallRedirector calls) : ILinkedRuntimeCallRedirector
{
    private readonly IRuntimeLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRuntimeIndirectCallRedirector _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public void Redirect(string runtimeModulePath, string runtimeLayoutPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runtimeModulePath);
        if (_layouts.Read(runtimeLayoutPath).NativeCallbackSupport is not { AskingTrampolines: { IsEmpty: false } trampolines }) return;
        File.WriteAllBytes(runtimeModulePath, _calls.Redirect(File.ReadAllBytes(runtimeModulePath), trampolines));
    }
}
