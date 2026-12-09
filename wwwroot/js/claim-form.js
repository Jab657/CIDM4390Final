// Browser-side check for the Claim form's [NotBefore] rule: a date must not be before another
// date field on the form, when both are filled in. The server checks the same rule.
(function ($) {
    if (!$ || !$.validator || !$.validator.unobtrusive) {
        return;
    }

    $.validator.addMethod("notbefore", function (value, element, otherName) {
        var other = $(element.form).find("[name='" + otherName + "']").val();
        // Dates arrive as yyyy-MM-dd, which compare correctly as strings.
        return this.optional(element) || !other || value >= other;
    });

    $.validator.unobtrusive.adapters.add("notbefore", ["other"], function (options) {
        // "Input.TermEnd" with other "TermStart" checks against "Input.TermStart".
        var prefix = options.element.name.substring(0, options.element.name.lastIndexOf(".") + 1);
        options.rules.notbefore = prefix + options.params.other;
        options.messages.notbefore = options.message;
    });
})(window.jQuery);
