// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Inlining;

// The inlining limits the optimizer gives Binaryen, which the module encoder's inlining hints keep to as well, since a
// function-level hint inlines past them.
public static class BinaryenInliningLimits
{
    // In Binaryen's size measure, the expressions of a function's body: the most a function with one caller may have
    // for Binaryen to inline it at O3 and Oz (--one-caller-inline-max-function-size). At 1,000 a routine of a few
    // hundred instructions, such as an image encoder's row filter, still joins its one caller, where it ran faster; the
    // decoder and encoder loops this limit is for are larger, and a limit of 2,000 gave back half of their gain.
    public const int OneCallerMaxFunctionSize = 1000;
}
