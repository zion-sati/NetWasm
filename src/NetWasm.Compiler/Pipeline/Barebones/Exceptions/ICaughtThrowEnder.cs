// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

internal interface ICaughtThrowEnder
{
    void End(CatchDraft draft, int region, ThrownExceptionMethods methods);
}
