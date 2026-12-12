// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Toolchain.Prerequisites;

// The restored host-tools package is not the one the SDK expects, or is incomplete or corrupt: restoring it again or
// fixing its path is the remedy, so a build reports the message, and the exception that caused it when there is one.
public sealed class HostToolsPackageException(string message, Exception? innerException = null)
    : InvalidOperationException(message, innerException);
