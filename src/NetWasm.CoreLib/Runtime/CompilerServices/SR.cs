// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.Runtime.CompilerServices
{
    internal static class SR
    {
        internal static string InvalidOperation_HandleIsNotInitialized => global::System.SR.UsingResourceKeys() ? "InvalidOperation_HandleIsNotInitialized" : "Handle is not initialized.";
        internal static string ArgumentNull_Type => global::System.SR.UsingResourceKeys() ? "ArgumentNull_Type" : "Type cannot be null.";
        internal static string Argument_InvalidValue => global::System.SR.UsingResourceKeys() ? "Argument_InvalidValue" : "Value was invalid.";
        internal static string NotSupported_Type => global::System.SR.UsingResourceKeys() ? "NotSupported_Type" : "Type is not supported.";
        internal static string Acc_CreateGeneric => global::System.SR.UsingResourceKeys() ? "Acc_CreateGeneric" : "Cannot create a type for which Type.ContainsGenericParameters is true.";
        internal static string Acc_CreateAbst => global::System.SR.UsingResourceKeys() ? "Acc_CreateAbst" : "Cannot create an abstract class.";
        internal static string Argument_NoUninitializedStrings => global::System.SR.UsingResourceKeys() ? "Argument_NoUninitializedStrings" : "Uninitialized Strings cannot be created.";
        internal static string NotSupported_ByRefLike => global::System.SR.UsingResourceKeys() ? "NotSupported_ByRefLike" : "Cannot create boxed ByRef-like values.";
        // NetWasm: the type was never named or allocated by the compiled program.
        internal static string PlatformNotSupported_UninitializedObject => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_UninitializedObject" : "GetUninitializedObject can only create types that the compiled program names or allocates.";
        internal static string Arg_EnumIllegalVal => global::System.SR.UsingResourceKeys() ? "Arg_EnumIllegalVal" : "Illegal enum value: {0}.";
        internal static string AssertionFailed => global::System.SR.UsingResourceKeys() ? "AssertionFailed" : "Assertion failed.";
        internal static string AssertionFailed_Cnd => global::System.SR.UsingResourceKeys() ? "AssertionFailed_Cnd" : "Assertion failed: {0}";
        internal static string AssumptionFailed => global::System.SR.UsingResourceKeys() ? "AssumptionFailed" : "Assumption failed.";
        internal static string AssumptionFailed_Cnd => global::System.SR.UsingResourceKeys() ? "AssumptionFailed_Cnd" : "Assumption failed: {0}";
        internal static string InvariantFailed => global::System.SR.UsingResourceKeys() ? "InvariantFailed" : "Invariant failed.";
        internal static string InvariantFailed_Cnd => global::System.SR.UsingResourceKeys() ? "InvariantFailed_Cnd" : "Invariant failed: {0}";
        internal static string PostconditionFailed => global::System.SR.UsingResourceKeys() ? "PostconditionFailed" : "Postcondition failed.";
        internal static string PostconditionFailed_Cnd => global::System.SR.UsingResourceKeys() ? "PostconditionFailed_Cnd" : "Postcondition failed: {0}";
        internal static string PostconditionOnExceptionFailed => global::System.SR.UsingResourceKeys() ? "PostconditionOnExceptionFailed" : "Postcondition failed after throwing an exception.";
        internal static string PostconditionOnExceptionFailed_Cnd => global::System.SR.UsingResourceKeys() ? "PostconditionOnExceptionFailed_Cnd" : "Postcondition failed after throwing an exception: {0}";
        internal static string PreconditionFailed => global::System.SR.UsingResourceKeys() ? "PreconditionFailed" : "Precondition failed.";
        internal static string PreconditionFailed_Cnd => global::System.SR.UsingResourceKeys() ? "PreconditionFailed_Cnd" : "Precondition failed: {0}";

        // NetWasm strings for its dynamic call site boundaries.
        internal static string PlatformNotSupported_CallSiteCreation => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_CallSiteCreation" : "NetWasm has no dynamic language runtime, so dynamic call sites cannot be created.";
        internal static string PlatformNotSupported_CallSiteUpdate => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_CallSiteUpdate" : "NetWasm has no dynamic language runtime, so dynamic call sites have no update delegate.";
        internal static string Arg_SwitchExpressionException => global::System.SR.UsingResourceKeys() ? "Arg_SwitchExpressionException" : "Non-exhaustive switch expression failed to match its input.";
        internal static string RuntimeWrappedException => global::System.SR.UsingResourceKeys() ? "RuntimeWrappedException" : "An object that does not derive from System.Exception has been wrapped in a RuntimeWrappedException.";
        internal static string SwitchExpressionException_UnmatchedValue => global::System.SR.UsingResourceKeys() ? "SwitchExpressionException_UnmatchedValue" : "Unmatched value was {0}.";

        internal static string Format(string format, object? arg0) =>
            global::System.SR.Format(format, arg0);

        internal static string Format(string format, object? arg0, object? arg1) =>
            global::System.SR.Format(format, arg0, arg1);

        internal static string Format(string format, object? arg0, object? arg1, object? arg2) =>
            global::System.SR.Format(format, arg0, arg1, arg2);
    }
}
