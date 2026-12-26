// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// The runtime allocates an array with lower bounds for two things only: a constructor of an array type that takes them,
// T[*]'s included, called in IL or through an unsafe accessor, and the intrinsic Array.CreateInstance and
// Array.CreateInstanceFromArrayType call with lower bounds. A clone has the bounds of the array it copies, and a host
// passes only vectors in.
internal sealed class BoundedArrayCreationFinder : IBoundedArrayCreationFinder
{
    public bool Finds(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return program.MethodInstances.Values.Any(static method =>
                method.Definition.Name == "InternalCreateBoundedInstance" && method.DeclaringType.FullName == "System.Array") ||
            program.Methods.Values.Concat(program.ConstructedMethods.Values).Any(static body =>
                body.Body.Instructions.Any(static instruction =>
                    instruction.Operation == CilOperation.NewBoundedRectangularArray));
    }
}
