// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Writes how a generated host finds a function of the app that serves WASI.</summary>
public interface IServedFunctionCalleeWriter
{
    HostExpression Write(ServedWasiInterface served, string functionName);
}
