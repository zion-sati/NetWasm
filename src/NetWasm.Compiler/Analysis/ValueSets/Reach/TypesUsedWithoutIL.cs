// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// What the runtime does with a type that no instruction of the program shows.
//   Made: it makes objects of these.
//   ReflectedStatics: it reads and writes their static fields by descriptor, which runs their class constructors first.
internal sealed record TypesUsedWithoutIL(IReadOnlyCollection<CliTypeIdentity> Made, IReadOnlyCollection<CliTypeIdentity> ReflectedStatics);
