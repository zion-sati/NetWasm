// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.Transactions
{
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

        internal static string BadResourceManagerId => UsingResourceKeys() ? "BadResourceManagerId" :
            "Resource Manager Identifiers cannot be Guid.Empty.";
        internal static string CurrentDelegateSet => UsingResourceKeys() ? "CurrentDelegateSet" :
            "The delegate for an external current can only be set once.";
        internal static string DistributedNotSupported => UsingResourceKeys() ? "DistributedNotSupported" :
            "This platform does not support distributed transactions.";
        internal static string InvalidArgument => UsingResourceKeys() ? "InvalidArgument" :
            "The argument is invalid.";
        internal static string PromotionFailed => UsingResourceKeys() ? "PromotionFailed" :
            "There was an error promoting the transaction to a distributed transaction.";
        internal static string TransactionAborted => UsingResourceKeys() ? "TransactionAborted" :
            "The transaction has aborted.";
        internal static string TransactionIndoubt => UsingResourceKeys() ? "TransactionIndoubt" :
            "The transaction is in doubt.";
        internal static string TransactionManagerCommunicationException => UsingResourceKeys() ? "TransactionManagerCommunicationException" :
            "Communication with the underlying transaction manager has failed.";
        internal static string BadAsyncResult => UsingResourceKeys() ? "BadAsyncResult" : "The IAsyncResult parameter must be the same parameter returned by BeginCommit.";
        internal static string EsNotSupported => UsingResourceKeys() ? "EsNotSupported" : "Com+ Interop features cannot be supported.";
        internal static string PromoterTypeInvalid => UsingResourceKeys() ? "PromoterTypeInvalid" : "The specified PromoterType is invalid.";
        internal static string PromoterTypeUnrecognized => UsingResourceKeys() ? "PromoterTypeUnrecognized" : "There is a promotable enlistment for the transaction which has a PromoterType value that is not recognized by System.Transactions. {0}";
        internal static string CannotSetCurrent => UsingResourceKeys() ? "CannotSetCurrent" : "Current cannot be set directly when Com+ Interop is enabled.";
        internal static string TransactionScopeComplete => UsingResourceKeys() ? "TransactionScopeComplete" : "The current TransactionScope is already complete.";
        internal static string DistributedTxIDInTransactionException => UsingResourceKeys() ? "DistributedTxIDInTransactionException" : "{0} Distributed Transaction ID is {1}";
        internal static string EnlistmentStateException => UsingResourceKeys() ? "EnlistmentStateException" : "The operation is not valid for the current state of the enlistment.";
        internal static string TransactionAlreadyCompleted => UsingResourceKeys() ? "TransactionAlreadyCompleted" : "DependentTransaction.Complete or CommittableTransaction.Commit has already been called for this transaction.";
        internal static string TransactionStateException => UsingResourceKeys() ? "TransactionStateException" : "The operation is not valid for the state of the transaction.";
        internal static string InvalidRecoveryInformation => UsingResourceKeys() ? "InvalidRecoveryInformation" : "Transaction Manager in the Recovery Information does not match the configured transaction manager.";
        internal static string UnrecognizedRecoveryInformation => UsingResourceKeys() ? "UnrecognizedRecoveryInformation" : "The RecoveryInformation provided is not recognized by this version of System.Transactions.";
        internal static string AsyncFlowAndESInteropNotSupported => UsingResourceKeys() ? "AsyncFlowAndESInteropNotSupported" : "TransactionScope with TransactionScopeAsyncFlowOption.Enabled option is not supported when the TransactionScope is used within Enterprise Service context with Automatic or Full EnterpriseServicesInteropOption enabled in parent scope.";
        internal static string DisposeScope => UsingResourceKeys() ? "DisposeScope" : "The current TransactionScope is already complete. You should dispose the TransactionScope.";
        internal static string InternalError => UsingResourceKeys() ? "InternalError" : "Internal Error";
        internal static string InvalidScopeThread => UsingResourceKeys() ? "InvalidScopeThread" : "A TransactionScope must be disposed on the same thread that it was created.";
        internal static string TransactionScopeIncorrectCurrent => UsingResourceKeys() ? "TransactionScopeIncorrectCurrent" : "Transaction.Current has changed inside of the TransactionScope.";
        internal static string TransactionScopeInvalidNesting => UsingResourceKeys() ? "TransactionScopeInvalidNesting" : "TransactionScope nested incorrectly.";
        internal static string TransactionScopeIsolationLevelDifferentFromTransaction => UsingResourceKeys() ? "TransactionScopeIsolationLevelDifferentFromTransaction" : "The transaction specified for TransactionScope has a different IsolationLevel than the value requested for the scope.";
        internal static string TransactionScopeTimerObjectInvalid => UsingResourceKeys() ? "TransactionScopeTimerObjectInvalid" : "TransactionScope timer object is invalid.";
        internal static string CannotPromoteSnapshot => UsingResourceKeys() ? "CannotPromoteSnapshot" : "Transactions with IsolationLevel Snapshot cannot be promoted.";
        internal static string InvalidIPromotableSinglePhaseNotificationSpecified => UsingResourceKeys() ? "InvalidIPromotableSinglePhaseNotificationSpecified" : "The specified IPromotableSinglePhaseNotification is not the same as the one provided to EnlistPromotableSinglePhase.";
        internal static string PromotedReturnedInvalidValue => UsingResourceKeys() ? "PromotedReturnedInvalidValue" : "The Promote method returned an invalid value for the distributed transaction.";
        internal static string PromotedTransactionExists => UsingResourceKeys() ? "PromotedTransactionExists" : "The transaction returned from Promote already exists as a distributed transaction.";
        internal static string TooLate => UsingResourceKeys() ? "TooLate" : "It is too late to add enlistments to this transaction.";
        internal static string TraceTransactionTimeout => UsingResourceKeys() ? "TraceTransactionTimeout" : "Transaction Timeout";
        internal static string UnexpectedFailureOfThreadPool => UsingResourceKeys() ? "UnexpectedFailureOfThreadPool" : "There was an unexpected failure of QueueUserWorkItem.";
        internal static string UnexpectedTimerFailure => UsingResourceKeys() ? "UnexpectedTimerFailure" : "There was an unexpected failure of a timer.";
        internal static string VolEnlistNoRecoveryInfo => UsingResourceKeys() ? "VolEnlistNoRecoveryInfo" : "Volatile enlistments do not generate recovery information.";
    }
}
