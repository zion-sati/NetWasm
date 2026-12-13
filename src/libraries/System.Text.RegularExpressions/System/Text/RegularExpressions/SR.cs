// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Text.RegularExpressions
{
    // Invariant resource projection from the pinned System.Text.RegularExpressions resource set.
    // NetWasm does not deploy satellite resource assemblies.
    internal static class SR
    {
        private static readonly bool s_usingResourceKeys = GetUsingResourceKeysSwitchValue();

        // This method is a target of ILLink substitution.
        private static bool GetUsingResourceKeysSwitchValue() => AppContext.TryGetSwitch("System.Resources.UseSystemResourceKeys", out bool usingResourceKeys) ? usingResourceKeys : false;

        // This method is used to decide if we need to append the exception message parameters to the message when calling SR.Format.
        // by default it returns the value of System.Resources.UseSystemResourceKeys AppContext switch or false if not specified.
        // Native code generators can replace the value this returns based on user input at the time of native code generation.
        // The trimming tools are also capable of replacing the value of this method when the application is being trimmed.
        internal static bool UsingResourceKeys() => s_usingResourceKeys;

        internal static string Format(string resourceFormat, object? p1)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1);
            }

            return string.Format(resourceFormat, p1);
        }

        internal static string Format(string resourceFormat, object? p1, object? p2)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1, p2);
            }

            return string.Format(resourceFormat, p1, p2);
        }

        internal static string Format(string resourceFormat, object? p1, object? p2, object? p3)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1, p2, p3);
            }

            return string.Format(resourceFormat, p1, p2, p3);
        }

        internal static string Format(string resourceFormat, params object?[]? args)
        {
            if (args != null)
            {
                if (UsingResourceKeys())
                {
                    return resourceFormat + ", " + string.Join(", ", args);
                }

                return string.Format(resourceFormat, args);
            }

            return resourceFormat;
        }

        internal static string Format(IFormatProvider? provider, string resourceFormat, object? p1)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1);
            }

            return string.Format(provider, resourceFormat, p1);
        }

        internal static string Format(IFormatProvider? provider, string resourceFormat, object? p1, object? p2)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1, p2);
            }

            return string.Format(provider, resourceFormat, p1, p2);
        }

        internal static string Format(IFormatProvider? provider, string resourceFormat, object? p1, object? p2, object? p3)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1, p2, p3);
            }

            return string.Format(provider, resourceFormat, p1, p2, p3);
        }

        internal static string Format(IFormatProvider? provider, string resourceFormat, params object?[]? args)
        {
            if (args != null)
            {
                if (UsingResourceKeys())
                {
                    return resourceFormat + ", " + string.Join(", ", args);
                }

                return string.Format(provider, resourceFormat, args);
            }

            return resourceFormat;
        }

        internal static string AlternationHasNamedCapture => UsingResourceKeys() ? "AlternationHasNamedCapture" : "Alternation conditions do not capture and cannot be named.";
        internal static string AlternationHasComment => UsingResourceKeys() ? "AlternationHasComment" : "Alternation conditions cannot be comments.";
        internal static string Arg_ArrayPlusOffTooSmall => UsingResourceKeys() ? "Arg_ArrayPlusOffTooSmall" : "Destination array is not long enough to copy all the items in the collection. Check array index and length.";
        internal static string ShorthandClassInCharacterRange => UsingResourceKeys() ? "ShorthandClassInCharacterRange" : "Cannot include class \\{0} in character range.";
        internal static string BeginIndexNotNegative => UsingResourceKeys() ? "BeginIndexNotNegative" : "Start index cannot be less than 0 or greater than input length.";
        internal static string QuantifierOrCaptureGroupOutOfRange => UsingResourceKeys() ? "QuantifierOrCaptureGroupOutOfRange" : "Quantifier and capture group numbers must be less than or equal to Int32.MaxValue.";
        internal static string CaptureGroupOfZero => UsingResourceKeys() ? "CaptureGroupOfZero" : "Capture number cannot be zero.";
        internal static string CountTooSmall => UsingResourceKeys() ? "CountTooSmall" : "Count cannot be less than -1.";
        internal static string EnumNotStarted => UsingResourceKeys() ? "EnumNotStarted" : "Enumeration has either not started or has already finished.";
        internal static string AlternationHasMalformedCondition => UsingResourceKeys() ? "AlternationHasMalformedCondition" : "Illegal conditional (?(...)) expression.";
        internal static string IllegalDefaultRegexMatchTimeoutInAppDomain => UsingResourceKeys() ? "IllegalDefaultRegexMatchTimeoutInAppDomain" : "AppDomain data '{0}' contains the invalid value or object '{1}' for specifying a default matching timeout for System.Text.RegularExpressions.Regex.";
        internal static string UnescapedEndingBackslash => UsingResourceKeys() ? "UnescapedEndingBackslash" : "Illegal \\ at end of pattern.";
        internal static string ReversedQuantifierRange => UsingResourceKeys() ? "ReversedQuantifierRange" : "Illegal {x,y} with x > y.";
        internal static string InvalidUnicodePropertyEscape => UsingResourceKeys() ? "InvalidUnicodePropertyEscape" : "Incomplete \\p{X} character escape.";
        internal static string CaptureGroupNameInvalid => UsingResourceKeys() ? "CaptureGroupNameInvalid" : "Invalid group name: Group names must begin with a word character.";
        internal static string LengthNotNegative => UsingResourceKeys() ? "LengthNotNegative" : "Length cannot be less than 0 or exceed input length.";
        internal static string MalformedNamedReference => UsingResourceKeys() ? "MalformedNamedReference" : "Malformed \\k<...> named back reference.";
        internal static string AlternationHasMalformedReference => UsingResourceKeys() ? "AlternationHasMalformedReference" : "Conditional alternation is missing a closing parenthesis after the group number {0}.";
        internal static string MalformedUnicodePropertyEscape => UsingResourceKeys() ? "MalformedUnicodePropertyEscape" : "Malformed \\p{X} character escape.";
        internal static string MakeException => UsingResourceKeys() ? "MakeException" : "Invalid pattern '{0}' at offset {1}. {2}";
        internal static string MissingControlCharacter => UsingResourceKeys() ? "MissingControlCharacter" : "Missing control character.";
        internal static string NestedQuantifiersNotParenthesized => UsingResourceKeys() ? "NestedQuantifiersNotParenthesized" : "Nested quantifier '{0}'.";
        internal static string NoResultOnFailed => UsingResourceKeys() ? "NoResultOnFailed" : "Result cannot be called on a failed Match.";
        internal static string NotSupported_NonBacktrackingConflictingExpression => UsingResourceKeys() ? "NotSupported_NonBacktrackingConflictingExpression" : "RegexOptions.NonBacktracking is not supported in conjunction with expressions containing: '{0}'.";
        internal static string NotSupported_NonBacktrackingUnsafeSize => UsingResourceKeys() ? "NotSupported_NonBacktrackingUnsafeSize" : "The specified pattern with RegexOptions.NonBacktracking could result in an automata as large as '{0}' nodes, which is larger than the configured limit of '{1}'.";
        internal static string InsufficientClosingParentheses => UsingResourceKeys() ? "InsufficientClosingParentheses" : "Not enough )'s.";
        internal static string NotSupported_ReadOnlyCollection => UsingResourceKeys() ? "NotSupported_ReadOnlyCollection" : "Collection is read-only.";
        internal static string PlatformNotSupported_CompileToAssembly => UsingResourceKeys() ? "PlatformNotSupported_CompileToAssembly" : "This platform does not support writing compiled regular expressions to an assembly. Use GeneratedRegexAttribute with the regular expression source generator instead.";
        internal static string QuantifierAfterNothing => UsingResourceKeys() ? "QuantifierAfterNothing" : "Quantifier '{0}' following nothing.";
        internal static string RegexMatchTimeoutException_Occurred => UsingResourceKeys() ? "RegexMatchTimeoutException_Occurred" : "The Regex engine has timed out while trying to match a pattern to an input string. This can occur for many reasons, including very large inputs or excessive backtracking caused by nested quantifiers, back-references and other factors.";
        internal static string ReversedCharacterRange => UsingResourceKeys() ? "ReversedCharacterRange" : "[x-y] range in reverse order.";
        internal static string ExclusionGroupNotLast => UsingResourceKeys() ? "ExclusionGroupNotLast" : "A subtraction must be the last element in a character class.";
        internal static string InsufficientOrInvalidHexDigits => UsingResourceKeys() ? "InsufficientOrInvalidHexDigits" : "Insufficient or invalid hexadecimal digits.";
        internal static string AlternationHasTooManyConditions => UsingResourceKeys() ? "AlternationHasTooManyConditions" : "Too many | in (?()|).";
        internal static string InsufficientOpeningParentheses => UsingResourceKeys() ? "InsufficientOpeningParentheses" : "Too many )'s.";
        internal static string UndefinedNumberedReference => UsingResourceKeys() ? "UndefinedNumberedReference" : "Reference to undefined group number {0}.";
        internal static string UndefinedNamedReference => UsingResourceKeys() ? "UndefinedNamedReference" : "Reference to undefined group name '{0}'.";
        internal static string AlternationHasUndefinedReference => UsingResourceKeys() ? "AlternationHasUndefinedReference" : "Conditional alternation refers to an undefined group number {0}.";
        internal static string UnrecognizedUnicodeProperty => UsingResourceKeys() ? "UnrecognizedUnicodeProperty" : "Unknown property '{0}'.";
        internal static string UnrecognizedControlCharacter => UsingResourceKeys() ? "UnrecognizedControlCharacter" : "Unrecognized control character.";
        internal static string UnrecognizedEscape => UsingResourceKeys() ? "UnrecognizedEscape" : "Unrecognized escape sequence \\{0}.";
        internal static string InvalidGroupingConstruct => UsingResourceKeys() ? "InvalidGroupingConstruct" : "Unrecognized grouping construct.";
        internal static string UnterminatedBracket => UsingResourceKeys() ? "UnterminatedBracket" : "Unterminated [] set.";
        internal static string UnterminatedComment => UsingResourceKeys() ? "UnterminatedComment" : "Unterminated (?#...) comment.";
        internal static string UsingSpanAPIsWithCompiledToAssembly => UsingResourceKeys() ? "UsingSpanAPIsWithCompiledToAssembly" : "Searching an input span using a pre-compiled Regex assembly is not supported. Please use the string overloads or use a newer Regex implementation.";
        internal static string ExpressionDescription_AtomicSubexpressions => UsingResourceKeys() ? "ExpressionDescription_AtomicSubexpressions" : "atomic subexpressions (?> pattern)";
        internal static string ExpressionDescription_Backreference => UsingResourceKeys() ? "ExpressionDescription_Backreference" : "backreference (\\ number)";
        internal static string ExpressionDescription_BalancingGroup => UsingResourceKeys() ? "ExpressionDescription_BalancingGroup" : "balancing group (?<name1-name2>subexpression) or (?'name1-name2' subexpression)";
        internal static string ExpressionDescription_Conditional => UsingResourceKeys() ? "ExpressionDescription_Conditional" : "captured group conditional (?( name ) yes-pattern | no-pattern ) or (?( number ) yes-pattern| no-pattern )";
        internal static string ExpressionDescription_ContiguousMatches => UsingResourceKeys() ? "ExpressionDescription_ContiguousMatches" : "contiguous matches (\\G)";
        internal static string ExpressionDescription_IfThenElse => UsingResourceKeys() ? "ExpressionDescription_IfThenElse" : "test conditional (?( test-pattern ) yes-pattern | no-pattern )";
        internal static string ExpressionDescription_NegativeLookaround => UsingResourceKeys() ? "ExpressionDescription_NegativeLookaround" : "negative lookahead (?! pattern) or negative lookbehind (?<! pattern)";
        internal static string ExpressionDescription_PositiveLookaround => UsingResourceKeys() ? "ExpressionDescription_PositiveLookaround" : "positive lookahead (?= pattern) or positive lookbehind (?<= pattern)";
    }
}
