// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

internal interface IMetadataUpdateNotificationBodyBuilder
{
    // The body of CoreLib's MetadataUpdateNotification.NotifyAll; null for any other method.
    CilMethodBody? Build(MethodInstanceModel method);
}
