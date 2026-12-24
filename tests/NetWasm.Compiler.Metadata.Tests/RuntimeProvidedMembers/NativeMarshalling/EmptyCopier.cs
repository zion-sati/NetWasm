// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

// A struct's copier that copies nothing.
internal sealed class EmptyCopier : INativeStructCopier, INativeStructDelegateKeeper, INativeStructStringFreer
{
    public int NativeSize => 16;
    public ImmutableArray<CilBodyElement> LoadSize => [];
    public INativeStructDelegateKeeper Delegates => this;
    public INativeStructStringFreer Strings => this;

    public ImmutableArray<CilBodyElement> Copy(ImmutableArray<CilBodyElement> managed, CilBodyLocal buffer, NativeCopyDirection direction) => [];

    public ImmutableArray<CilBodyElement> KeepAlive(ImmutableArray<CilBodyElement> managed) => [];

    public ImmutableArray<CilBodyElement> Free(CilBodyLocal buffer) => [];
}

internal sealed class Copiers(INativeStructCopier? copier) : INativeStructCopierFactory
{
    public INativeStructCopier? Create(CliTypeIdentity type, NativeScalarConversions conversions) => copier;
}
