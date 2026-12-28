// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IIterationLimitReader
{
    // The most iterations a loop runs that counts up by one, whose test starts at the index and is where control enters it. Null
    // when the test is not one of a number below another as signed ints, or nothing is known of either.
    long? Read(int test);
}
