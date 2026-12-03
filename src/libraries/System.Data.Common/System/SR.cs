// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Data.Common uses, from its Strings.resx at dotnet/runtime 811225a4, plus the NetWasm_ messages
// of NetWasm's adaptations.

namespace System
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

        internal static string ADP_CollectionIndexInt32 => UsingResourceKeys() ? "ADP_CollectionIndexInt32" : "Invalid index {0} for this {1} with Count={2}.";
        internal static string ADP_CollectionIndexString => UsingResourceKeys() ? "ADP_CollectionIndexString" : "An {0} with {1} '{2}' is not contained by this {3}.";
        internal static string ADP_CollectionInvalidType => UsingResourceKeys() ? "ADP_CollectionInvalidType" : "The {0} only accepts non-null {1} type objects, not {2} objects.";
        internal static string ADP_CollectionIsNotParent => UsingResourceKeys() ? "ADP_CollectionIsNotParent" : "The {0} is already contained by another {1}.";
        internal static string ADP_CollectionNullValue => UsingResourceKeys() ? "ADP_CollectionNullValue" : "The {0} only accepts non-null {1} type objects.";
        internal static string ADP_CollectionRemoveInvalidObject => UsingResourceKeys() ? "ADP_CollectionRemoveInvalidObject" : "Attempted to remove an {0} that is not contained by this {1}.";
        internal static string ADP_CollectionUniqueValue => UsingResourceKeys() ? "ADP_CollectionUniqueValue" : "The {0}.{1} is required to be unique, '{2}' already exists in the collection.";
        internal static string ADP_ColumnSchemaExpression => UsingResourceKeys() ? "ADP_ColumnSchemaExpression" : "The column mapping from SourceColumn '{0}' failed because the DataColumn '{1}' is a computed column.";
        internal static string ADP_ColumnSchemaMismatch => UsingResourceKeys() ? "ADP_ColumnSchemaMismatch" : "Inconvertible type mismatch between SourceColumn '{0}' of {1} and the DataColumn '{2}' of {3}.";
        internal static string ADP_ColumnSchemaMissing1 => UsingResourceKeys() ? "ADP_ColumnSchemaMissing1" : "Missing the DataColumn '{0}' for the SourceColumn '{2}'.";
        internal static string ADP_ColumnSchemaMissing2 => UsingResourceKeys() ? "ADP_ColumnSchemaMissing2" : "Missing the DataColumn '{0}' in the DataTable '{1}' for the SourceColumn '{2}'.";
        internal static string ADP_ConnectionRequired_Batch => UsingResourceKeys() ? "ADP_ConnectionRequired_Batch" : "Update requires a connection object.  The Connection property has not been initialized.";
        internal static string ADP_ConnectionRequired_Clone => UsingResourceKeys() ? "ADP_ConnectionRequired_Clone" : "Update requires the command clone to have a connection object. The Connection property of the command clone has not been initialized.";
        internal static string ADP_ConnectionRequired_Delete => UsingResourceKeys() ? "ADP_ConnectionRequired_Delete" : "Update requires the DeleteCommand to have a connection object. The Connection property of the DeleteCommand has not been initialized.";
        internal static string ADP_ConnectionRequired_Insert => UsingResourceKeys() ? "ADP_ConnectionRequired_Insert" : "Update requires the InsertCommand to have a connection object. The Connection property of the InsertCommand has not been initialized.";
        internal static string ADP_ConnectionRequired_Update => UsingResourceKeys() ? "ADP_ConnectionRequired_Update" : "Update requires the UpdateCommand to have a connection object. The Connection property of the UpdateCommand has not been initialized.";
        internal static string ADP_ConnectionStateMsg => UsingResourceKeys() ? "ADP_ConnectionStateMsg" : "The connection's current state: {0}.";
        internal static string ADP_ConnectionStateMsg_Closed => UsingResourceKeys() ? "ADP_ConnectionStateMsg_Closed" : "The connection's current state is closed.";
        internal static string ADP_ConnectionStateMsg_Connecting => UsingResourceKeys() ? "ADP_ConnectionStateMsg_Connecting" : "The connection's current state is connecting.";
        internal static string ADP_ConnectionStateMsg_Open => UsingResourceKeys() ? "ADP_ConnectionStateMsg_Open" : "The connection's current state is open.";
        internal static string ADP_ConnectionStateMsg_OpenExecuting => UsingResourceKeys() ? "ADP_ConnectionStateMsg_OpenExecuting" : "The connection's current state is executing.";
        internal static string ADP_ConnectionStateMsg_OpenFetching => UsingResourceKeys() ? "ADP_ConnectionStateMsg_OpenFetching" : "The connection's current state is fetching.";
        internal static string ADP_ConnectionStringSyntax => UsingResourceKeys() ? "ADP_ConnectionStringSyntax" : "Format of the initialization string does not conform to specification starting at index {0}.";
        internal static string ADP_DBConcurrencyExceptionMessage => UsingResourceKeys() ? "ADP_DBConcurrencyExceptionMessage" : "DB concurrency violation.";
        internal static string ADP_DataReaderClosed => UsingResourceKeys() ? "ADP_DataReaderClosed" : "Invalid attempt to call {0} when reader is closed.";
        internal static string ADP_DbProviderFactories_InvariantNameNotFound => UsingResourceKeys() ? "ADP_DbProviderFactories_InvariantNameNotFound" : "The specified invariant name '{0}' wasn't found in the list of registered .NET Data Providers.";
        internal static string ADP_DynamicSQLJoinUnsupported => UsingResourceKeys() ? "ADP_DynamicSQLJoinUnsupported" : "Dynamic SQL generation is not supported against multiple base tables.";
        internal static string ADP_DynamicSQLNestedQuote => UsingResourceKeys() ? "ADP_DynamicSQLNestedQuote" : "Dynamic SQL generation not supported against table names '{0}' that contain the QuotePrefix or QuoteSuffix character '{1}'.";
        internal static string ADP_DynamicSQLNoKeyInfoDelete => UsingResourceKeys() ? "ADP_DynamicSQLNoKeyInfoDelete" : "Dynamic SQL generation for the DeleteCommand is not supported against a SelectCommand that does not return any key column information.";
        internal static string ADP_DynamicSQLNoKeyInfoRowVersionDelete => UsingResourceKeys() ? "ADP_DynamicSQLNoKeyInfoRowVersionDelete" : "Dynamic SQL generation for the DeleteCommand is not supported against a SelectCommand that does not contain a row version column.";
        internal static string ADP_DynamicSQLNoKeyInfoRowVersionUpdate => UsingResourceKeys() ? "ADP_DynamicSQLNoKeyInfoRowVersionUpdate" : "Dynamic SQL generation for the UpdateCommand is not supported against a SelectCommand that does not contain a row version column.";
        internal static string ADP_DynamicSQLNoKeyInfoUpdate => UsingResourceKeys() ? "ADP_DynamicSQLNoKeyInfoUpdate" : "Dynamic SQL generation for the UpdateCommand is not supported against a SelectCommand that does not return any key column information.";
        internal static string ADP_DynamicSQLNoTableInfo => UsingResourceKeys() ? "ADP_DynamicSQLNoTableInfo" : "Dynamic SQL generation is not supported against a SelectCommand that does not return any base table information.";
        internal static string ADP_EmptyArray => UsingResourceKeys() ? "ADP_EmptyArray" : "Expecting non-empty array for '{0}' parameter.";
        internal static string ADP_EmptyString => UsingResourceKeys() ? "ADP_EmptyString" : "Expecting non-empty string for '{0}' parameter.";
        internal static string ADP_FillChapterAutoIncrement => UsingResourceKeys() ? "ADP_FillChapterAutoIncrement" : "Hierarchical chapter columns must map to an AutoIncrement DataColumn.";
        internal static string ADP_FillRequiresSourceTableName => UsingResourceKeys() ? "ADP_FillRequiresSourceTableName" : "Fill: expected a non-empty string for the SourceTable name.";
        internal static string ADP_FillSchemaRequiresSourceTableName => UsingResourceKeys() ? "ADP_FillSchemaRequiresSourceTableName" : "FillSchema: expected a non-empty string for the SourceTable name.";
        internal static string ADP_InternalProviderError => UsingResourceKeys() ? "ADP_InternalProviderError" : "Internal .NET Framework Data Provider error {0}.";
        internal static string ADP_InvalidConnectionOptionValue => UsingResourceKeys() ? "ADP_InvalidConnectionOptionValue" : "Invalid value for key '{0}'.";
        internal static string ADP_InvalidDestinationBufferIndex => UsingResourceKeys() ? "ADP_InvalidDestinationBufferIndex" : "Invalid destination buffer (size of {0}) offset: {1}";
        internal static string ADP_InvalidEnumerationValue => UsingResourceKeys() ? "ADP_InvalidEnumerationValue" : "The {0} enumeration value, {1}, is invalid.";
        internal static string ADP_InvalidKey => UsingResourceKeys() ? "ADP_InvalidKey" : "Invalid keyword, contain one or more of 'no characters', 'control characters', 'leading or trailing whitespace' or 'leading semicolons'.";
        internal static string ADP_InvalidMaxRecords => UsingResourceKeys() ? "ADP_InvalidMaxRecords" : "The MaxRecords value of {0} is invalid; the value must be >= 0.";
        internal static string ADP_InvalidMultipartName => UsingResourceKeys() ? "ADP_InvalidMultipartName" : "{0} '{1}'.";
        internal static string ADP_InvalidMultipartNameQuoteUsage => UsingResourceKeys() ? "ADP_InvalidMultipartNameQuoteUsage" : "{0} '{1}', incorrect usage of quotes.";
        internal static string ADP_InvalidMultipartNameToManyParts => UsingResourceKeys() ? "ADP_InvalidMultipartNameToManyParts" : "{0} '{1}', the current limit of '{2}' is insufficient.";
        internal static string ADP_InvalidSeekOrigin => UsingResourceKeys() ? "ADP_InvalidSeekOrigin" : "Specified SeekOrigin value is invalid.";
        internal static string ADP_InvalidSourceBufferIndex => UsingResourceKeys() ? "ADP_InvalidSourceBufferIndex" : "Invalid source buffer (size of {0}) offset: {1}";
        internal static string ADP_InvalidSourceColumn => UsingResourceKeys() ? "ADP_InvalidSourceColumn" : "SourceColumn is required to be a non-empty string.";
        internal static string ADP_InvalidSourceTable => UsingResourceKeys() ? "ADP_InvalidSourceTable" : "SourceTable is required to be a non-empty string";
        internal static string ADP_InvalidStartRecord => UsingResourceKeys() ? "ADP_InvalidStartRecord" : "The StartRecord value of {0} is invalid; the value must be >= 0.";
        internal static string ADP_InvalidValue => UsingResourceKeys() ? "ADP_InvalidValue" : "The value contains embedded nulls (\\\\u0000).";
        internal static string ADP_KeywordNotSupported => UsingResourceKeys() ? "ADP_KeywordNotSupported" : "Keyword not supported: '{0}'.";
        internal static string ADP_MissingColumnMapping => UsingResourceKeys() ? "ADP_MissingColumnMapping" : "Missing SourceColumn mapping for '{0}'.";
        internal static string ADP_MissingDataReaderFieldType => UsingResourceKeys() ? "ADP_MissingDataReaderFieldType" : "DataReader.GetFieldType({0}) returned null.";
        internal static string ADP_MissingSelectCommand => UsingResourceKeys() ? "ADP_MissingSelectCommand" : "The SelectCommand property has not been initialized before calling '{0}'.";
        internal static string ADP_MissingSourceCommand => UsingResourceKeys() ? "ADP_MissingSourceCommand" : "The DataAdapter.SelectCommand property needs to be initialized.";
        internal static string ADP_MissingSourceCommandConnection => UsingResourceKeys() ? "ADP_MissingSourceCommandConnection" : "The DataAdapter.SelectCommand.Connection property needs to be initialized;";
        internal static string ADP_MissingTableMapping => UsingResourceKeys() ? "ADP_MissingTableMapping" : "Missing SourceTable mapping: '{0}'";
        internal static string ADP_MissingTableMappingDestination => UsingResourceKeys() ? "ADP_MissingTableMappingDestination" : "Missing TableMapping when TableMapping.DataSetTable='{0}'.";
        internal static string ADP_MissingTableSchema => UsingResourceKeys() ? "ADP_MissingTableSchema" : "Missing the '{0}' DataTable for the '{1}' SourceTable.";
        internal static string ADP_NoQuoteChange => UsingResourceKeys() ? "ADP_NoQuoteChange" : "The QuotePrefix and QuoteSuffix properties cannot be changed once an Insert, Update, or Delete command has been generated.";
        internal static string ADP_NotSupportedEnumerationValue => UsingResourceKeys() ? "ADP_NotSupportedEnumerationValue" : "The {0} enumeration value, {1}, is not supported by the {2} method.";
        internal static string ADP_OnlyOneTableForStartRecordOrMaxRecords => UsingResourceKeys() ? "ADP_OnlyOneTableForStartRecordOrMaxRecords" : "Only specify one item in the dataTables array when using non-zero values for startRecords or maxRecords.";
        internal static string ADP_OpenConnectionRequired_Clone => UsingResourceKeys() ? "ADP_OpenConnectionRequired_Clone" : "Update requires the updating command to have an open connection object. {1}";
        internal static string ADP_OpenConnectionRequired_Delete => UsingResourceKeys() ? "ADP_OpenConnectionRequired_Delete" : "Update requires the {0}Command to have an open connection object. {1}";
        internal static string ADP_OpenConnectionRequired_Insert => UsingResourceKeys() ? "ADP_OpenConnectionRequired_Insert" : "Update requires the {0}Command to have an open connection object. {1}";
        internal static string ADP_OpenConnectionRequired_Update => UsingResourceKeys() ? "ADP_OpenConnectionRequired_Update" : "Update requires the {0}Command to have an open connection object. {1}";
        internal static string ADP_ResultsNotAllowedDuringBatch => UsingResourceKeys() ? "ADP_ResultsNotAllowedDuringBatch" : "When batching, the command's UpdatedRowSource property value of UpdateRowSource.FirstReturnedRecord or UpdateRowSource.Both is invalid.";
        internal static string ADP_RowUpdatedErrors => UsingResourceKeys() ? "ADP_RowUpdatedErrors" : "RowUpdatedEvent: Errors occurred; no additional is information available.";
        internal static string ADP_RowUpdatingErrors => UsingResourceKeys() ? "ADP_RowUpdatingErrors" : "RowUpdatingEvent: Errors occurred; no additional is information available.";
        internal static string ADP_StreamClosed => UsingResourceKeys() ? "ADP_StreamClosed" : "Invalid attempt to {0} when stream is closed.";
        internal static string ADP_UnwantedStatementType => UsingResourceKeys() ? "ADP_UnwantedStatementType" : "The StatementType {0} is not expected here.";
        internal static string ADP_UpdateConcurrencyViolation_Batch => UsingResourceKeys() ? "ADP_UpdateConcurrencyViolation_Batch" : "Concurrency violation: the batched command affected {0} of the expected {1} records.";
        internal static string ADP_UpdateConcurrencyViolation_Delete => UsingResourceKeys() ? "ADP_UpdateConcurrencyViolation_Delete" : "Concurrency violation: the DeleteCommand affected {0} of the expected {1} records.";
        internal static string ADP_UpdateConcurrencyViolation_Update => UsingResourceKeys() ? "ADP_UpdateConcurrencyViolation_Update" : "Concurrency violation: the UpdateCommand affected {0} of the expected {1} records.";
        internal static string ADP_UpdateMismatchRowTable => UsingResourceKeys() ? "ADP_UpdateMismatchRowTable" : "DataRow[{0}] is from a different DataTable than DataRow[0].";
        internal static string ADP_UpdateRequiresCommandClone => UsingResourceKeys() ? "ADP_UpdateRequiresCommandClone" : "Update requires the command clone to be valid.";
        internal static string ADP_UpdateRequiresCommandDelete => UsingResourceKeys() ? "ADP_UpdateRequiresCommandDelete" : "Update requires a valid DeleteCommand when passed DataRow collection with deleted rows.";
        internal static string ADP_UpdateRequiresCommandInsert => UsingResourceKeys() ? "ADP_UpdateRequiresCommandInsert" : "Update requires a valid InsertCommand when passed DataRow collection with new rows.";
        internal static string ADP_UpdateRequiresCommandSelect => UsingResourceKeys() ? "ADP_UpdateRequiresCommandSelect" : "Auto SQL generation during Update requires a valid SelectCommand.";
        internal static string ADP_UpdateRequiresCommandUpdate => UsingResourceKeys() ? "ADP_UpdateRequiresCommandUpdate" : "Update requires a valid UpdateCommand when passed DataRow collection with modified rows.";
        internal static string ADP_UpdateRequiresSourceTable => UsingResourceKeys() ? "ADP_UpdateRequiresSourceTable" : "Update unable to find TableMapping['{0}'] or DataTable '{0}'.";
        internal static string ADP_UpdateRequiresSourceTableName => UsingResourceKeys() ? "ADP_UpdateRequiresSourceTableName" : "Update: expected a non-empty SourceTable name. Table: '{0}'.";
        internal static string Batch_NotSupportedOnDataSourceBatch => UsingResourceKeys() ? "Batch_NotSupportedOnDataSourceBatch" : "Connection and transaction access is not supported on batches created from DbDataSource.";
        internal static string Command_NotSupportedOnDataSourceCommand => UsingResourceKeys() ? "Command_NotSupportedOnDataSourceCommand" : "Connection and transaction access is not supported on commands created from DbDataSource.";
        internal static string DataColumn_AutoIncrementAndDefaultValue => UsingResourceKeys() ? "DataColumn_AutoIncrementAndDefaultValue" : "Cannot set AutoIncrement property for a column with DefaultValue set.";
        internal static string DataColumn_AutoIncrementAndExpression => UsingResourceKeys() ? "DataColumn_AutoIncrementAndExpression" : "Cannot set AutoIncrement property for a computed column.";
        internal static string DataColumn_AutoIncrementCannotSetIfHasData => UsingResourceKeys() ? "DataColumn_AutoIncrementCannotSetIfHasData" : "Cannot change AutoIncrement of a DataColumn with type '{0}' once it has data.";
        internal static string DataColumn_AutoIncrementSeed => UsingResourceKeys() ? "DataColumn_AutoIncrementSeed" : "AutoIncrementStep must be a non-zero value.";
        internal static string DataColumn_CannotChangeNamespace => UsingResourceKeys() ? "DataColumn_CannotChangeNamespace" : "Cannot change the Column '{0}' property Namespace. The Column is SimpleContent.";
        internal static string DataColumn_CannotSetDateTimeModeForNonDateTimeColumns => UsingResourceKeys() ? "DataColumn_CannotSetDateTimeModeForNonDateTimeColumns" : "The DateTimeMode can be set only on DataColumns of type DateTime.";
        internal static string DataColumn_CannotSetMaxLength => UsingResourceKeys() ? "DataColumn_CannotSetMaxLength" : "Cannot set Column '{0}' property MaxLength to '{1}'. There is at least one string in the table longer than the new limit.";
        internal static string DataColumn_CannotSetMaxLength2 => UsingResourceKeys() ? "DataColumn_CannotSetMaxLength2" : "Cannot set Column '{0}' property MaxLength. The Column is SimpleContent.";
        internal static string DataColumn_CannotSetToNull => UsingResourceKeys() ? "DataColumn_CannotSetToNull" : "Cannot set Column '{0}' to be null. Please use DBNull instead.";
        internal static string DataColumn_CannotSimpleContent => UsingResourceKeys() ? "DataColumn_CannotSimpleContent" : "Cannot set Column '{0}' property MappingType to SimpleContent. The Column DataType is {1}.";
        internal static string DataColumn_CannotSimpleContentType => UsingResourceKeys() ? "DataColumn_CannotSimpleContentType" : "Cannot set Column '{0}' property DataType to {1}. The Column is SimpleContent.";
        internal static string DataColumn_ChangeDataType => UsingResourceKeys() ? "DataColumn_ChangeDataType" : "Cannot change DataType of a column once it has data.";
        internal static string DataColumn_DateTimeMode => UsingResourceKeys() ? "DataColumn_DateTimeMode" : "Cannot change DateTimeMode from '{0}' to '{1}' once the table has data.";
        internal static string DataColumn_DefaultValueAndAutoIncrement => UsingResourceKeys() ? "DataColumn_DefaultValueAndAutoIncrement" : "Cannot set a DefaultValue on an AutoIncrement column.";
        internal static string DataColumn_DefaultValueColumnDataType => UsingResourceKeys() ? "DataColumn_DefaultValueColumnDataType" : "The DefaultValue for column {0} is of type {1}, but the column is of type {2}.";
        internal static string DataColumn_DefaultValueDataType => UsingResourceKeys() ? "DataColumn_DefaultValueDataType" : "The DefaultValue for column {0} is of type {1} and cannot be converted to {2}.";
        internal static string DataColumn_DefaultValueDataType1 => UsingResourceKeys() ? "DataColumn_DefaultValueDataType1" : "The DefaultValue for the column is of type {0} and cannot be converted to {1}.";
        internal static string DataColumn_ExceedMaxLength => UsingResourceKeys() ? "DataColumn_ExceedMaxLength" : "Column '{0}' exceeds the MaxLength limit.";
        internal static string DataColumn_ExpressionAndConstraint => UsingResourceKeys() ? "DataColumn_ExpressionAndConstraint" : "Cannot set Expression property on column {0}, because it is a part of constraint '{1}'.";
        internal static string DataColumn_ExpressionAndReadOnly => UsingResourceKeys() ? "DataColumn_ExpressionAndReadOnly" : "Cannot set expression because column cannot be made ReadOnly.";
        internal static string DataColumn_ExpressionAndUnique => UsingResourceKeys() ? "DataColumn_ExpressionAndUnique" : "Cannot create an expression on a column that has AutoIncrement or Unique.";
        internal static string DataColumn_ExpressionCircular => UsingResourceKeys() ? "DataColumn_ExpressionCircular" : "Cannot set Expression property due to circular reference in the expression.";
        internal static string DataColumn_ExpressionInConstraint => UsingResourceKeys() ? "DataColumn_ExpressionInConstraint" : "Cannot create a constraint based on Expression column {0}.";
        internal static string DataColumn_HasToBeStringType => UsingResourceKeys() ? "DataColumn_HasToBeStringType" : "MaxLength applies to string data type only. You cannot set Column '{0}' property MaxLength to be non-negative number.";
        internal static string DataColumn_INullableUDTwithoutStaticNull => UsingResourceKeys() ? "DataColumn_INullableUDTwithoutStaticNull" : "Type '{0}' does not contain static Null property or field.";
        internal static string DataColumn_InvalidDataColumnMapping => UsingResourceKeys() ? "DataColumn_InvalidDataColumnMapping" : "DataColumn with type '{0}' is a complexType. Can not serialize value of a complex type as Attribute";
        internal static string DataColumn_LongerThanMaxLength => UsingResourceKeys() ? "DataColumn_LongerThanMaxLength" : "Cannot set column '{0}'. The value violates the MaxLength limit of this column.";
        internal static string DataColumn_NameRequired => UsingResourceKeys() ? "DataColumn_NameRequired" : "ColumnName is required when it is part of a DataTable.";
        internal static string DataColumn_NonUniqueValues => UsingResourceKeys() ? "DataColumn_NonUniqueValues" : "Column '{0}' contains non-unique values.";
        internal static string DataColumn_NotAllowDBNull => UsingResourceKeys() ? "DataColumn_NotAllowDBNull" : "Column '{0}' does not allow DBNull.Value.";
        internal static string DataColumn_NotInAnyTable => UsingResourceKeys() ? "DataColumn_NotInAnyTable" : "Column must belong to a table.";
        internal static string DataColumn_NotInTheTable => UsingResourceKeys() ? "DataColumn_NotInTheTable" : "Column '{0}' does not belong to table {1}.";
        internal static string DataColumn_NotInTheUnderlyingTable => UsingResourceKeys() ? "DataColumn_NotInTheUnderlyingTable" : "Column '{0}' does not belong to underlying table '{1}'.";
        internal static string DataColumn_NullDataType => UsingResourceKeys() ? "DataColumn_NullDataType" : "Column requires a valid DataType.";
        internal static string DataColumn_NullKeyValues => UsingResourceKeys() ? "DataColumn_NullKeyValues" : "Column '{0}' has null values in it.";
        internal static string DataColumn_NullValues => UsingResourceKeys() ? "DataColumn_NullValues" : "Column '{0}' does not allow nulls.";
        internal static string DataColumn_NullableTypesNotSupported => UsingResourceKeys() ? "DataColumn_NullableTypesNotSupported" : "DataSet does not support System.Nullable<>.";
        internal static string DataColumn_OrdinalExceedMaximum => UsingResourceKeys() ? "DataColumn_OrdinalExceedMaximum" : "Ordinal '{0}' exceeds the maximum number.";
        internal static string DataColumn_ReadOnly => UsingResourceKeys() ? "DataColumn_ReadOnly" : "Column '{0}' is read only.";
        internal static string DataColumn_ReadOnlyAndExpression => UsingResourceKeys() ? "DataColumn_ReadOnlyAndExpression" : "Cannot change ReadOnly property for the expression column.";
        internal static string DataColumn_SetAddedAndModifiedCalledOnNonUnchanged => UsingResourceKeys() ? "DataColumn_SetAddedAndModifiedCalledOnNonUnchanged" : "SetAdded and SetModified can only be called on DataRows with Unchanged DataRowState.";
        internal static string DataColumn_SetFailed => UsingResourceKeys() ? "DataColumn_SetFailed" : "Couldn't store <{0}> in {1} Column.  Expected type is {2}.";
        internal static string DataColumn_UDTImplementsIChangeTrackingButnotIRevertible => UsingResourceKeys() ? "DataColumn_UDTImplementsIChangeTrackingButnotIRevertible" : "Type '{0}' does not implement IRevertibleChangeTracking; therefore can not proceed with RejectChanges().";
        internal static string DataColumn_UniqueAndExpression => UsingResourceKeys() ? "DataColumn_UniqueAndExpression" : "Cannot change Unique property for the expression column.";
        internal static string DataColumns_Add1 => UsingResourceKeys() ? "DataColumns_Add1" : "Column '{0}' already belongs to this DataTable.";
        internal static string DataColumns_Add2 => UsingResourceKeys() ? "DataColumns_Add2" : "Column '{0}' already belongs to another DataTable.";
        internal static string DataColumns_Add3 => UsingResourceKeys() ? "DataColumns_Add3" : "Cannot have more than one SimpleContent columns in a DataTable.";
        internal static string DataColumns_Add4 => UsingResourceKeys() ? "DataColumns_Add4" : "Cannot add a SimpleContent column '{0}' to a table containing element columns or nested relations.";
        internal static string DataColumns_AddDuplicate => UsingResourceKeys() ? "DataColumns_AddDuplicate" : "A column named '{0}' already belongs to this DataTable.";
        internal static string DataColumns_AddDuplicate2 => UsingResourceKeys() ? "DataColumns_AddDuplicate2" : "Cannot add a column named '{0}': a nested table with the same name already belongs to this DataTable.";
        internal static string DataColumns_AddDuplicate3 => UsingResourceKeys() ? "DataColumns_AddDuplicate3" : "A column named '{0}' already belongs to this DataTable: cannot set a nested table name to the same name.";
        internal static string DataColumns_OutOfRange => UsingResourceKeys() ? "DataColumns_OutOfRange" : "Cannot find column {0}.";
        internal static string DataColumns_Remove => UsingResourceKeys() ? "DataColumns_Remove" : "Cannot remove a column that doesn't belong to this table.";
        internal static string DataColumns_RemoveChildKey => UsingResourceKeys() ? "DataColumns_RemoveChildKey" : "Cannot remove this column, because it is part of the parent key for relationship {0}.";
        internal static string DataColumns_RemoveConstraint => UsingResourceKeys() ? "DataColumns_RemoveConstraint" : "Cannot remove this column, because it is a part of the constraint {0} on the table {1}.";
        internal static string DataColumns_RemoveExpression => UsingResourceKeys() ? "DataColumns_RemoveExpression" : "Cannot remove this column, because it is part of an expression: {0} = {1}.";
        internal static string DataColumns_RemovePrimaryKey => UsingResourceKeys() ? "DataColumns_RemovePrimaryKey" : "Cannot remove this column, because it's part of the primary key.";
        internal static string DataConstraint_AddFailed => UsingResourceKeys() ? "DataConstraint_AddFailed" : "This constraint cannot be added since ForeignKey doesn't belong to table {0}.";
        internal static string DataConstraint_AddPrimaryKeyConstraint => UsingResourceKeys() ? "DataConstraint_AddPrimaryKeyConstraint" : "Cannot add primary key constraint since primary key is already set for the table.";
        internal static string DataConstraint_BadObjectPropertyAccess => UsingResourceKeys() ? "DataConstraint_BadObjectPropertyAccess" : "Property not accessible because '{0}'.";
        internal static string DataConstraint_CantAddConstraintToMultipleNestedTable => UsingResourceKeys() ? "DataConstraint_CantAddConstraintToMultipleNestedTable" : "Cannot add constraint to DataTable '{0}' which is a child table in two nested relations.";
        internal static string DataConstraint_CascadeDelete => UsingResourceKeys() ? "DataConstraint_CascadeDelete" : "Cannot delete this row because constraints are enforced on relation {0}, and deleting this row will strand child rows.";
        internal static string DataConstraint_CascadeUpdate => UsingResourceKeys() ? "DataConstraint_CascadeUpdate" : "Cannot make this change because constraints are enforced on relation {0}, and changing this value will strand child rows.";
        internal static string DataConstraint_ClearParentTable => UsingResourceKeys() ? "DataConstraint_ClearParentTable" : "Cannot clear table {0} because ForeignKeyConstraint {1} enforces constraints and there are child rows in {2}.";
        internal static string DataConstraint_Duplicate => UsingResourceKeys() ? "DataConstraint_Duplicate" : "Constraint matches constraint named {0} already in collection.";
        internal static string DataConstraint_DuplicateName => UsingResourceKeys() ? "DataConstraint_DuplicateName" : "A Constraint named '{0}' already belongs to this DataTable.";
        internal static string DataConstraint_ForeignKeyViolation => UsingResourceKeys() ? "DataConstraint_ForeignKeyViolation" : "ForeignKeyConstraint {0} requires the child key values ({1}) to exist in the parent table.";
        internal static string DataConstraint_ForeignTable => UsingResourceKeys() ? "DataConstraint_ForeignTable" : "These columns don't point to this table.";
        internal static string DataConstraint_NeededForForeignKeyConstraint => UsingResourceKeys() ? "DataConstraint_NeededForForeignKeyConstraint" : "Cannot remove unique constraint '{0}'. Remove foreign key constraint '{1}' first.";
        internal static string DataConstraint_NoName => UsingResourceKeys() ? "DataConstraint_NoName" : "Cannot change the name of a constraint to empty string when it is in the ConstraintCollection.";
        internal static string DataConstraint_NotInTheTable => UsingResourceKeys() ? "DataConstraint_NotInTheTable" : "Constraint '{0}' does not belong to this DataTable.";
        internal static string DataConstraint_OutOfRange => UsingResourceKeys() ? "DataConstraint_OutOfRange" : "Cannot find constraint {0}.";
        internal static string DataConstraint_ParentValues => UsingResourceKeys() ? "DataConstraint_ParentValues" : "This constraint cannot be enabled as not all values have corresponding parent values.";
        internal static string DataConstraint_RemoveFailed => UsingResourceKeys() ? "DataConstraint_RemoveFailed" : "Cannot remove a constraint that doesn't belong to this table.";
        internal static string DataConstraint_RemoveParentRow => UsingResourceKeys() ? "DataConstraint_RemoveParentRow" : "Cannot remove this row because it has child rows, and constraints on relation {0} are enforced.";
        internal static string DataConstraint_UniqueViolation => UsingResourceKeys() ? "DataConstraint_UniqueViolation" : "These columns don't currently have unique values.";
        internal static string DataConstraint_Violation => UsingResourceKeys() ? "DataConstraint_Violation" : "Cannot enforce constraints on constraint {0}.";
        internal static string DataConstraint_ViolationValue => UsingResourceKeys() ? "DataConstraint_ViolationValue" : "Column '{0}' is constrained to be unique.  Value '{1}' is already present.";
        internal static string DataDom_CloneNode => UsingResourceKeys() ? "DataDom_CloneNode" : "This type of node cannot be cloned: {0}.";
        internal static string DataDom_ColumnMappingChange => UsingResourceKeys() ? "DataDom_ColumnMappingChange" : "Cannot change the ColumnMapping property once the associated DataSet is mapped to a loaded XML document.";
        internal static string DataDom_ColumnNameChange => UsingResourceKeys() ? "DataDom_ColumnNameChange" : "Cannot change the column name once the associated DataSet is mapped to a loaded XML document.";
        internal static string DataDom_ColumnNamespaceChange => UsingResourceKeys() ? "DataDom_ColumnNamespaceChange" : "Cannot change the column namespace once the associated DataSet is mapped to a loaded XML document.";
        internal static string DataDom_DataSetNameChange => UsingResourceKeys() ? "DataDom_DataSetNameChange" : "Cannot change the DataSet name once the DataSet is mapped to a loaded XML document.";
        internal static string DataDom_DataSetNestedRelationsChange => UsingResourceKeys() ? "DataDom_DataSetNestedRelationsChange" : "Cannot add, remove, or change Nested relations from the DataSet once the DataSet is mapped to a loaded XML document.";
        internal static string DataDom_DataSetNull => UsingResourceKeys() ? "DataDom_DataSetNull" : "The DataSet parameter is invalid. It cannot be null.";
        internal static string DataDom_DataSetTablesChange => UsingResourceKeys() ? "DataDom_DataSetTablesChange" : "Cannot add or remove tables from the DataSet once the DataSet is mapped to a loaded XML document.";
        internal static string DataDom_EnforceConstraintsShouldBeOff => UsingResourceKeys() ? "DataDom_EnforceConstraintsShouldBeOff" : "Please set DataSet.EnforceConstraints == false before trying to edit XmlDataDocument using XML operations.";
        internal static string DataDom_Foliation => UsingResourceKeys() ? "DataDom_Foliation" : "Invalid foliation.";
        internal static string DataDom_MultipleDataSet => UsingResourceKeys() ? "DataDom_MultipleDataSet" : "DataSet can be associated with at most one XmlDataDocument. Cannot associate the DataSet with the current XmlDataDocument because the DataSet is already associated with another XmlDataDocument.";
        internal static string DataDom_MultipleLoad => UsingResourceKeys() ? "DataDom_MultipleLoad" : "Cannot load XmlDataDocument if it already contains data. Please use a new XmlDataDocument.";
        internal static string DataDom_NotSupport_Clear => UsingResourceKeys() ? "DataDom_NotSupport_Clear" : "Clear function on DateSet and DataTable is not supported on XmlDataDocument.";
        internal static string DataDom_NotSupport_EntRef => UsingResourceKeys() ? "DataDom_NotSupport_EntRef" : "Cannot create entity references on DataDocument.";
        internal static string DataDom_NotSupport_GetElementById => UsingResourceKeys() ? "DataDom_NotSupport_GetElementById" : "GetElementById() is not supported on DataDocument.";
        internal static string DataDom_TableColumnsChange => UsingResourceKeys() ? "DataDom_TableColumnsChange" : "Cannot add or remove columns from the table once the DataSet is mapped to a loaded XML document.";
        internal static string DataDom_TableNameChange => UsingResourceKeys() ? "DataDom_TableNameChange" : "Cannot change the table name once the associated DataSet is mapped to a loaded XML document.";
        internal static string DataDom_TableNamespaceChange => UsingResourceKeys() ? "DataDom_TableNamespaceChange" : "Cannot change the table namespace once the associated DataSet is mapped to a loaded XML document.";
        internal static string DataIndex_FindWithoutSortOrder => UsingResourceKeys() ? "DataIndex_FindWithoutSortOrder" : "Find finds a row based on a Sort order, and no Sort order is specified.";
        internal static string DataIndex_KeyLength => UsingResourceKeys() ? "DataIndex_KeyLength" : "Expecting {0} value(s) for the key being indexed, but received {1} value(s).";
        internal static string DataIndex_RecordStateRange => UsingResourceKeys() ? "DataIndex_RecordStateRange" : "The RowStates parameter must be set to a valid combination of values from the DataViewRowState enumeration.";
        internal static string DataKey_DuplicateColumns => UsingResourceKeys() ? "DataKey_DuplicateColumns" : "Cannot create a Key when the same column is listed more than once: '{0}'";
        internal static string DataKey_NoColumns => UsingResourceKeys() ? "DataKey_NoColumns" : "Cannot have 0 columns.";
        internal static string DataKey_RemovePrimaryKey => UsingResourceKeys() ? "DataKey_RemovePrimaryKey" : "Cannot remove unique constraint since it's the primary key of a table.";
        internal static string DataKey_RemovePrimaryKey1 => UsingResourceKeys() ? "DataKey_RemovePrimaryKey1" : "Cannot remove unique constraint since it's the primary key of table {0}.";
        internal static string DataKey_TableMismatch => UsingResourceKeys() ? "DataKey_TableMismatch" : "Cannot create a Key from Columns that belong to different tables.";
        internal static string DataKey_TooManyColumns => UsingResourceKeys() ? "DataKey_TooManyColumns" : "Cannot have more than {0} columns.";
        internal static string DataMerge_DataTypeMismatch => UsingResourceKeys() ? "DataMerge_DataTypeMismatch" : "<target>.{0} and <source>.{0} have conflicting properties: DataType property mismatch.";
        internal static string DataMerge_MissingColumnDefinition => UsingResourceKeys() ? "DataMerge_MissingColumnDefinition" : "Target table {0} missing definition for column {1}.";
        internal static string DataMerge_MissingConstraint => UsingResourceKeys() ? "DataMerge_MissingConstraint" : "Target DataSet missing {0} {1}.";
        internal static string DataMerge_MissingDefinition => UsingResourceKeys() ? "DataMerge_MissingDefinition" : "Target DataSet missing definition for {0}.";
        internal static string DataMerge_PrimaryKeyColumnsMismatch => UsingResourceKeys() ? "DataMerge_PrimaryKeyColumnsMismatch" : "Mismatch columns in the PrimaryKey : <target>.{0} versus <source>.{1}.";
        internal static string DataMerge_PrimaryKeyMismatch => UsingResourceKeys() ? "DataMerge_PrimaryKeyMismatch" : "<target>.PrimaryKey and <source>.PrimaryKey have different Length.";
        internal static string DataMerge_ReltionKeyColumnsMismatch => UsingResourceKeys() ? "DataMerge_ReltionKeyColumnsMismatch" : "Relation {0} cannot be merged, because keys have mismatch columns.";
        internal static string DataROWView_PropertyNotFound => UsingResourceKeys() ? "DataROWView_PropertyNotFound" : "{0} is neither a DataColumn nor a DataRelation for table {1}.";
        internal static string DataRelation_AlreadyExists => UsingResourceKeys() ? "DataRelation_AlreadyExists" : "A relation already exists for these child columns.";
        internal static string DataRelation_AlreadyInOtherDataSet => UsingResourceKeys() ? "DataRelation_AlreadyInOtherDataSet" : "This relation already belongs to another DataSet.";
        internal static string DataRelation_AlreadyInTheDataSet => UsingResourceKeys() ? "DataRelation_AlreadyInTheDataSet" : "This relation already belongs to this DataSet.";
        internal static string DataRelation_CaseLocaleMismatch => UsingResourceKeys() ? "DataRelation_CaseLocaleMismatch" : "Cannot add a DataRelation or Constraint that has different Locale or CaseSensitive settings between its parent and child tables.";
        internal static string DataRelation_ChildTableMismatch => UsingResourceKeys() ? "DataRelation_ChildTableMismatch" : "Cannot add a relation to this table's ParentRelation collection where this table isn't the child table.";
        internal static string DataRelation_ColumnsTypeMismatch => UsingResourceKeys() ? "DataRelation_ColumnsTypeMismatch" : "Parent Columns and Child Columns don't have type-matching columns.";
        internal static string DataRelation_DataSetMismatch => UsingResourceKeys() ? "DataRelation_DataSetMismatch" : "Cannot have a relationship between tables in different DataSets.";
        internal static string DataRelation_DoesNotExist => UsingResourceKeys() ? "DataRelation_DoesNotExist" : "This relation doesn't belong to this relation collection.";
        internal static string DataRelation_DuplicateName => UsingResourceKeys() ? "DataRelation_DuplicateName" : "A Relation named '{0}' already belongs to this DataSet.";
        internal static string DataRelation_ForeignDataSet => UsingResourceKeys() ? "DataRelation_ForeignDataSet" : "This relation should connect two tables in this DataSet to be added to this DataSet.";
        internal static string DataRelation_ForeignRow => UsingResourceKeys() ? "DataRelation_ForeignRow" : "The row doesn't belong to the same DataSet as this relation.";
        internal static string DataRelation_ForeignTable => UsingResourceKeys() ? "DataRelation_ForeignTable" : "GetChildRows requires a row whose Table is {0}, but the specified row's Table is {1}.";
        internal static string DataRelation_GetParentRowTableMismatch => UsingResourceKeys() ? "DataRelation_GetParentRowTableMismatch" : "GetParentRow requires a row whose Table is {0}, but the specified row's Table is {1}.";
        internal static string DataRelation_InValidNamespaceInNestedRelation => UsingResourceKeys() ? "DataRelation_InValidNamespaceInNestedRelation" : "Nested table '{0}' with empty namespace cannot have multiple parent tables in different namespaces.";
        internal static string DataRelation_InValidNestedRelation => UsingResourceKeys() ? "DataRelation_InValidNestedRelation" : "Nested table '{0}' which inherits its namespace cannot have multiple parent tables in different namespaces.";
        internal static string DataRelation_KeyColumnsIdentical => UsingResourceKeys() ? "DataRelation_KeyColumnsIdentical" : "ParentKey and ChildKey are identical.";
        internal static string DataRelation_KeyLengthMismatch => UsingResourceKeys() ? "DataRelation_KeyLengthMismatch" : "ParentColumns and ChildColumns should be the same length.";
        internal static string DataRelation_KeyZeroLength => UsingResourceKeys() ? "DataRelation_KeyZeroLength" : "ParentColumns and ChildColumns must not be zero length.";
        internal static string DataRelation_LoopInNestedRelations => UsingResourceKeys() ? "DataRelation_LoopInNestedRelations" : "The table ({0}) cannot be the child table to itself in nested relations.";
        internal static string DataRelation_NoName => UsingResourceKeys() ? "DataRelation_NoName" : "RelationName is required when it is part of a DataSet.";
        internal static string DataRelation_NotInTheDataSet => UsingResourceKeys() ? "DataRelation_NotInTheDataSet" : "Relation {0} does not belong to this DataSet.";
        internal static string DataRelation_OutOfRange => UsingResourceKeys() ? "DataRelation_OutOfRange" : "Cannot find relation {0}.";
        internal static string DataRelation_ParentOrChildColumnsDoNotHaveDataSet => UsingResourceKeys() ? "DataRelation_ParentOrChildColumnsDoNotHaveDataSet" : "Cannot create a DataRelation if Parent or Child Columns are not in a DataSet.";
        internal static string DataRelation_ParentTableMismatch => UsingResourceKeys() ? "DataRelation_ParentTableMismatch" : "Cannot add a relation to this table's ChildRelation collection where this table isn't the parent table.";
        internal static string DataRelation_RelationNestedReadOnly => UsingResourceKeys() ? "DataRelation_RelationNestedReadOnly" : "Cannot set the 'Nested' property to false for this relation.";
        internal static string DataRelation_SetParentRowTableMismatch => UsingResourceKeys() ? "DataRelation_SetParentRowTableMismatch" : "SetParentRow requires a child row whose Table is {0}, but the specified row's Table is {1}.";
        internal static string DataRelation_TableCantBeNestedInTwoTables => UsingResourceKeys() ? "DataRelation_TableCantBeNestedInTwoTables" : "The same table '{0}' cannot be the child table in two nested relations.";
        internal static string DataRelation_TableNull => UsingResourceKeys() ? "DataRelation_TableNull" : "Cannot create a collection on a null table.";
        internal static string DataRelation_TableWasRemoved => UsingResourceKeys() ? "DataRelation_TableWasRemoved" : "The table this collection displays relations for has been removed from its DataSet.";
        internal static string DataRelation_TablesInDifferentSets => UsingResourceKeys() ? "DataRelation_TablesInDifferentSets" : "Cannot create a relation between tables in different DataSets.";
        internal static string DataRow_AlreadyDeleted => UsingResourceKeys() ? "DataRow_AlreadyDeleted" : "Cannot delete this row since it's already deleted.";
        internal static string DataRow_AlreadyInOtherCollection => UsingResourceKeys() ? "DataRow_AlreadyInOtherCollection" : "This row already belongs to another table.";
        internal static string DataRow_AlreadyInTheCollection => UsingResourceKeys() ? "DataRow_AlreadyInTheCollection" : "This row already belongs to this table.";
        internal static string DataRow_AlreadyRemoved => UsingResourceKeys() ? "DataRow_AlreadyRemoved" : "Cannot remove a row that's already been removed.";
        internal static string DataRow_BeginEditInRowChanging => UsingResourceKeys() ? "DataRow_BeginEditInRowChanging" : "Cannot call BeginEdit() inside the RowChanging event.";
        internal static string DataRow_CancelEditInRowChanging => UsingResourceKeys() ? "DataRow_CancelEditInRowChanging" : "Cannot call CancelEdit() inside an OnRowChanging event.  Throw an exception to cancel this update.";
        internal static string DataRow_DeleteInRowDeleting => UsingResourceKeys() ? "DataRow_DeleteInRowDeleting" : "Cannot call Delete inside an OnRowDeleting event.  Throw an exception to cancel this delete.";
        internal static string DataRow_DeletedRowInaccessible => UsingResourceKeys() ? "DataRow_DeletedRowInaccessible" : "Deleted row information cannot be accessed through the row.";
        internal static string DataRow_EditInRowChanging => UsingResourceKeys() ? "DataRow_EditInRowChanging" : "Cannot change a proposed value in the RowChanging event.";
        internal static string DataRow_Empty => UsingResourceKeys() ? "DataRow_Empty" : "This row is empty.";
        internal static string DataRow_EndEditInRowChanging => UsingResourceKeys() ? "DataRow_EndEditInRowChanging" : "Cannot call EndEdit() inside an OnRowChanging event.";
        internal static string DataRow_InvalidRowBitPattern => UsingResourceKeys() ? "DataRow_InvalidRowBitPattern" : "Unrecognized row state bit pattern.";
        internal static string DataRow_InvalidVersion => UsingResourceKeys() ? "DataRow_InvalidVersion" : "Version must be Original, Current, or Proposed.";
        internal static string DataRow_MultipleParents => UsingResourceKeys() ? "DataRow_MultipleParents" : "A child row has multiple parents.";
        internal static string DataRow_NoCurrentData => UsingResourceKeys() ? "DataRow_NoCurrentData" : "There is no Current data to access.";
        internal static string DataRow_NoOriginalData => UsingResourceKeys() ? "DataRow_NoOriginalData" : "There is no Original data to access.";
        internal static string DataRow_NoProposedData => UsingResourceKeys() ? "DataRow_NoProposedData" : "There is no Proposed data to access.";
        internal static string DataRow_NotInTheDataSet => UsingResourceKeys() ? "DataRow_NotInTheDataSet" : "The row doesn't belong to the same DataSet as this relation.";
        internal static string DataRow_NotInTheTable => UsingResourceKeys() ? "DataRow_NotInTheTable" : "Cannot perform this operation on a row not in the table.";
        internal static string DataRow_OutOfRange => UsingResourceKeys() ? "DataRow_OutOfRange" : "There is no row at position {0}.";
        internal static string DataRow_ParentRowNotInTheDataSet => UsingResourceKeys() ? "DataRow_ParentRowNotInTheDataSet" : "This relation and child row don't belong to same DataSet.";
        internal static string DataRow_RemovedFromTheTable => UsingResourceKeys() ? "DataRow_RemovedFromTheTable" : "This row has been removed from a table and does not have any data.  BeginEdit() will allow creation of new data in this row.";
        internal static string DataRow_RowInsertMissing => UsingResourceKeys() ? "DataRow_RowInsertMissing" : "Values are missing in the rowOrder sequence for table '{0}'.";
        internal static string DataRow_RowInsertOutOfRange => UsingResourceKeys() ? "DataRow_RowInsertOutOfRange" : "The row insert position {0} is invalid.";
        internal static string DataRow_RowInsertTwice => UsingResourceKeys() ? "DataRow_RowInsertTwice" : "The rowOrder value={0} has been found twice for table named '{1}'.";
        internal static string DataRow_RowOutOfRange => UsingResourceKeys() ? "DataRow_RowOutOfRange" : "The given DataRow is not in the current DataRowCollection.";
        internal static string DataRow_ValuesArrayLength => UsingResourceKeys() ? "DataRow_ValuesArrayLength" : "Input array is longer than the number of columns in this table.";
        internal static string DataSetLinq_CannotCompareDeletedRow => UsingResourceKeys() ? "DataSetLinq_CannotCompareDeletedRow" : "The DataRowComparer does not work with DataRows that have been deleted since it only compares current values.";
        internal static string DataSetLinq_CannotLoadDeletedRow => UsingResourceKeys() ? "DataSetLinq_CannotLoadDeletedRow" : "The source contains a deleted DataRow that cannot be copied to the DataTable.";
        internal static string DataSetLinq_CannotLoadDetachedRow => UsingResourceKeys() ? "DataSetLinq_CannotLoadDetachedRow" : "The source contains a detached DataRow that cannot be copied to the DataTable.";
        internal static string DataSetLinq_EmptyDataRowSource => UsingResourceKeys() ? "DataSetLinq_EmptyDataRowSource" : "The source contains no DataRows.";
        internal static string DataSetLinq_InvalidEnumerationValue => UsingResourceKeys() ? "DataSetLinq_InvalidEnumerationValue" : "The {0} enumeration value, {1}, is not valid.";
        internal static string DataSetLinq_NonNullableCast => UsingResourceKeys() ? "DataSetLinq_NonNullableCast" : "Cannot cast DBNull. Value to type '{0}'. Please use a nullable type.";
        internal static string DataSetLinq_NullDataRow => UsingResourceKeys() ? "DataSetLinq_NullDataRow" : "The source contains a DataRow reference that is null.";
        internal static string DataSet_CannotChangeCaseLocale => UsingResourceKeys() ? "DataSet_CannotChangeCaseLocale" : "Cannot change CaseSensitive or Locale property. This change would lead to at least one DataRelation or Constraint to have different Locale or CaseSensitive settings between its related tables.";
        internal static string DataSet_CannotChangeSchemaSerializationMode => UsingResourceKeys() ? "DataSet_CannotChangeSchemaSerializationMode" : "SchemaSerializationMode property can be set only if it is overridden by derived DataSet.";
        internal static string DataSet_DefaultConstraintException => UsingResourceKeys() ? "DataSet_DefaultConstraintException" : "Constraint Exception.";
        internal static string DataSet_DefaultDataException => UsingResourceKeys() ? "DataSet_DefaultDataException" : "Data Exception.";
        internal static string DataSet_DefaultDeletedRowInaccessibleException => UsingResourceKeys() ? "DataSet_DefaultDeletedRowInaccessibleException" : "Deleted rows inaccessible.";
        internal static string DataSet_DefaultDuplicateNameException => UsingResourceKeys() ? "DataSet_DefaultDuplicateNameException" : "Duplicate name not allowed.";
        internal static string DataSet_DefaultInRowChangingEventException => UsingResourceKeys() ? "DataSet_DefaultInRowChangingEventException" : "Operation not supported in the RowChanging event.";
        internal static string DataSet_DefaultInvalidConstraintException => UsingResourceKeys() ? "DataSet_DefaultInvalidConstraintException" : "Invalid constraint.";
        internal static string DataSet_DefaultMissingPrimaryKeyException => UsingResourceKeys() ? "DataSet_DefaultMissingPrimaryKeyException" : "Missing primary key.";
        internal static string DataSet_DefaultNoNullAllowedException => UsingResourceKeys() ? "DataSet_DefaultNoNullAllowedException" : "Null not allowed.";
        internal static string DataSet_DefaultReadOnlyException => UsingResourceKeys() ? "DataSet_DefaultReadOnlyException" : "Column is marked read only.";
        internal static string DataSet_DefaultRowNotInTableException => UsingResourceKeys() ? "DataSet_DefaultRowNotInTableException" : "Row not found in table.";
        internal static string DataSet_DefaultVersionNotFoundException => UsingResourceKeys() ? "DataSet_DefaultVersionNotFoundException" : "Version not found.";
        internal static string DataSet_SetDataSetNameConflicting => UsingResourceKeys() ? "DataSet_SetDataSetNameConflicting" : "The name '{0}' is invalid. A DataSet cannot have the same name of the DataTable.";
        internal static string DataSet_SetNameToEmpty => UsingResourceKeys() ? "DataSet_SetNameToEmpty" : "Cannot change the name of the DataSet to an empty string.";
        internal static string DataSet_UnsupportedSchema => UsingResourceKeys() ? "DataSet_UnsupportedSchema" : "The schema namespace is invalid. Please use this one instead: {0}.";
        internal static string DataSet_XmlSerializationUnsupported => UsingResourceKeys() ? "DataSet_XmlSerializationUnsupported" : "DataSet implementation of IXmlSerializable is not trim compatible and has been disabled in the app configuration.";
        internal static string DataStorage_AggregateException => UsingResourceKeys() ? "DataStorage_AggregateException" : "Invalid usage of aggregate function {0}() and Type: {1}.";
        internal static string DataStorage_IComparableNotDefined => UsingResourceKeys() ? "DataStorage_IComparableNotDefined" : " Type '{0}' does not implement IComparable interface. Comparison cannot be done.";
        internal static string DataStorage_InvalidStorageType => UsingResourceKeys() ? "DataStorage_InvalidStorageType" : "Invalid storage type: {0}.";
        internal static string DataStorage_ProblematicChars => UsingResourceKeys() ? "DataStorage_ProblematicChars" : "The DataSet Xml persistency does not support the value '{0}' as Char value, please use Byte storage instead.";
        internal static string DataStorage_SetInvalidDataType => UsingResourceKeys() ? "DataStorage_SetInvalidDataType" : "Type of value has a mismatch with column type";
        internal static string DataTableReader_ArgumentContainsNullValue => UsingResourceKeys() ? "DataTableReader_ArgumentContainsNullValue" : "Cannot create DataTableReader. Arguments contain null value.";
        internal static string DataTableReader_CannotCreateDataReaderOnEmptyDataSet => UsingResourceKeys() ? "DataTableReader_CannotCreateDataReaderOnEmptyDataSet" : "DataTableReader Cannot be created. There is no DataTable in DataSet.";
        internal static string DataTableReader_DataTableCleared => UsingResourceKeys() ? "DataTableReader_DataTableCleared" : "Current DataTable '{0}' is empty. There is no DataRow in DataTable.";
        internal static string DataTableReader_DataTableReaderArgumentIsEmpty => UsingResourceKeys() ? "DataTableReader_DataTableReaderArgumentIsEmpty" : "Cannot create DataTableReader. Argument is Empty.";
        internal static string DataTableReader_InvalidDataTableReader => UsingResourceKeys() ? "DataTableReader_InvalidDataTableReader" : "DataTableReader is invalid for current DataTable '{0}'.";
        internal static string DataTableReader_InvalidRowInDataTableReader => UsingResourceKeys() ? "DataTableReader_InvalidRowInDataTableReader" : "Current DataRow is either in Deleted or Detached state.";
        internal static string DataTableReader_SchemaInvalidDataTableReader => UsingResourceKeys() ? "DataTableReader_SchemaInvalidDataTableReader" : "Schema of current DataTable '{0}' in DataTableReader has changed, DataTableReader is invalid.";
        internal static string DataTable_AlreadyInOtherDataSet => UsingResourceKeys() ? "DataTable_AlreadyInOtherDataSet" : "DataTable already belongs to another DataSet.";
        internal static string DataTable_AlreadyInTheDataSet => UsingResourceKeys() ? "DataTable_AlreadyInTheDataSet" : "DataTable already belongs to this DataSet.";
        internal static string DataTable_CanNotRemoteDataTable => UsingResourceKeys() ? "DataTable_CanNotRemoteDataTable" : "This DataTable can only be remoted as part of DataSet. One or more Expression Columns has reference to other DataTable(s).";
        internal static string DataTable_CanNotSerializeDataTableHierarchy => UsingResourceKeys() ? "DataTable_CanNotSerializeDataTableHierarchy" : "Cannot serialize the DataTable. A DataTable being used in one or more DataColumn expressions is not a descendant of current DataTable.";
        internal static string DataTable_CanNotSerializeDataTableWithEmptyName => UsingResourceKeys() ? "DataTable_CanNotSerializeDataTableWithEmptyName" : "Cannot serialize the DataTable. DataTable name is not set.";
        internal static string DataTable_CanNotSetRemotingFormat => UsingResourceKeys() ? "DataTable_CanNotSetRemotingFormat" : "Cannot have different remoting format property value for DataSet and DataTable.";
        internal static string DataTable_CannotAddToSimpleContent => UsingResourceKeys() ? "DataTable_CannotAddToSimpleContent" : "Cannot add a nested relation or an element column to a table containing a SimpleContent column.";
        internal static string DataTable_DatasetConflictingName => UsingResourceKeys() ? "DataTable_DatasetConflictingName" : "The name '{0}' is invalid. A DataTable cannot have the same name of the DataSet.";
        internal static string DataTable_DuplicateName => UsingResourceKeys() ? "DataTable_DuplicateName" : "A DataTable named '{0}' already belongs to this DataSet.";
        internal static string DataTable_DuplicateName2 => UsingResourceKeys() ? "DataTable_DuplicateName2" : "A DataTable named '{0}' with the same Namespace '{1}' already belongs to this DataSet.";
        internal static string DataTable_ForeignPrimaryKey => UsingResourceKeys() ? "DataTable_ForeignPrimaryKey" : "PrimaryKey columns do not belong to this table.";
        internal static string DataTable_InConstraint => UsingResourceKeys() ? "DataTable_InConstraint" : "Cannot remove table {0}, because it referenced in ForeignKeyConstraint {1}.  Remove the constraint first.";
        internal static string DataTable_InRelation => UsingResourceKeys() ? "DataTable_InRelation" : "Cannot remove a table that has existing relations.  Remove relations first.";
        internal static string DataTable_InvalidSortString => UsingResourceKeys() ? "DataTable_InvalidSortString" : " {0} isn't a valid Sort string entry.";
        internal static string DataTable_MissingPrimaryKey => UsingResourceKeys() ? "DataTable_MissingPrimaryKey" : "Table doesn't have a primary key.";
        internal static string DataTable_MultipleSimpleContentColumns => UsingResourceKeys() ? "DataTable_MultipleSimpleContentColumns" : "DataTable already has a simple content column.";
        internal static string DataTable_NoName => UsingResourceKeys() ? "DataTable_NoName" : "TableName is required when it is part of a DataSet.";
        internal static string DataTable_NotInTheDataSet => UsingResourceKeys() ? "DataTable_NotInTheDataSet" : "Table {0} does not belong to this DataSet.";
        internal static string DataTable_OutOfRange => UsingResourceKeys() ? "DataTable_OutOfRange" : "Cannot find table {0}.";
        internal static string DataTable_SelfnestedDatasetConflictingName => UsingResourceKeys() ? "DataTable_SelfnestedDatasetConflictingName" : "The table ({0}) cannot be the child table to itself in a nested relation: the DataSet name conflicts with the table name.";
        internal static string DataTable_TableNotFound => UsingResourceKeys() ? "DataTable_TableNotFound" : "DataTable '{0}' does not match to any DataTable in source.";
        internal static string DataView_AddExternalObject => UsingResourceKeys() ? "DataView_AddExternalObject" : "Cannot add external objects to this list.";
        internal static string DataView_AddNewNotAllowNull => UsingResourceKeys() ? "DataView_AddNewNotAllowNull" : "Cannot call AddNew on a DataView where AllowNew is false.";
        internal static string DataView_CanNotBindTable => UsingResourceKeys() ? "DataView_CanNotBindTable" : "Cannot bind to DataTable with no name.";
        internal static string DataView_CanNotClear => UsingResourceKeys() ? "DataView_CanNotClear" : "Cannot clear this list.";
        internal static string DataView_CanNotDelete => UsingResourceKeys() ? "DataView_CanNotDelete" : "Cannot delete on a DataSource where AllowDelete is false.";
        internal static string DataView_CanNotEdit => UsingResourceKeys() ? "DataView_CanNotEdit" : "Cannot edit on a DataSource where AllowEdit is false.";
        internal static string DataView_CanNotSetDataSet => UsingResourceKeys() ? "DataView_CanNotSetDataSet" : "Cannot change DataSet property once it is set.";
        internal static string DataView_CanNotSetTable => UsingResourceKeys() ? "DataView_CanNotSetTable" : "Cannot change Table property once it is set.";
        internal static string DataView_CanNotUse => UsingResourceKeys() ? "DataView_CanNotUse" : "DataTable must be set prior to using DataView.";
        internal static string DataView_CanNotUseDataViewManager => UsingResourceKeys() ? "DataView_CanNotUseDataViewManager" : "DataSet must be set prior to using DataViewManager.";
        internal static string DataView_CreateChildView => UsingResourceKeys() ? "DataView_CreateChildView" : "The relation is not parented to the table to which this DataView points.";
        internal static string DataView_GetElementIndex => UsingResourceKeys() ? "DataView_GetElementIndex" : "Index {0} is either negative or above rows count.";
        internal static string DataView_InsertExternalObject => UsingResourceKeys() ? "DataView_InsertExternalObject" : "Cannot insert external objects to this list.";
        internal static string DataView_NotOpen => UsingResourceKeys() ? "DataView_NotOpen" : "DataView is not open.";
        internal static string DataView_RemoveExternalObject => UsingResourceKeys() ? "DataView_RemoveExternalObject" : "Cannot remove objects not in the list.";
        internal static string DataView_SetDataSetFailed => UsingResourceKeys() ? "DataView_SetDataSetFailed" : "Cannot change DataSet on a DataViewManager that's already the default view for a DataSet.";
        internal static string DataView_SetFailed => UsingResourceKeys() ? "DataView_SetFailed" : "Cannot set {0}.";
        internal static string DataView_SetIListObject => UsingResourceKeys() ? "DataView_SetIListObject" : "Cannot set an object into this list.";
        internal static string DataView_SetRowStateFilter => UsingResourceKeys() ? "DataView_SetRowStateFilter" : "RowStateFilter cannot show ModifiedOriginals and ModifiedCurrents at the same time.";
        internal static string DataView_SetTable => UsingResourceKeys() ? "DataView_SetTable" : "Cannot change Table property on a DefaultView or a DataView coming from a DataViewManager.";
        internal static string Data_ArgumentContainsNull => UsingResourceKeys() ? "Data_ArgumentContainsNull" : "'{0}' argument contains null value.";
        internal static string Data_ArgumentNull => UsingResourceKeys() ? "Data_ArgumentNull" : "'{0}' argument cannot be null.";
        internal static string Data_ArgumentOutOfRange => UsingResourceKeys() ? "Data_ArgumentOutOfRange" : "'{0}' argument is out of range.";
        internal static string Data_CannotModifyCollection => UsingResourceKeys() ? "Data_CannotModifyCollection" : "Collection itself is not modifiable.";
        internal static string Data_CaseInsensitiveNameConflict => UsingResourceKeys() ? "Data_CaseInsensitiveNameConflict" : "The given name '{0}' matches at least two names in the collection object with different cases, but does not match either of them with the same case.";
        internal static string Data_EnforceConstraints => UsingResourceKeys() ? "Data_EnforceConstraints" : "Failed to enable constraints. One or more rows contain values violating non-null, unique, or foreign-key constraints.";
        internal static string Data_InvalidOffsetLength => UsingResourceKeys() ? "Data_InvalidOffsetLength" : "Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.";
        internal static string Data_NamespaceNameConflict => UsingResourceKeys() ? "Data_NamespaceNameConflict" : "The given name '{0}' matches at least two names in the collection object with different namespaces.";
        internal static string Data_TypeNotAllowed => UsingResourceKeys() ? "Data_TypeNotAllowed" : "Type '{0}' is not allowed here. See https://go.microsoft.com/fwlink/?linkid=2132227 for more details.";
        internal static string Expr_AggregateArgument => UsingResourceKeys() ? "Expr_AggregateArgument" : "Syntax error in aggregate argument: Expecting a single column argument with possible 'Child' qualifier.";
        internal static string Expr_AggregateUnbound => UsingResourceKeys() ? "Expr_AggregateUnbound" : "Unbound reference in the aggregate expression '{0}'.";
        internal static string Expr_AmbiguousBinop => UsingResourceKeys() ? "Expr_AmbiguousBinop" : "Operator '{0}' is ambiguous on operands of type '{1}' and '{2}'. Cannot mix signed and unsigned types. Please use explicit Convert() function.";
        internal static string Expr_ArgumentOutofRange => UsingResourceKeys() ? "Expr_ArgumentOutofRange" : "{0}() argument is out of range.";
        internal static string Expr_ArgumentType => UsingResourceKeys() ? "Expr_ArgumentType" : "Type mismatch in function argument: {0}(), argument {1}, expected {2}.";
        internal static string Expr_ArgumentTypeInteger => UsingResourceKeys() ? "Expr_ArgumentTypeInteger" : "Type mismatch in function argument: {0}(), argument {1}, expected one of the Integer types.";
        internal static string Expr_BindFailure => UsingResourceKeys() ? "Expr_BindFailure" : "Cannot find the parent relation '{0}'.";
        internal static string Expr_ComputeNotAggregate => UsingResourceKeys() ? "Expr_ComputeNotAggregate" : "Cannot evaluate. Expression '{0}' is not an aggregate.";
        internal static string Expr_DatatypeConversion => UsingResourceKeys() ? "Expr_DatatypeConversion" : "Cannot convert from {0} to {1}.";
        internal static string Expr_DatavalueConversion => UsingResourceKeys() ? "Expr_DatavalueConversion" : "Cannot convert value '{0}' to Type: {1}.";
        internal static string Expr_EvalNoContext => UsingResourceKeys() ? "Expr_EvalNoContext" : "Cannot evaluate non-constant expression without current row.";
        internal static string Expr_ExpressionTooComplex => UsingResourceKeys() ? "Expr_ExpressionTooComplex" : "Expression is too complex.";
        internal static string Expr_ExpressionUnbound => UsingResourceKeys() ? "Expr_ExpressionUnbound" : "Unbound reference in the expression '{0}'.";
        internal static string Expr_FilterConversion => UsingResourceKeys() ? "Expr_FilterConversion" : "Filter expression '{0}' does not evaluate to a Boolean term.";
        internal static string Expr_FunctionArgumentCount => UsingResourceKeys() ? "Expr_FunctionArgumentCount" : "Invalid number of arguments: function {0}().";
        internal static string Expr_InWithoutList => UsingResourceKeys() ? "Expr_InWithoutList" : "Syntax error: The IN keyword must be followed by a non-empty list of expressions separated by commas, and also must be enclosed in parentheses.";
        internal static string Expr_InWithoutParentheses => UsingResourceKeys() ? "Expr_InWithoutParentheses" : "Syntax error: The items following the IN keyword must be separated by commas and be enclosed in parentheses.";
        internal static string Expr_InvalidDate => UsingResourceKeys() ? "Expr_InvalidDate" : "The expression contains invalid date constant '{0}'.";
        internal static string Expr_InvalidHoursArgument => UsingResourceKeys() ? "Expr_InvalidHoursArgument" : "'hours' argument is out of range. Value must be between -14 and +14.";
        internal static string Expr_InvalidMinutesArgument => UsingResourceKeys() ? "Expr_InvalidMinutesArgument" : "'minutes' argument is out of range. Value must be between -59 and +59.";
        internal static string Expr_InvalidName => UsingResourceKeys() ? "Expr_InvalidName" : "Invalid column name [{0}].";
        internal static string Expr_InvalidNameBracketing => UsingResourceKeys() ? "Expr_InvalidNameBracketing" : "The expression contains invalid name: '{0}'.";
        internal static string Expr_InvalidPattern => UsingResourceKeys() ? "Expr_InvalidPattern" : "Error in Like operator: the string pattern '{0}' is invalid.";
        internal static string Expr_InvalidString => UsingResourceKeys() ? "Expr_InvalidString" : "The expression contains an invalid string constant: {0}.";
        internal static string Expr_InvalidTimeZoneRange => UsingResourceKeys() ? "Expr_InvalidTimeZoneRange" : "Provided range for time one exceeds total of 14 hours.";
        internal static string Expr_InvalidType => UsingResourceKeys() ? "Expr_InvalidType" : "Invalid type name '{0}'.";
        internal static string Expr_InvokeArgument => UsingResourceKeys() ? "Expr_InvokeArgument" : "Need a row or a table to Invoke DataFilter.";
        internal static string Expr_IsSyntax => UsingResourceKeys() ? "Expr_IsSyntax" : "Syntax error: Invalid usage of 'Is' operator. Correct syntax: <expression> Is [Not] Null.";
        internal static string Expr_LookupArgument => UsingResourceKeys() ? "Expr_LookupArgument" : "Syntax error in Lookup expression: Expecting keyword 'Parent' followed by a single column argument with possible relation qualifier: Parent[(<relation_name>)].<column_name>.";
        internal static string Expr_MismatchKindandTimeSpan => UsingResourceKeys() ? "Expr_MismatchKindandTimeSpan" : "Kind property of provided DateTime argument, does not match 'hours' and 'minutes' arguments.";
        internal static string Expr_MissingOperand => UsingResourceKeys() ? "Expr_MissingOperand" : "Syntax error: Missing operand after '{0}' operator.";
        internal static string Expr_MissingOperandBefore => UsingResourceKeys() ? "Expr_MissingOperandBefore" : "Syntax error: Missing operand before '{0}' operator.";
        internal static string Expr_MissingRightParen => UsingResourceKeys() ? "Expr_MissingRightParen" : "The expression is missing the closing parenthesis.";
        internal static string Expr_NYI => UsingResourceKeys() ? "Expr_NYI" : "The feature not implemented. {0}.";
        internal static string Expr_NonConstantArgument => UsingResourceKeys() ? "Expr_NonConstantArgument" : "Only constant expressions are allowed in the expression list for the IN operator.";
        internal static string Expr_Overflow => UsingResourceKeys() ? "Expr_Overflow" : "Value is either too large or too small for Type '{0}'.";
        internal static string Expr_Syntax => UsingResourceKeys() ? "Expr_Syntax" : "Syntax error in the expression.";
        internal static string Expr_TooManyRightParentheses => UsingResourceKeys() ? "Expr_TooManyRightParentheses" : "The expression has too many closing parentheses.";
        internal static string Expr_TypeMismatch => UsingResourceKeys() ? "Expr_TypeMismatch" : "Type mismatch in expression '{0}'.";
        internal static string Expr_TypeMismatchInBinop => UsingResourceKeys() ? "Expr_TypeMismatchInBinop" : "Cannot perform '{0}' operation on {1} and {2}.";
        internal static string Expr_UnboundName => UsingResourceKeys() ? "Expr_UnboundName" : "Cannot find column [{0}].";
        internal static string Expr_UndefinedFunction => UsingResourceKeys() ? "Expr_UndefinedFunction" : "The expression contains undefined function call {0}().";
        internal static string Expr_UnknownToken => UsingResourceKeys() ? "Expr_UnknownToken" : "Cannot interpret token '{0}' at position {1}.";
        internal static string Expr_UnknownToken1 => UsingResourceKeys() ? "Expr_UnknownToken1" : "Expected {0}, but actual token at the position {2} is {1}.";
        internal static string Expr_UnresolvedRelation => UsingResourceKeys() ? "Expr_UnresolvedRelation" : "The table [{0}] involved in more than one relation. You must explicitly mention a relation name in the expression '{1}'.";
        internal static string Expr_UnsupportedOperator => UsingResourceKeys() ? "Expr_UnsupportedOperator" : "The expression contains unsupported operator '{0}'.";
        internal static string Expr_UnsupportedType => UsingResourceKeys() ? "Expr_UnsupportedType" : "A DataColumn of type '{0}' does not support expression.";
        internal static string LDVRowStateError => UsingResourceKeys() ? "LDVRowStateError" : "DataViewRowState must be DataViewRowState.CurrentRows.";
        internal static string LDV_InvalidNumOfKeys => UsingResourceKeys() ? "LDV_InvalidNumOfKeys" : "Must provide '{0}' keys to find.";
        internal static string Load_ReadOnlyDataModified => UsingResourceKeys() ? "Load_ReadOnlyDataModified" : "ReadOnly Data is Modified.";
        internal static string NamedSimpleType_InvalidDuplicateNamedSimpleTypeDelaration => UsingResourceKeys() ? "NamedSimpleType_InvalidDuplicateNamedSimpleTypeDelaration" : "Simple type '{0}' has already be declared with different '{1}'.";
        internal static string Range_Argument => UsingResourceKeys() ? "Range_Argument" : "Min ({0}) must be less than or equal to max ({1}) in a Range object.";
        internal static string Range_NullRange => UsingResourceKeys() ? "Range_NullRange" : "This is a null range.";
        internal static string RbTree_EnumerationBroken => UsingResourceKeys() ? "RbTree_EnumerationBroken" : "Collection was modified; enumeration operation might not execute.";
        internal static string RbTree_InvalidState => UsingResourceKeys() ? "RbTree_InvalidState" : "DataTable internal index is corrupted: '{0}'.";
        internal static string RecordManager_MinimumCapacity => UsingResourceKeys() ? "RecordManager_MinimumCapacity" : "MinimumCapacity must be non-negative.";
        internal static string SQL_InvalidBufferSizeOrIndex => UsingResourceKeys() ? "SQL_InvalidBufferSizeOrIndex" : "Buffer offset '{1}' plus the bytes available '{0}' is greater than the length of the passed in buffer.";
        internal static string SQL_InvalidDataLength => UsingResourceKeys() ? "SQL_InvalidDataLength" : "Data length '{0}' is less than 0.";
        internal static string SQL_WrongType => UsingResourceKeys() ? "SQL_WrongType" : "Expecting argument of type {1}, but received type {0}.";
        internal static string SqlConvert_ConvertFailed => UsingResourceKeys() ? "SqlConvert_ConvertFailed" : "Cannot convert object of type '{0}' to object of type '{1}'.";
        internal static string SqlMisc_AlreadyFilledMessage => UsingResourceKeys() ? "SqlMisc_AlreadyFilledMessage" : "SQL Type has already been loaded with data.";
        internal static string SqlMisc_ArithOverflowMessage => UsingResourceKeys() ? "SqlMisc_ArithOverflowMessage" : "Arithmetic Overflow.";
        internal static string SqlMisc_BufferInsufficientMessage => UsingResourceKeys() ? "SqlMisc_BufferInsufficientMessage" : "The buffer is insufficient. Read or write operation failed.";
        internal static string SqlMisc_ClosedXmlReaderMessage => UsingResourceKeys() ? "SqlMisc_ClosedXmlReaderMessage" : "Invalid attempt to access a closed XmlReader.";
        internal static string SqlMisc_CompareDiffCollationMessage => UsingResourceKeys() ? "SqlMisc_CompareDiffCollationMessage" : "Two strings to be compared have different collation.";
        internal static string SqlMisc_ConcatDiffCollationMessage => UsingResourceKeys() ? "SqlMisc_ConcatDiffCollationMessage" : "Two strings to be concatenated have different collation.";
        internal static string SqlMisc_ConversionOverflowMessage => UsingResourceKeys() ? "SqlMisc_ConversionOverflowMessage" : "Conversion overflows.";
        internal static string SqlMisc_DateTimeOverflowMessage => UsingResourceKeys() ? "SqlMisc_DateTimeOverflowMessage" : "SqlDateTime overflow. Must be between 1/1/1753 12:00:00 AM and 12/31/9999 11:59:59 PM.";
        internal static string SqlMisc_DivideByZeroMessage => UsingResourceKeys() ? "SqlMisc_DivideByZeroMessage" : "Divide by zero error encountered.";
        internal static string SqlMisc_FormatMessage => UsingResourceKeys() ? "SqlMisc_FormatMessage" : "The input wasn't in a correct format.";
        internal static string SqlMisc_InvalidArraySizeMessage => UsingResourceKeys() ? "SqlMisc_InvalidArraySizeMessage" : "Invalid array size.";
        internal static string SqlMisc_InvalidDateTimeMessage => UsingResourceKeys() ? "SqlMisc_InvalidDateTimeMessage" : "Invalid SqlDateTime.";
        internal static string SqlMisc_InvalidFlagMessage => UsingResourceKeys() ? "SqlMisc_InvalidFlagMessage" : "Invalid flag value.";
        internal static string SqlMisc_InvalidOpStreamNonReadable => UsingResourceKeys() ? "SqlMisc_InvalidOpStreamNonReadable" : "Invalid attempt to call {0} when the stream non-readable.";
        internal static string SqlMisc_InvalidOpStreamNonSeekable => UsingResourceKeys() ? "SqlMisc_InvalidOpStreamNonSeekable" : "Invalid attempt to call {0} when the stream is non-seekable.";
        internal static string SqlMisc_InvalidOpStreamNonWritable => UsingResourceKeys() ? "SqlMisc_InvalidOpStreamNonWritable" : "Invalid attempt to call {0} when the stream non-writable.";
        internal static string SqlMisc_InvalidPrecScaleMessage => UsingResourceKeys() ? "SqlMisc_InvalidPrecScaleMessage" : "Invalid numeric precision/scale.";
        internal static string SqlMisc_MessageString => UsingResourceKeys() ? "SqlMisc_MessageString" : "Message";
        internal static string SqlMisc_NoBufferMessage => UsingResourceKeys() ? "SqlMisc_NoBufferMessage" : "There is no buffer. Read or write operation failed.";
        internal static string SqlMisc_NotFilledMessage => UsingResourceKeys() ? "SqlMisc_NotFilledMessage" : "SQL Type has not been loaded with data.";
        internal static string SqlMisc_NullString => UsingResourceKeys() ? "SqlMisc_NullString" : "Null";
        internal static string SqlMisc_NullValueMessage => UsingResourceKeys() ? "SqlMisc_NullValueMessage" : "Data is Null. This method or property cannot be called on Null values.";
        internal static string SqlMisc_NumeToDecOverflowMessage => UsingResourceKeys() ? "SqlMisc_NumeToDecOverflowMessage" : "Conversion from SqlDecimal to Decimal overflows.";
        internal static string SqlMisc_SqlTypeMessage => UsingResourceKeys() ? "SqlMisc_SqlTypeMessage" : "SqlType error.";
        internal static string SqlMisc_TimeZoneSpecifiedMessage => UsingResourceKeys() ? "SqlMisc_TimeZoneSpecifiedMessage" : "A time zone was specified. SqlDateTime does not support time zones.";
        internal static string SqlMisc_TruncationMessage => UsingResourceKeys() ? "SqlMisc_TruncationMessage" : "Numeric arithmetic causes truncation.";
        internal static string SqlMisc_WriteNonZeroOffsetOnNullMessage => UsingResourceKeys() ? "SqlMisc_WriteNonZeroOffsetOnNullMessage" : "Cannot write to non-zero offset, because current value is Null.";
        internal static string SqlMisc_WriteOffsetLargerThanLenMessage => UsingResourceKeys() ? "SqlMisc_WriteOffsetLargerThanLenMessage" : "Cannot write from an offset that is larger than current length. It would leave uninitialized data in the buffer.";
        internal static string ToLDVUnsupported => UsingResourceKeys() ? "ToLDVUnsupported" : "Can not create DataView after using projection.";
        internal static string Xml_AttributeValues => UsingResourceKeys() ? "Xml_AttributeValues" : "The value of attribute '{0}' should be '{1}' or '{2}'.";
        internal static string Xml_CanNotDeserializeObjectType => UsingResourceKeys() ? "Xml_CanNotDeserializeObjectType" : "Unable to proceed with deserialization. Data does not implement IXMLSerializable, therefore polymorphism is not supported.";
        internal static string Xml_CannotConvert => UsingResourceKeys() ? "Xml_CannotConvert" : " Cannot convert '{0}' to type '{1}'.";
        internal static string Xml_CannotInstantiateAbstract => UsingResourceKeys() ? "Xml_CannotInstantiateAbstract" : "DataSet cannot instantiate an abstract ComplexType for the node {0}.";
        internal static string Xml_CircularComplexType => UsingResourceKeys() ? "Xml_CircularComplexType" : "DataSet doesn't allow the circular reference in the ComplexType named '{0}'.";
        internal static string Xml_ColumnConflict => UsingResourceKeys() ? "Xml_ColumnConflict" : "Column name '{0}' is defined for different mapping types.";
        internal static string Xml_DataTableInferenceNotSupported => UsingResourceKeys() ? "Xml_DataTableInferenceNotSupported" : "DataTable does not support schema inference from Xml.";
        internal static string Xml_DatatypeNotDefined => UsingResourceKeys() ? "Xml_DatatypeNotDefined" : "Data type not defined.";
        internal static string Xml_DuplicateConstraint => UsingResourceKeys() ? "Xml_DuplicateConstraint" : "The constraint name {0} is already used in the schema.";
        internal static string Xml_DynamicWithoutXmlSerializable => UsingResourceKeys() ? "Xml_DynamicWithoutXmlSerializable" : "DataSet will not serialize types that implement IDynamicMetaObjectProvider but do not also implement IXmlSerializable.";
        internal static string Xml_ElementTypeNotFound => UsingResourceKeys() ? "Xml_ElementTypeNotFound" : "Cannot find ElementType name='{0}'.";
        internal static string Xml_FoundEntity => UsingResourceKeys() ? "Xml_FoundEntity" : "DataSet cannot expand entities. Use XmlValidatingReader and set the EntityHandling property accordingly.";
        internal static string Xml_InvalidField => UsingResourceKeys() ? "Xml_InvalidField" : "Invalid XPath selection inside field node. Cannot find: {0}.";
        internal static string Xml_InvalidKey => UsingResourceKeys() ? "Xml_InvalidKey" : "Invalid 'Key' node inside constraint named: {0}.";
        internal static string Xml_InvalidPrefix_SpecialCharacters => UsingResourceKeys() ? "Xml_InvalidPrefix_SpecialCharacters" : "Prefix '{0}' is not valid, because it contains special characters.";
        internal static string Xml_InvalidSelector => UsingResourceKeys() ? "Xml_InvalidSelector" : "Invalid XPath selection inside selector node: {0}.";
        internal static string Xml_IsDataSetAttributeMissingInSchema => UsingResourceKeys() ? "Xml_IsDataSetAttributeMissingInSchema" : "IsDataSet attribute is missing in input Schema.";
        internal static string Xml_MergeDuplicateDeclaration => UsingResourceKeys() ? "Xml_MergeDuplicateDeclaration" : "Duplicated declaration '{0}'.";
        internal static string Xml_MismatchKeyLength => UsingResourceKeys() ? "Xml_MismatchKeyLength" : "Invalid Relation definition: different length keys.";
        internal static string Xml_MissingAttribute => UsingResourceKeys() ? "Xml_MissingAttribute" : "Invalid {0} syntax: missing required '{1}' attribute.";
        internal static string Xml_MissingRefer => UsingResourceKeys() ? "Xml_MissingRefer" : "Missing '{0}' part in '{1}' constraint named '{2}'.";
        internal static string Xml_MissingSQL => UsingResourceKeys() ? "Xml_MissingSQL" : "Cannot load diffGram. The 'sql' node is missing.";
        internal static string Xml_MultipleParentRows => UsingResourceKeys() ? "Xml_MultipleParentRows" : "Cannot proceed with serializing DataTable '{0}'. It contains a DataRow which has multiple parent rows on the same Foreign Key.";
        internal static string Xml_MultipleTargetConverterEmpty => UsingResourceKeys() ? "Xml_MultipleTargetConverterEmpty" : "An error occurred with the multiple target converter while writing an Xml Schema.  A null or empty string was returned.";
        internal static string Xml_MultipleTargetConverterError => UsingResourceKeys() ? "Xml_MultipleTargetConverterError" : "An error occurred with the multiple target converter while writing an Xml Schema.  See the inner exception for details.";
        internal static string Xml_NestedCircular => UsingResourceKeys() ? "Xml_NestedCircular" : "Circular reference in self-nested table '{0}'.";
        internal static string Xml_PolymorphismNotSupported => UsingResourceKeys() ? "Xml_PolymorphismNotSupported" : "Type '{0}' does not implement IXmlSerializable interface therefore can not proceed with serialization.";
        internal static string Xml_RelationChildKeyMissing => UsingResourceKeys() ? "Xml_RelationChildKeyMissing" : "Child table key is missing in relation '{0}'.";
        internal static string Xml_RelationChildNameMissing => UsingResourceKeys() ? "Xml_RelationChildNameMissing" : "Child table name is missing in relation '{0}'.";
        internal static string Xml_RelationParentNameMissing => UsingResourceKeys() ? "Xml_RelationParentNameMissing" : "Parent table name is missing in relation '{0}'.";
        internal static string Xml_RelationTableKeyMissing => UsingResourceKeys() ? "Xml_RelationTableKeyMissing" : "Parent table key is missing in relation '{0}'.";
        internal static string Xml_SimpleTypeNotSupported => UsingResourceKeys() ? "Xml_SimpleTypeNotSupported" : "DataSet doesn't support 'union' or 'list' as simpleType.";
        internal static string Xml_TooManyIsDataSetAttributesInSchema => UsingResourceKeys() ? "Xml_TooManyIsDataSetAttributesInSchema" : "Cannot determine the DataSet element. More than one IsDataSet attribute exists.";
        internal static string Xml_UndefinedDatatype => UsingResourceKeys() ? "Xml_UndefinedDatatype" : "Undefined data type: '{0}'.";
        internal static string Xml_ValueOutOfRange => UsingResourceKeys() ? "Xml_ValueOutOfRange" : "Value '{1}' is invalid for attribute '{0}'.";
        internal static string NetWasm_DataFormatterUnsupported => UsingResourceKeys() ? "NetWasm_DataFormatterUnsupported" : "Formatter serialization of DataSet and DataTable is not available on NetWasm; use WriteXml and ReadXml.";
        internal static string NetWasm_DataReflectiveActivationUnsupported => UsingResourceKeys() ? "NetWasm_DataReflectiveActivationUnsupported" : "Creating an instance of '{0}' needs reflection, which System.Data does not have on NetWasm.";
        internal static string NetWasm_DataSchemaPropertiesUnsupported => UsingResourceKeys() ? "NetWasm_DataSchemaPropertiesUnsupported" : "The schema properties of '{0}' are discovered through reflection, which System.Data does not have on NetWasm.";
        internal static string NetWasm_DataTypeNameUnsupported => UsingResourceKeys() ? "NetWasm_DataTypeNameUnsupported" : "The type name '{0}' is not one of the types DataSet stores natively; resolving other type names needs reflection, which System.Data does not have on NetWasm.";
        internal static string NetWasm_DataUdtNullUnsupported => UsingResourceKeys() ? "NetWasm_DataUdtNullUnsupported" : "The user-defined INullable type '{0}' is found through reflection on its static Null member, which System.Data does not have on NetWasm.";
        internal static string NetWasm_DataXmlFileUnsupported => UsingResourceKeys() ? "NetWasm_DataXmlFileUnsupported" : "Reading or writing DataSet and DataTable XML by file name is not available on NetWasm; pass a Stream, TextReader/TextWriter or XmlReader/XmlWriter.";
        internal static string NetWasm_DbProviderFactoryIdentityUnsupported => UsingResourceKeys() ? "NetWasm_DbProviderFactoryIdentityUnsupported" : "The provider '{0}' was registered by instance, and its assembly-qualified type name is not available on NetWasm.";
        internal static string NetWasm_DbProviderFactoryTypeResolutionUnsupported => UsingResourceKeys() ? "NetWasm_DbProviderFactoryTypeResolutionUnsupported" : "Resolving a DbProviderFactory from a type or type name needs reflection, which System.Data does not have on NetWasm; register the factory instance instead.";
    }
}
