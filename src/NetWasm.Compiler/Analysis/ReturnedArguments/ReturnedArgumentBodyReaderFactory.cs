// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal sealed class ReturnedArgumentBodyReaderFactory : IReturnedArgumentBodyReaderFactory
{
    public IMethodBodyReader Create(IMethodBodyReader bodies, ITypeFinder types, IMethodRepository methods, IFieldRepository fields) =>
        new ReturnedArgumentBodyReader(bodies, new ReturnedValueMembersResolver(types, methods, fields), new ReplacedInstructionSplicer());
}
