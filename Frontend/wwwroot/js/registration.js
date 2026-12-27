const roleOptions = document.querySelectorAll('input[name="role"]');
const riderFields = document.getElementById("rider-fields");

function updateRegistrationRole() {
    const role = document.querySelector('input[name="role"]:checked').value;
    const isRider = role === "rider";

    riderFields.hidden = !isRider;
    riderFields.disabled = !isRider;
}

for (const option of roleOptions) {
    option.addEventListener("change", updateRegistrationRole);
}
updateRegistrationRole();
