// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// Whatever no other kind converts passes as it is, so it is the last one asked.
internal sealed class PassThroughArgumentPlanner : INativeArgumentPlanner
{
    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return PassThroughArgumentMarshaller.Plan(request.Argument);
    }
}
