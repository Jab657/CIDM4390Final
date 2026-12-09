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

// "Add course" and "Remove" on the Claim form, done in the browser so nothing is posted and any files
// already chosen stay chosen. Without JavaScript the same buttons post the form and the server
// re-renders it with the row added or removed.
(function () {
    var addButton = document.querySelector("[data-add-course]");
    if (!addButton) {
        return;
    }
    var form = addButton.form;
    var maxCourses = parseInt(addButton.getAttribute("data-max-courses"), 10);

    function rows() {
        return Array.prototype.slice.call(form.querySelectorAll("[data-course-row]"));
    }

    // Courses[i] must run 0, 1, 2… with no gap, or the server stops reading rows at the gap.
    function renumber() {
        var all = rows();
        all.forEach(function (row, index) {
            row.querySelector("[data-course-number]").textContent = "Course " + (index + 1);
            var remove = row.querySelector("[data-remove-course]");
            remove.value = "remove-course-" + index;
            remove.hidden = all.length <= 1;
            row.querySelectorAll("[name], [id], [for], [data-valmsg-for]").forEach(function (element) {
                ["name", "id", "for", "data-valmsg-for"].forEach(function (attribute) {
                    var value = element.getAttribute(attribute);
                    if (value) {
                        element.setAttribute(attribute, value
                            .replace(/Courses\[\d+\]/, "Courses[" + index + "]")
                            .replace(/Courses_\d+__/, "Courses_" + index + "__"));
                    }
                });
            });
        });
        addButton.hidden = all.length >= maxCourses;
        reparseValidation();
    }

    function reparseValidation() {
        var $ = window.jQuery;
        if ($ && $.validator && $.validator.unobtrusive) {
            $(form).removeData("validator").removeData("unobtrusiveValidation");
            $.validator.unobtrusive.parse(form);
        }
    }

    addButton.addEventListener("click", function (event) {
        event.preventDefault();
        var all = rows();
        if (all.length >= maxCourses) {
            return;
        }
        var row = all[all.length - 1].cloneNode(true);
        row.querySelectorAll("input, select").forEach(function (field) {
            if (field.tagName === "SELECT") {
                field.selectedIndex = 0;
            } else {
                field.removeAttribute("value");
                field.value = "";
            }
            field.classList.remove("input-validation-error");
        });
        row.querySelectorAll("[data-valmsg-for]").forEach(function (message) {
            message.textContent = "";
            message.classList.remove("field-validation-error");
            message.classList.add("field-validation-valid");
        });
        all[all.length - 1].after(row);
        renumber();
    });

    form.addEventListener("click", function (event) {
        var remove = event.target.closest("[data-remove-course]");
        if (!remove || rows().length <= 1) {
            return;
        }
        event.preventDefault();
        remove.closest("[data-course-row]").remove();
        renumber();
    });
})();
