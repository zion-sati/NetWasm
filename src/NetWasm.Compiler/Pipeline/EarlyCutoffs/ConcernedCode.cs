// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The code of a program that has cases for types and needs one more for a type an edit adds, or another one for an override: methods,
/// and the virtual methods whose shared dispatch functions do. Answers are what those types answer, whichever code has the cases, and
/// Receivers those of the added types that objects can be of.
/// </summary>
internal sealed record ConcernedCode(ImmutableArray<WrittenMethod> Methods, ImmutableArray<MethodInstanceModel> Shared, ImmutableArray<AnsweredDeclaration> Answers,
    ImmutableArray<CliTypeIdentity> Receivers);
