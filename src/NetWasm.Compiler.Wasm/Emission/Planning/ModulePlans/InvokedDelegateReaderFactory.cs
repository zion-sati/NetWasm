// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

internal sealed class InvokedDelegateReaderFactory : IInvokedDelegateReaderFactory
{
    public IInvokedDelegateReader Create(ITypeRepository types, IMethodRepository methods, ITypeClassifier typeClassifier) =>
        new InvokedDelegateReader(types, methods, typeClassifier);
}
