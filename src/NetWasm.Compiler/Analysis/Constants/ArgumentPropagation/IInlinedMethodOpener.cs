// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IInlinedMethodOpener
{
    void Open(bool[] open, MethodPlaces places, ManagedMethodBody body);
}
