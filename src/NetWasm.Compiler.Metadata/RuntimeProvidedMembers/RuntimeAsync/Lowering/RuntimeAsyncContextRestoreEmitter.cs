// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncContextRestoreEmitter : IRuntimeAsyncContextRestoreEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;

    public RuntimeAsyncContextRestoreEmitter(Func<IRuntimeAsyncMemberResolver> members)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
    }

    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncLocals locals, string helper)
    {
        var restored = new CilBodyLabel();
        return [.. locals.UnlessContextsChanged(restored), Load(locals.Mode), Load(locals.Execution), Load(locals.Token),
            Load(locals.Synchronization), Call(_members().Resolve(RuntimeAsyncMember.Helper(helper))), Mark(restored)];
    }
}
