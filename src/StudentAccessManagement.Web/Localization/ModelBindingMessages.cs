using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace StudentAccessManagement.Web.Localization;

/// <summary>
/// Localizes the built-in model-binding messages (for example when a value
/// cannot be converted), so no English framework text reaches the UI.
/// </summary>
public static class ModelBindingMessages
{
    public static void Configure(MvcOptions options, IStringLocalizerFactory factory)
    {
        var l = factory.Create(typeof(SharedResource));
        var p = options.ModelBindingMessageProvider;

        p.SetValueIsInvalidAccessor(v => l["Binding.ValueIsInvalid", v]);
        p.SetValueMustBeANumberAccessor(f => l["Binding.ValueMustBeANumber", f]);
        p.SetValueMustNotBeNullAccessor(f => l["Binding.ValueMustNotBeNull", f]);
        p.SetMissingBindRequiredValueAccessor(f => l["Binding.MissingValue", f]);
        p.SetMissingKeyOrValueAccessor(() => l["Binding.MissingKeyOrValue"]);
        p.SetMissingRequestBodyRequiredValueAccessor(() => l["Binding.MissingKeyOrValue"]);
        p.SetAttemptedValueIsInvalidAccessor((v, f) => l["Binding.AttemptedValueIsInvalid", v, f]);
        p.SetNonPropertyAttemptedValueIsInvalidAccessor(v => l["Binding.ValueIsInvalid", v]);
        p.SetUnknownValueIsInvalidAccessor(f => l["Binding.UnknownValueIsInvalid", f]);
        p.SetNonPropertyUnknownValueIsInvalidAccessor(() => l["Binding.NonPropertyUnknownValueIsInvalid"]);
        p.SetNonPropertyValueMustBeANumberAccessor(() => l["Binding.NonPropertyValueMustBeANumber"]);
    }
}
