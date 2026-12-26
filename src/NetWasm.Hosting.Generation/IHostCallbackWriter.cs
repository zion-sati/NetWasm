// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

public interface IHostCallbackWriter
{
    /// <summary>
    /// Writes the maker of the function that JavaScript gets for a delegate an import takes. It takes the callback, whose
    /// `handle` is the delegate's.
    /// </summary>
    HostExpression Write(HostInteropImport import, int parameter);
}
