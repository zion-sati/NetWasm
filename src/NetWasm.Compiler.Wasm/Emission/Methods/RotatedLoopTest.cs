// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The bottom test of a rotated loop with nothing to run between a continue and the test, which each of the loop's
// continues runs itself (StructuredControlFlowEmitter.EmitRotatedLoopContinue).
// A row of conditions that all lead to the test is laid out in a labeled block that ends the body, or with continues,
// depending on the rest of the method; its branches to that label are continues too.
//
// Branching to the test instead makes it one block that every continue and the body's end join, and Cranelift's
// register allocator gives each value one location where paths join: the location one arm leaves it in, which every
// other arm then moves it to. An encode loop whose rare escape path joined its byte-at-a-time path there moved five
// values between registers and stack slots on every byte of its common path. A continue that tests the condition
// itself branches straight back to the loop, as the body's end does, so the paths meet only at the loop's head.
//
// A continue that ends the body (its last region, or the last of an if arm that ends it) keeps branching to the test:
// the body's end reaches the test there anyway, so a copy makes no separate path, only copies that wasm-opt folds
// back into one join. A binary search whose two arms both ended the body got one if that yielded the condition for a
// single back edge, which cost a regex workload 0.7% of its instructions.
internal sealed record RotatedLoopTest(StructuredBlockOccurrence Condition, bool ContinueWhenConditionTrue);
