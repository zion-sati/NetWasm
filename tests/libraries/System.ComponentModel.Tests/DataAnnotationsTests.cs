// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.ComponentModel.Tests;

// System.ComponentModel.DataAnnotations: each attribute validates a value itself, with upstream's messages, and
// Validator validates a value against the attributes it is given, an object's properties against theirs and one
// property against its own, on NetWasm as on desktop .NET 11. Desktop finds a type's properties and their attributes
// through TypeDescriptor; on NetWasm the compiler builds them into the program for the types it validates
// (ValidatedPropertyTable), with the same properties, attributes, order and messages.
public sealed class DataAnnotationsTests
{
    private static IEnumerable<(ValidationAttribute Attribute, object? Value, bool Valid)> Cases()
    {
        yield return (new RequiredAttribute(), "x", true);
        yield return (new RequiredAttribute(), "", false);
        yield return (new RequiredAttribute { AllowEmptyStrings = true }, "", true);
        yield return (new RequiredAttribute(), null, false);
        yield return (new RangeAttribute(1, 10), 5, true);
        yield return (new RangeAttribute(1, 10), 11, false);
        yield return (new RangeAttribute(0.5, 1.5) { MinimumIsExclusive = true }, 0.5, false);
        yield return (new StringLengthAttribute(3) { MinimumLength = 2 }, "ab", true);
        yield return (new StringLengthAttribute(3), "abcd", false);
        yield return (new MinLengthAttribute(2), new[] { 1 }, false);
        yield return (new MaxLengthAttribute(2), new List<int> { 1, 2 }, true);
        yield return (new MaxLengthAttribute(2), "abc", false);
        yield return (new LengthAttribute(1, 2), new[] { 1, 2, 3 }, false);
        yield return (new EmailAddressAttribute(), "someone@example.com", true);
        yield return (new EmailAddressAttribute(), "someone", false);
        yield return (new PhoneAttribute(), "+1 (555) 010-0100", true);
        yield return (new PhoneAttribute(), "phone", false);
        yield return (new UrlAttribute(), "https://example.com/", true);
        yield return (new UrlAttribute(), "example.com", false);
        yield return (new CreditCardAttribute(), "4111 1111 1111 1111", true);
        yield return (new CreditCardAttribute(), "4111 1111 1111 1112", false);
        yield return (new RegularExpressionAttribute("^[a-z]+$"), "abc", true);
        yield return (new RegularExpressionAttribute("^[a-z]+$"), "ab1", false);
        yield return (new AllowedValuesAttribute("red", "green"), "green", true);
        yield return (new DeniedValuesAttribute("red", "green"), "green", false);
        yield return (new Base64StringAttribute(), "QUJD", true);
        yield return (new Base64StringAttribute(), "not base64", false);
        yield return (new FileExtensionsAttribute { Extensions = "png,jpg" }, "photo.JPG", true);
        yield return (new EnumDataTypeAttribute(typeof(DayOfWeek)), DayOfWeek.Friday, true);
        yield return (new EnumDataTypeAttribute(typeof(DayOfWeek)), (DayOfWeek)12, false);
    }

    [Test]
    public async Task EachAttributeValidatesAValueItself()
    {
        var wrong = Cases().Select((item, index) => (item, index))
            .Where(entry => entry.item.Attribute.IsValid(entry.item.Value) != entry.item.Valid)
            .Select(entry => entry.index.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await Assert.That(string.Join("; ", wrong)).IsEqualTo("");
    }

    [Test]
    public async Task AValueValidatesAgainstTheAttributesGivenWithUpstreamsMessages()
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(new object()) { DisplayName = "Name", MemberName = "Name" };

        var valid = Validator.TryValidateValue("x", context, results,
            [new StringLengthAttribute(5) { MinimumLength = 2 }, new RegularExpressionAttribute("^[0-9]+$")]);

        await Assert.That(valid).IsFalse();
        await Assert.That(string.Join("|", results.Select(result => result.ErrorMessage))).IsEqualTo(
            "The field Name must be a string with a minimum length of 2 and a maximum length of 5.|" +
            "The field Name must match the regular expression '^[0-9]+$'.");
        await Assert.That(results[0].MemberNames.Single()).IsEqualTo("Name");
        await Assert.That(new RangeAttribute(1, 10).FormatErrorMessage("Count")).IsEqualTo("The field Count must be between 1 and 10.");
        await Assert.That(new RequiredAttribute { ErrorMessage = "{0} is needed" }.FormatErrorMessage("Id")).IsEqualTo("Id is needed");
        var exception = Assert.Throws<ValidationException>(() => Validator.ValidateValue(null, context, [new RequiredAttribute()]));
        await Assert.That(exception.Message).IsEqualTo("The Name field is required.");
    }

    private static string Described(IEnumerable<ValidationResult> results) =>
        string.Join("|", results.Select(result => result.ErrorMessage + " [" + string.Join(",", result.MemberNames) + "]"));

    [Test]
    public async Task ValidatingAnObjectChecksEachPropertysAttributes()
    {
        var order = new Order { Quantity = 0 };
        var results = new List<ValidationResult>();

        await Assert.That(Validator.TryValidateObject(order, new ValidationContext(order), results, validateAllProperties: true)).IsFalse();
        await Assert.That(Described(results)).IsEqualTo(
            "The Customer field is required. [Customer]|The field Quantity must be between 1 and 100. [Quantity]");

        // Without validateAllProperties only [Required] is checked.
        results.Clear();
        await Assert.That(Validator.TryValidateObject(order, new ValidationContext(order), results)).IsFalse();
        await Assert.That(Described(results)).IsEqualTo("The Customer field is required. [Customer]");

        var valid = new Order { Customer = "c", Quantity = 5 };
        results.Clear();
        await Assert.That(Validator.TryValidateObject(valid, new ValidationContext(valid), results, true)).IsTrue();
        await Assert.That(results.Count).IsEqualTo(0);

        var exception = Assert.Throws<ValidationException>(() => Validator.ValidateObject(order, new ValidationContext(order), true));
        await Assert.That(exception.Message).IsEqualTo("The Customer field is required.");
        await Assert.That(exception.ValidationAttribute is RequiredAttribute).IsTrue();

        results.Clear();
        await Assert.That(await Validator.TryValidateObjectAsync(order, new ValidationContext(order), results, true)).IsFalse();
        await Assert.That(results.Count).IsEqualTo(2);
    }

    [Test]
    public async Task APropertyIsValidatedAgainstItsOwnAttributes()
    {
        var order = new Order();
        var results = new List<ValidationResult>();

        await Assert.That(Validator.TryValidateProperty(500, new ValidationContext(order) { MemberName = "Quantity" }, results)).IsFalse();
        await Assert.That(Described(results)).IsEqualTo("The field Quantity must be between 1 and 100. [Quantity]");
        await Assert.That(Validator.TryValidateProperty(5, new ValidationContext(order) { MemberName = "Quantity" }, results)).IsTrue();

        var exception = Assert.Throws<ValidationException>(() =>
            Validator.ValidateProperty(null, new ValidationContext(order) { MemberName = "Customer" }));
        await Assert.That(exception.Message).IsEqualTo("The Customer field is required.");

        var unknown = Assert.Throws<ArgumentException>(() =>
            Validator.TryValidateProperty(1, new ValidationContext(order) { MemberName = "Nope" }, results));
        await Assert.That(unknown.ParamName).IsEqualTo("propertyName");
        var wrongType = Assert.Throws<ArgumentException>(() =>
            Validator.TryValidateProperty("five", new ValidationContext(order) { MemberName = "Quantity" }, results));
        await Assert.That(wrongType.ParamName).IsEqualTo("value");
#if DESKTOP_ORACLE
        await Assert.That(unknown.Message).IsEqualTo(
            "The type 'Order' does not contain a public property named 'Nope'. (Parameter 'propertyName')");
        await Assert.That(wrongType.Message).IsEqualTo(
            "The value for property 'Quantity' must be of type 'System.Int32'. (Parameter 'value')");
#else
        // A NetWasm app uses system resource keys by default, so a formatted message is its format and arguments.
        await Assert.That(unknown.Message).Contains("'{0}' does not contain a public property named '{1}'., Order, Nope");
        await Assert.That(wrongType.Message).Contains("must be of type '{1}'., Quantity, System.Int32");
#endif
    }

    [Test]
    public async Task APropertyWithoutAttributesIsCheckedByNameAndType()
    {
        var account = new Account { Name = "a" };
        var results = new List<ValidationResult>();

        await Assert.That(Validator.TryValidateProperty("x", new ValidationContext(account) { MemberName = "Note" }, results)).IsTrue();
        await Assert.That(Validator.TryValidateProperty(3, new ValidationContext(account) { MemberName = "Visits" }, results)).IsTrue();
        await Assert.That(results.Count).IsEqualTo(0);
        var wrongType = Assert.Throws<ArgumentException>(() =>
            Validator.TryValidateProperty(5, new ValidationContext(account) { MemberName = "Note" }, results));
        await Assert.That(wrongType.ParamName).IsEqualTo("value");
        var unknown = Assert.Throws<ArgumentException>(() =>
            Validator.ValidateProperty("x", new ValidationContext(account) { MemberName = "Missing" }));
        await Assert.That(unknown.ParamName).IsEqualTo("propertyName");
#if DESKTOP_ORACLE
        await Assert.That(wrongType.Message).IsEqualTo(
            "The value for property 'Note' must be of type 'System.String'. (Parameter 'value')");
#else
        await Assert.That(wrongType.Message).Contains("must be of type '{1}'., Note, System.String");
#endif

        // The object's own validation reads only the property that carries an attribute.
        account.Name = null;
        await Assert.That(Validator.TryValidateObject(account, new ValidationContext(account), results, true)).IsFalse();
        await Assert.That(Described(results)).IsEqualTo("The Name field is required. [Name]");
        await Assert.That(new ValidationContext(account) { MemberName = "Note" }.DisplayName).IsEqualTo("Note");
    }

    [Test]
    public async Task ADisplayAttributeAloneNamesItsMember()
    {
        var person = new Labeled();
        var results = new List<ValidationResult>();

        await Assert.That(new ValidationContext(person) { MemberName = "Name" }.DisplayName).IsEqualTo("Full name");
        await Assert.That(new ValidationContext(person) { MemberName = "Age" }.DisplayName).IsEqualTo("Age");
        await Assert.That(Validator.TryValidateObject(person, new ValidationContext(person), results, true)).IsTrue();
        await Assert.That(Validator.TryValidateProperty(4, new ValidationContext(person) { MemberName = "Age" }, results)).IsTrue();
        Assert.Throws<ArgumentException>(() =>
            Validator.TryValidateProperty("x", new ValidationContext(person) { MemberName = "Age" }, results));
    }

    [Test]
    public async Task ATypeWithoutValidationAttributesHasNothingToCheck()
    {
        var plain = new Unchecked { Count = -1 };
        var results = new List<ValidationResult>();

        await Assert.That(Validator.TryValidateObject(plain, new ValidationContext(plain), results, true)).IsTrue();
        await Assert.That(Validator.TryValidateProperty(-1, new ValidationContext(plain) { MemberName = "Count" }, results)).IsTrue();
#if DESKTOP_ORACLE
        Assert.Throws<ArgumentException>(() =>
            Validator.TryValidateProperty(1, new ValidationContext(plain) { MemberName = "Nope" }, results));
#else
        // NetWasm builds no entry for a type without validation attributes, so it cannot tell an unknown member.
        await Assert.That(Validator.TryValidateProperty(1, new ValidationContext(plain) { MemberName = "Nope" }, results)).IsTrue();
#endif
        await Assert.That(results.Count).IsEqualTo(0);
    }

    [Test]
    public async Task DisplayNamesInheritanceAndValueTypesFollowTheirDeclarations()
    {
        var shipment = new Shipment { Weight = 0, Code = "AB" };
        var results = new List<ValidationResult>();

        await Assert.That(Validator.TryValidateObject(shipment, new ValidationContext(shipment), results, true)).IsFalse();
        // An override keeps its base's attributes ([Required] passes, as 0 is a value), and a [Display] name is used.
        await Assert.That(Described(results)).IsEqualTo(
            "The field Shipping weight must be between 1 and 50. [Weight]|" +
            "The field Code must be a string with a maximum length of 1. [Code]");
        await Assert.That(new ValidationContext(shipment) { MemberName = "Weight" }.DisplayName).IsEqualTo("Shipping weight");
        await Assert.That(new ValidationContext(shipment) { MemberName = "Code" }.DisplayName).IsEqualTo("Code");

        object point = new Point { X = 11 };
        results.Clear();
        await Assert.That(Validator.TryValidateObject(point, new ValidationContext(point), results, true)).IsFalse();
        await Assert.That(Described(results)).IsEqualTo("The field X must be between 0 and 10. [X]");

        var span = new Window { Length = TimeSpan.FromDays(2) };
        results.Clear();
        await Assert.That(Validator.TryValidateObject(span, new ValidationContext(span), results, true)).IsFalse();
        await Assert.That(Described(results)).IsEqualTo("The field Length must be between 00:00:00 and 1.00:00:00. [Length]");
    }

    [Test]
    public async Task AGetterThatThrowsAndAnObjectThatValidatesItself()
    {
        var thrower = new Thrower();
        var exception = Assert.Throws<System.Reflection.TargetInvocationException>(() =>
            Validator.TryValidateObject(thrower, new ValidationContext(thrower), new List<ValidationResult>(), true));
#if DESKTOP_ORACLE
        await Assert.That(exception.Message).IsEqualTo(
            "Property accessor 'Value' on object 'NetWasm.ComponentModel.Tests.DataAnnotationsTests+Thrower' threw the following exception:'getter'");
#else
        await Assert.That(exception.Message).IsEqualTo(
            "Property accessor '{0}' on object '{1}' threw the following exception:'{2}', Value, NetWasm.ComponentModel.Tests.DataAnnotationsTests+Thrower, getter");
#endif
        await Assert.That(exception.InnerException is InvalidOperationException).IsTrue();

        var self = new SelfChecked { Count = 3 };
        var results = new List<ValidationResult>();
        await Assert.That(Validator.TryValidateObject(self, new ValidationContext(self), results, true)).IsFalse();
        await Assert.That(Described(results)).IsEqualTo("three is not allowed [Count]");
        self.Count = 9;
        results.Clear();
        await Assert.That(Validator.TryValidateObject(self, new ValidationContext(self), results, true)).IsFalse();
        // A property's attribute fails first, and the object's own check then does not run.
        await Assert.That(Described(results)).IsEqualTo("The field Count must be between 1 and 5. [Count]");
    }

    private sealed class Order
    {
        [Required]
        public string? Customer { get; set; }

        [Range(1, 100)]
        public int Quantity { get; set; }
    }

    private sealed class Unchecked
    {
        public int Count { get; set; }
    }

    private sealed class Account
    {
        public string Note { get; set; } = "";

        [Required]
        public string? Name { get; set; }

        public int Visits { get; set; }
    }

    private sealed class Labeled
    {
        [Display(Name = "Full name")]
        public string? Name { get; set; }

        public int Age { get; set; }
    }

    private class Package
    {
        [Required]
        [Display(Name = "Shipping weight")]
        public virtual int? Weight { get; set; }
    }

    private sealed class Shipment : Package
    {
        [Range(1, 50)]
        public override int? Weight { get; set; }

        [StringLength(1)]
        public string? Code { get; set; }
    }

    private struct Point
    {
        [Range(0, 10)]
        public int X { get; set; }
    }

    private sealed class Window
    {
        [Range(typeof(TimeSpan), "00:00:00", "1.00:00:00")]
        public TimeSpan Length { get; set; }
    }

    private sealed class Thrower
    {
        [Required]
        public string Value => throw new InvalidOperationException("getter");
    }

    private sealed class SelfChecked : IValidatableObject
    {
        [Range(1, 5)]
        public int Count { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Count == 3) yield return new ValidationResult("three is not allowed", ["Count"]);
        }
    }
}
