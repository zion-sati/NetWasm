// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// SetLastError, as desktop .NET's IL stub does it: errno is zeroed before the native call and becomes the last P/Invoke
// error as soon as it returns, before anything the stub unmarshals can change it.
internal sealed class NativeLastErrorPlanner : INativeLastErrorPlanner
{
    private readonly Lazy<NativeLastErrorMembers> _members;

    public NativeLastErrorPlanner(INativeLastErrorMemberFinder members)
    {
        ArgumentNullException.ThrowIfNull(members);
        _members = new(members.Find);
    }

    public NativeLastErrorStreams Plan(NativeImportDeclaration import)
    {
        ArgumentNullException.ThrowIfNull(import);
        return (import.Attributes & MethodImportAttributes.SetLastError) == 0
            ? NativeLastErrorStreams.None
            : new([Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Call(_members.Value.SetLastSystemError)],
                [Call(_members.Value.GetLastSystemError), Call(_members.Value.SetLastPInvokeError)]);
    }
}
