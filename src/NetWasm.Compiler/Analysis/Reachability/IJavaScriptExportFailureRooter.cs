// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability;

// An export gives a JSException's JavaScript error back to JavaScript (JavaScriptConversion.ExportFailure). Only a
// program that builds a JSException holding an error has one to give back: one that reaches JSException's error
// constructor, which a failed import and an Error crossing as a value call. So the offer is rooted once the program has
// both that constructor and a JavaScript export boundary, whichever the closure reaches first. Each is a flag set once,
// so the rule is monotone, never rescans, and costs one comparison per reached method.
internal interface IJavaScriptExportFailureRooter
{
    void Root(ReachabilitySession session);
}
