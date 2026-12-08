const registrationPassword = document.querySelector("input[autocomplete='new-password']");
if (registrationPassword) {
    const message = document.querySelector("#password-error");
    const validate = () => {
        const value = registrationPassword.value;
        const valid = value.length >= 12 && value.length <= 128 && /[A-Za-z]/.test(value) && /[0-9]/.test(value);
        const error = value.length && !valid
            ? "Въведи поне 12 знака с латинска буква и цифра."
            : "";
        registrationPassword.setCustomValidity(error);
        registrationPassword.setAttribute("aria-invalid", String(Boolean(error)));
        message.hidden = !error;
        message.textContent = error;
    };

    registrationPassword.addEventListener("input", validate);
    registrationPassword.addEventListener("blur", validate);
    registrationPassword.addEventListener("invalid", validate);
}

document.querySelectorAll("form[data-validate] textarea[required], form[data-validate] input[type='text'][required]")
    .forEach(field => {
        const validate = () => field.setCustomValidity(
            field.value.length > 0 && !field.value.trim() ? "Въведи текст." : "");
        field.addEventListener("input", validate);
        validate();
    });
