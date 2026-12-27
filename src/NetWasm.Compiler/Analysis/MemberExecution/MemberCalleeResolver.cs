// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.MemberExecution;

// A member runs itself, except the constructors that make a value New can't allocate first: a string, whose length only
// the constructor knows, and a nullable, whose box is its value's.
internal sealed class MemberCalleeResolver(
    INullableTypeResolver nullableTypes,
    IStringCreationMethodResolver strings,
    INullableCreationMethodResolver nullables) : IMemberCalleeResolver
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ??
        throw new ArgumentNullException(nameof(nullableTypes));
    private readonly IStringCreationMethodResolver _strings = strings ?? throw new ArgumentNullException(nameof(strings));
    private readonly INullableCreationMethodResolver _nullables = nullables ??
        throw new ArgumentNullException(nameof(nullables));

    public MethodInstanceModel Resolve(MethodInstanceModel member)
    {
        ArgumentNullException.ThrowIfNull(member);
        if (member.Definition.Name != ".ctor")
        {
            return member;
        }
        if (member.DeclaringType.CanonicalName == "primitive:string")
        {
            return _strings.Resolve(member.Definition, offset: 0);
        }
        return _nullableTypes.Resolve(member.DeclaringType) is null ? member : _nullables.Resolve(member.DeclaringType);
    }
}
