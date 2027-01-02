// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal interface IReturnedArgumentBodyReaderFactory
{
    // The reader that also has the bodies of the copies which return arguments, made from the bodies the given one reads.
    IMethodBodyReader Create(IMethodBodyReader bodies, ITypeFinder types, IMethodRepository methods, IFieldRepository fields);
}
