// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.GenericConstraints;

namespace NetWasm.Compiler.Analysis;

// The validator that fails a compile over an instantiation breaking its constraints, asked instead whether it would.
internal sealed class ClosedGenericConstraintClassifier(IClosedGenericConstraintValidator validator)
    : IClosedGenericConstraintClassifier
{
    private readonly IClosedGenericConstraintValidator _validator = validator ?? throw new ArgumentNullException(nameof(validator));

    public bool Satisfies(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        try
        {
            _validator.Validate(type);
            return true;
        }
        catch (CompilerException)
        {
            return false;
        }
    }
}
