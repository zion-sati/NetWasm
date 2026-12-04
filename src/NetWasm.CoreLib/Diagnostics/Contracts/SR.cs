// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.Diagnostics.Contracts
{
    internal static class SR
    {
        internal static string Arg_EnumIllegalVal => global::System.SR.UsingResourceKeys() ? "Arg_EnumIllegalVal" : "Illegal enum value: {0}.";
        internal static string Argument_ToExclusiveLessThanFromExclusive => global::System.SR.UsingResourceKeys() ? "Argument_ToExclusiveLessThanFromExclusive" : "fromInclusive must be less than or equal to toExclusive.";
        internal static string MustUseCCRewrite => global::System.SR.UsingResourceKeys() ? "MustUseCCRewrite" : "An assembly (probably \"{1}\") must be rewritten using the code contracts binary rewriter (CCRewrite) because it is calling Contract.{0} and the CONTRACTS_FULL symbol is defined.  Remove any explicit definitions of the CONTRACTS_FULL symbol from your project and rebuild.  CCRewrite can be downloaded from https://go.microsoft.com/fwlink/?LinkID=169180. \\r\\nAfter the rewriter is installed, it can be enabled in Visual Studio from the project's Properties page on the Code Contracts pane.  Ensure that \"Perform Runtime Contract Checking\" is enabled, which will define CONTRACTS_FULL.";

        internal static string Format(string format, object? arg0) =>
            global::System.SR.Format(format, arg0);

        internal static string Format(string format, object? arg0, object? arg1) =>
            global::System.SR.Format(format, arg0, arg1);

        internal static string Format(string format, object? arg0, object? arg1, object? arg2) =>
            global::System.SR.Format(format, arg0, arg1, arg2);
    }
}
